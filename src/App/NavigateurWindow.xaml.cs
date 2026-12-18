using System.IO;
using System.Text.Json;
using System.Windows;
using ArchiTheque.App.Services;
using ArchiTheque.App.ViewModels;
using ArchiTheque.Core;
using Microsoft.Web.WebView2.Core;
using Wpf.Ui.Controls;

namespace ArchiTheque.App;

/// <summary>
/// Navigation sur un site de ressources (BiblioCAD, dwgfree…) dans ArchiThèque, une fenêtre par site.
/// On se connecte et on télécharge comme sur le site habituel ;
/// chaque téléchargement arrive dans un dossier de travail, les .zip sont extraits, puis la fenêtre
/// « Ranger les fichiers téléchargés » propose un dossier pour chaque fichier. Après la copie, la
/// bibliothèque concernée est réindexée pour que les nouveaux éléments apparaissent dans la galerie.
/// </summary>
public partial class NavigateurWindow : FluentWindow
{
    private readonly MainViewModel _vm;
    private readonly SiteWeb _site;

    public NavigateurWindow(MainViewModel vm, SiteWeb site)
    {
        InitializeComponent();
        _vm = vm;
        _site = site;
        BarreTitre.Title = site.Nom;
        Title = site.Nom;
        // La phrase d'aide (connexion, téléchargement) ne s'affiche que pour BiblioCAD.
        TexteEtat.Text = site.ConnexionAutomatique ? Textes.T("Nav.Aide") : "";
        Loaded += async (_, _) => await DemarrerAsync();
    }

    private async Task DemarrerAsync()
    {
        try
        {
            // Profil de navigation propre à ArchiThèque (garde les connexions aux sites d'une fois sur l'autre).
            // Les extensions sont autorisées pour le bloqueur de publicités choisi dans les Paramètres.
            var environnement = await CoreWebView2Environment.CreateAsync(
                null, Path.Combine(InfosApplication.DossierDonnees, "WebView2"),
                new CoreWebView2EnvironmentOptions { AreBrowserExtensionsEnabled = true });
            await Navigateur.EnsureCoreWebView2Async(environnement);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            TexteEtat.Text = Textes.T("Nav.SansWebView2");
            return;
        }

        var coeur = Navigateur.CoreWebView2;
        try
        {
            // Charge (ou retire) le bloqueur de publicités avant d'afficher la première page.
            await ServiceExtensions.SynchroniserAsync(coeur.Profile);
        }
        catch (Exception erreur)
        {
            // Le site reste utilisable sans bloqueur ; on indique simplement pourquoi.
            TexteEtat.Text = Textes.T("Pub.ErreurChargement", erreur.Message);
        }
        // Réglages de sécurité : pas d'outils de développement, aucun lien entre les pages et ArchiThèque, et les
        // demandes des sites (position, caméra, micro, notifications, presse-papiers…) sont refusées d'office.
        coeur.Settings.AreDevToolsEnabled = false;
        coeur.Settings.AreHostObjectsAllowed = false;
        coeur.Settings.IsWebMessageEnabled = false;
        coeur.PermissionRequested += (_, e) =>
        {
            if (e.PermissionKind != CoreWebView2PermissionKind.MultipleAutomaticDownloads)
                e.State = CoreWebView2PermissionState.Deny;
        };
        coeur.DownloadStarting += SurTelechargement;
        coeur.NewWindowRequested += SurNouvelleFenetre;
        coeur.HistoryChanged += (_, _) => MettreAJourBoutons();
        coeur.SourceChanged += (_, _) => Adresse.Text = coeur.Source;
        coeur.DocumentTitleChanged += (_, _) => BarreTitre.Title = $"{_site.Nom} — {coeur.DocumentTitle}";
        coeur.NavigationCompleted += async (_, e) =>
        {
            if (!e.IsSuccess) return;
            if (!_site.ConnexionAutomatique && TexteEtat.Text == Textes.T("Nav.ConnexionARemplir"))
                TexteEtat.Text = ""; // page suivante : le conseil n'est plus utile
            try
            {
                await ConnecterAsync();
            }
            catch (Exception erreur) when (erreur is InvalidOperationException or ObjectDisposedException
                                           or System.Runtime.InteropServices.COMException)
            {
                // Fenêtre fermée ou page changée pendant la connexion : on abandonne sans bruit.
            }
        };
        coeur.Navigate(_site.Accueil);
        if (!_site.ConnexionAutomatique) SurveillerPageConnexion();
    }

    // =============================================================================================
    //  Connexion automatique (identifiants saisis dans les Paramètres, gardés dans le coffre de Windows)
    // =============================================================================================

    // Une seule tentative par ouverture de la fenêtre : si le mot de passe est faux, on ne boucle pas.
    private bool _connexionTentee;
    private bool _pageConnexionOuverte;

    /// <summary>Connexion automatique, selon le site, avec le compte choisi dans les Paramètres.</summary>
    private async Task ConnecterAsync()
    {
        if (_connexionTentee || !_site.ConnexionAutomatique) return;
        var adresse = Navigateur.CoreWebView2?.Source;
        // Les identifiants ne sont envoyés qu'aux pages du site (ou à sa page de connexion), en https.
        if (!_site.Contient(adresse) && !_site.EstPageConnexion(adresse)) return;
        if (ComptesSite.CompteActif(_site, _vm.Parametres) is not { } identifiants) return;

        if (_site == SiteWeb.BiblioCAD)
            await ConnecterBiblioCADAsync(identifiants);
        else if (_site == SiteWeb.BIMobject)
            await ConnecterBIMobjectAsync(identifiants, adresse!);
    }

    /// <summary>
    /// Sites sans connexion automatique : beaucoup ouvrent leur formulaire de connexion sans changer de page, on
    /// regarde donc régulièrement si un champ « mot de passe » est affiché. Les champs sont remplis une seule
    /// fois, et c'est toujours l'utilisateur qui clique sur le bouton de connexion du site.
    /// </summary>
    private void SurveillerPageConnexion()
    {
        var enCours = false;
        var minuterie = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        minuterie.Tick += async (_, _) =>
        {
            if (enCours) return;
            enCours = true;
            try
            {
                await RemplirFormulaireAsync();
            }
            catch (Exception erreur) when (erreur is InvalidOperationException or ObjectDisposedException
                                           or System.Runtime.InteropServices.COMException)
            {
                // Fenêtre fermée ou page changée entre-temps : on réessaiera au prochain passage.
            }
            finally
            {
                enCours = false;
            }
        };
        Closed += (_, _) => minuterie.Stop();
        minuterie.Start();
    }

    /// <summary>
    /// Trouve le formulaire de connexion affiché : un seul champ « mot de passe » visible (deux = inscription ou
    /// changement de mot de passe, on n'y touche pas) et le champ de texte visible juste avant lui.
    /// </summary>
    private const string ScriptChamps = """
        (() => {
          const visible = c => c.getClientRects().length > 0 && !c.disabled && !c.readOnly;
          for (const mdp of document.querySelectorAll('input[type="password"]')) {
            if (!visible(mdp) || mdp.autocomplete === 'new-password') continue;
            const zone = mdp.form || document;
            if ([...zone.querySelectorAll('input[type="password"]')].filter(visible).length !== 1) continue;
            if (mdp.form && /^http:/i.test(mdp.form.getAttribute('action') || '')) continue;
            const email = [...zone.querySelectorAll('input')].filter(c => ['email', 'text', 'tel'].includes(c.type) && visible(c)
              && (c.compareDocumentPosition(mdp) & Node.DOCUMENT_POSITION_FOLLOWING)).pop();
            return { email, mdp };
          }
          return {};
        })()
        """;

    private async Task RemplirFormulaireAsync()
    {
        // Seulement les pages de ce site, en https (revérifié dans RemplirAsync et dans le script).
        if (!_site.Contient(Navigateur.CoreWebView2?.Source)) return;
        if (await Executer($"(() => {{ const c = {ScriptChamps}; return c.mdp && !c.mdp.value && !c.mdp.architheque ? 'oui' : ''; }})()") != "oui") return;
        if (ComptesSite.CompteActif(_site, _vm.Parametres) is not { } identifiants) return;
        if (!await RemplirAsync(identifiants, _site.Domaine, sousDomaines: true, ScriptChamps + ".email", ScriptChamps + ".mdp")) return;
        // Marque le champ : si l'utilisateur l'efface pour taper autre chose, on ne le remplit pas à nouveau.
        await Executer($"(() => {{ const c = {ScriptChamps}; if (c.mdp) c.mdp.architheque = true; return ''; }})()");
        TexteEtat.Text = Textes.T("Nav.ConnexionARemplir");
    }

    /// <summary>
    /// BIMobject : sur le site, le bouton « S'identifier » mène à la page accounts.bim.com ; là, on remplit
    /// l'e-mail et le mot de passe puis on clique sur « Se connecter avec un e-mail ». Le site revient
    /// ensuite tout seul sur la page de départ, connecté.
    /// </summary>
    private async Task ConnecterBIMobjectAsync(CompteSite identifiants, string adresse)
    {
        if (_site.EstPageConnexion(adresse))
        {
            if (!new Uri(adresse).AbsolutePath.StartsWith("/login", StringComparison.OrdinalIgnoreCase)) return;
            // La page se construit après son chargement : on attend le champ e-mail (5 secondes au plus).
            if (!await AttendreAsync("document.getElementById('Email-email') ? 'oui' : ''", 10)) return;
            _connexionTentee = true;
            TexteEtat.Text = Textes.T("Nav.Connexion", _site.Nom);
            if (!await RemplirAsync(identifiants, _site.PageConnexion!, sousDomaines: false,
                    "document.getElementById('Email-email')", "document.getElementById('Password-password')")) return;
            await Task.Delay(300);
            var etat = await Executer("""
                (() => {
                  const bouton = document.querySelector('form button[type="submit"]');
                  if (!bouton || bouton.disabled) return 'inactif';
                  bouton.click();
                  return 'envoye';
                })()
                """);
            TexteEtat.Text = etat == "envoye" ? Textes.T("Nav.Aide") : Textes.T("Nav.ConnexionARemplir");
            return;
        }

        // Page du site : le bouton « S'identifier » n'apparaît que si l'on n'est pas connecté. Le site vérifie
        // la connexion après le chargement : on ne clique que si le bouton est toujours là une seconde plus tard.
        if (_pageConnexionOuverte) return;
        const string boutonVisible = """
            (() => { const b = document.getElementById('navbar-button-signin');
                     return b && b.offsetParent !== null ? 'oui' : ''; })()
            """;
        await Task.Delay(1000);
        if (!await AttendreAsync(boutonVisible, 4)) return; // pas de bouton : déjà connecté
        await Task.Delay(1000);
        if (await Executer(boutonVisible) != "oui" || _pageConnexionOuverte) return;
        _pageConnexionOuverte = true;
        TexteEtat.Text = Textes.T("Nav.Connexion", _site.Nom);
        await Executer("(() => { document.getElementById('navbar-button-signin').click(); return ''; })()");
    }

    /// <summary>Répète un petit script toutes les demi-secondes jusqu'à ce qu'il renvoie « oui ».</summary>
    private async Task<bool> AttendreAsync(string script, int essais)
    {
        for (int i = 0; i < essais; i++)
        {
            if (await Executer(script) == "oui") return true;
            await Task.Delay(500);
        }
        return false;
    }

    /// <summary>
    /// Remplit l'e-mail et le mot de passe, seulement si la page affichée est encore celle du domaine prévu, en https.
    /// La page a pu changer pendant les attentes : on revérifie ici, puis dans le script lui-même.
    /// </summary>
    private async Task<bool> RemplirAsync(CompteSite identifiants, string domaine, bool sousDomaines,
        string champEmail, string champMotDePasse)
    {
        var adresse = Navigateur.CoreWebView2?.Source;
        if (!(sousDomaines ? _site.Contient(adresse) : _site.EstPageConnexion(adresse))) return false;
        return await Executer(ScriptRemplir(identifiants, domaine, sousDomaines, champEmail, champMotDePasse)) == "rempli";
    }

    /// <summary>Script qui remplit l'e-mail et le mot de passe comme si on les tapait (le site active alors son bouton).</summary>
    private static string ScriptRemplir(CompteSite identifiants, string domaine, bool sousDomaines,
        string champEmail, string champMotDePasse)
    {
        var hote = JsonSerializer.Serialize(domaine.ToLowerInvariant());
        var sousDomainesPermis = sousDomaines ? "true" : "false";
        var email = JsonSerializer.Serialize(identifiants.Email);
        var motDePasse = JsonSerializer.Serialize(identifiants.MotDePasse);
        return $$"""
            (() => {
              const hote = location.hostname.toLowerCase();
              if (location.protocol !== 'https:'
                  || !(hote === {{hote}} || ({{sousDomainesPermis}} && hote.endsWith('.' + {{hote}})))) return 'refuse';
              const ecrire = (champ, valeur) => {
                if (!champ) return;
                champ.focus();
                Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(champ, valeur);
                for (const t of ['input', 'keyup', 'change']) champ.dispatchEvent(new Event(t, { bubbles: true }));
                if (window.jQuery) jQuery(champ).trigger('keyup').trigger('change');
              };
              ecrire({{champEmail}}, {{email}});
              ecrire({{champMotDePasse}}, {{motDePasse}});
              return 'rempli';
            })()
            """;
    }

    /// <summary>
    /// BiblioCAD : si l'on n'est pas connecté, ouvre la fenêtre « Se connecter » du site,
    /// remplit l'e-mail et le mot de passe, puis clique sur « Connecter ». Si le bouton reste inactif,
    /// les champs restent remplis et c'est à l'utilisateur de cliquer.
    /// </summary>
    private async Task ConnecterBiblioCADAsync(CompteSite identifiants)
    {
        if (!_site.Contient(Navigateur.CoreWebView2?.Source)) return;

        // 1. Déjà connecté ? (le lien « Se connecter » n'est plus affiché) Sinon, ouvrir la fenêtre de connexion.
        var etat = await Executer("""
            (() => {
              const lien = [...document.querySelectorAll('a[data-target="#modal_login"], a[href$="#login"]')]
                .find(a => a.offsetParent !== null);
              if (!lien) return 'connecte';
              const bouton = document.getElementById('signin_submit_modal');
              if (!bouton || !bouton.form) return 'introuvable';
              lien.click();
              return 'ouvert';
            })()
            """);
        if (etat != "ouvert") return;
        _connexionTentee = true;
        TexteEtat.Text = Textes.T("Nav.Connexion", _site.Nom);
        await Task.Delay(600); // le temps que la fenêtre du site s'affiche

        // 2. Remplir les champs comme si on les tapait (le site active alors son bouton « Connecter »).
        const string formulaire = "document.getElementById('signin_submit_modal').form";
        if (!await RemplirAsync(identifiants, _site.Domaine, sousDomaines: true,
                formulaire + ".querySelector('input[name=\"signin_username\"]')",
                formulaire + ".querySelector('input[name=\"signin_password\"]')")) return;
        await Task.Delay(300);

        // 3. Cliquer sur « Connecter » s'il est actif.
        etat = await Executer("""
            (() => {
              const bouton = document.getElementById('signin_submit_modal');
              if (bouton.disabled || bouton.classList.contains('disabled')) return 'inactif';
              bouton.click();
              return 'envoye';
            })()
            """);
        TexteEtat.Text = etat == "envoye" ? Textes.T("Nav.Aide") : Textes.T("Nav.ConnexionARemplir");
    }

    /// <summary>Exécute un petit script dans la page et renvoie le texte qu'il retourne.</summary>
    private async Task<string> Executer(string script)
    {
        var resultat = await Navigateur.CoreWebView2.ExecuteScriptAsync(script);
        return JsonSerializer.Deserialize<string>(resultat) ?? "";
    }

    private void MettreAJourBoutons()
    {
        BoutonPrecedent.IsEnabled = Navigateur.CanGoBack;
        BoutonSuivant.IsEnabled = Navigateur.CanGoForward;
    }

    /// <summary>
    /// Un lien qui ouvrirait un nouvel onglet s'ouvre dans cette même fenêtre (le téléchargement y est donc
    /// intercepté). Les petites fenêtres surgissantes (connexion Google, Facebook…) restent séparées.
    /// </summary>
    private void SurNouvelleFenetre(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        if (e.WindowFeatures.HasSize) return;
        e.Handled = true;
        // Seulement des pages web : un lien vers un fichier du PC ou un autre programme est ignoré.
        if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
            Navigateur.CoreWebView2.Navigate(e.Uri);
    }

    // =============================================================================================
    //  Téléchargements
    // =============================================================================================

    private void SurTelechargement(object? sender, CoreWebView2DownloadStartingEventArgs e)
    {
        // Chaque téléchargement a son propre dossier de travail, supprimé une fois le rangement fini.
        var dossierTravail = ImportFichiers.NouveauDossierTravail();
        var nom = Path.GetFileName(e.ResultFilePath);
        e.ResultFilePath = Path.Combine(dossierTravail, nom);
        e.Handled = true; // pas de panneau de téléchargement d'Edge

        TexteEtat.Text = Textes.T("Nav.Telechargement", nom);
        var operation = e.DownloadOperation;
        operation.StateChanged += async (_, _) =>
        {
            if (operation.State == CoreWebView2DownloadState.Completed)
                await RangerAsync(operation.ResultFilePath, dossierTravail);
            else if (operation.State == CoreWebView2DownloadState.Interrupted)
            {
                TexteEtat.Text = Textes.T("Nav.Echec", nom);
                ImportFichiers.SupprimerDossierTravail(dossierTravail);
            }
        };
    }

    /// <summary>Ouvre la fenêtre « Ranger » pour le fichier téléchargé (commune avec le glisser-déposer).</summary>
    private async Task RangerAsync(string fichierTelecharge, string dossierTravail) =>
        TexteEtat.Text = await ImportFichiers.RangerAsync(this, _vm, [fichierTelecharge], dossierTravail, Path.GetFileName(fichierTelecharge));

    // =============================================================================================
    //  Boutons
    // =============================================================================================

    private void BoutonPrecedent_Click(object sender, RoutedEventArgs e)
    {
        if (Navigateur.CanGoBack) Navigateur.GoBack();
    }

    private void BoutonSuivant_Click(object sender, RoutedEventArgs e)
    {
        if (Navigateur.CanGoForward) Navigateur.GoForward();
    }

    private void BoutonRecharger_Click(object sender, RoutedEventArgs e) => Navigateur.Reload();

    private void BoutonAccueil_Click(object sender, RoutedEventArgs e) => Navigateur.CoreWebView2?.Navigate(_site.Accueil);
}
