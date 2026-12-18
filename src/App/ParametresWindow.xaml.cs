using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using ArchiTheque.App.Services;
using ArchiTheque.App.ViewModels;
using ArchiTheque.Core;
using Wpf.Ui.Controls;

namespace ArchiTheque.App;

/// <summary>
/// Fenêtre Paramètres : thème, langue, taille des vignettes, emplacement des données.
/// Liée au <see cref="MainViewModel"/> pour que la taille des vignettes change en direct dans la galerie.
/// </summary>
public partial class ParametresWindow : FluentWindow
{
    private readonly MainViewModel _vm;
    private readonly Window _fenetrePrincipale;
    private readonly bool _initialisation;

    public ParametresWindow(MainViewModel vm, Window fenetrePrincipale)
    {
        _initialisation = true;
        InitializeComponent();
        _vm = vm;
        _fenetrePrincipale = fenetrePrincipale;
        DataContext = vm;

        ChoixTheme.SelectedIndex = (int)vm.Parametres.Theme;
        ChoixLangue.SelectedIndex = (int)vm.Parametres.Langue;
        ChoixPlacement.SelectedIndex = vm.Parametres.IllustratorIncorporer ? 1 : 0;
        TexteCheminBase.Text = BaseDeDonnees.CheminParDefaut;
        AfficherDossiersSuivis();
        AfficherSites();
        AfficherBloqueur();
        AjusterHauteur(fenetrePrincipale);
        _initialisation = false;
    }

    /// <summary>
    /// Un peu moins haute que la fenêtre principale, et centrée sur elle.
    /// Si la fenêtre principale est agrandie, on se base sur la hauteur de l'écran.
    /// </summary>
    private void AjusterHauteur(Window principale)
    {
        // Zone occupée par la fenêtre principale (l'écran entier si elle est agrandie).
        var zone = principale.WindowState == WindowState.Maximized
            ? SystemParameters.WorkArea
            : new Rect(principale.Left, principale.Top, principale.ActualWidth, principale.ActualHeight);
        WindowStartupLocation = WindowStartupLocation.Manual;
        Height = Math.Max(300, zone.Height - 2 * MargeVerticale);
        Top = zone.Top + (zone.Height - Height) / 2;
        Left = zone.Left + (zone.Width - Width) / 2;
    }

    /// <summary>Écart laissé en haut et en bas par rapport à la fenêtre principale.</summary>
    private const double MargeVerticale = 32;

    // ---- Bloqueur de publicités du navigateur intégré ------------------------------------------

    /// <summary>Le bouton affiche le nom du fichier choisi, ou « Sélectionner un fichier .zip » s'il n'y en a pas.</summary>
    private void AfficherBloqueur(string? erreur = null)
    {
        var nom = ServiceExtensions.NomInstalle();
        TextePub.Text = nom is null ? Textes.T("Pub.Choisir") : nom + ".zip";
        TextePub.ToolTip = nom is null ? null : nom + ".zip";
        BoutonRetirerPub.Visibility = nom is null ? Visibility.Collapsed : Visibility.Visible;
        ErreurPub.Text = erreur ?? "";
        ErreurPub.Visibility = erreur is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void BoutonChoisirPub_Click(object sender, RoutedEventArgs e)
    {
        var choix = new Microsoft.Win32.OpenFileDialog
        {
            Title = Textes.T("Pub.Choisir"),
            Filter = "Extension (*.zip)|*.zip",
            InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
        };
        if (choix.ShowDialog(this) != true) return;
        AfficherBloqueur(ServiceExtensions.InstallerDepuisZip(choix.FileName));
    }

    /// <summary>Retire le bloqueur, après confirmation (même fenêtre que pour supprimer un dossier).</summary>
    private async void BoutonRetirerPub_Click(object sender, RoutedEventArgs e)
    {
        var confirmation = new Wpf.Ui.Controls.MessageBox
        {
            Owner = this,
            Title = Textes.T("Pub.ConfirmTitre"),
            Content = Textes.T("Pub.Confirm", ServiceExtensions.NomInstalle() + ".zip"),
            PrimaryButtonText = Textes.T("Pub.Retirer"),
            CloseButtonText = Textes.T("Bouton.Annuler"),
            IsSecondaryButtonEnabled = false,
        };
        if (await confirmation.ShowDialogAsync() != Wpf.Ui.Controls.MessageBoxResult.Primary)
            return;
        try
        {
            ServiceExtensions.Retirer();
            AfficherBloqueur();
        }
        catch (IOException erreur)
        {
            AfficherBloqueur(erreur.Message);
        }
    }

    // ---- Sites de ressources : logiciels concernés et comptes de connexion automatique ----------

    /// <summary>
    /// Une section dépliable par site : en haut, les logiciels pour lesquels il est utile (leurs logos
    /// s'affichent dans le menu du bouton globe) ; en dessous, ses comptes de connexion.
    /// </summary>
    private void AfficherSites(string? siteADeplier = null)
    {
        SectionsSites.Children.Clear();
        foreach (var site in SiteWeb.Tous(_vm.Parametres))
        {
            var contenu = new StackPanel();
            System.Windows.Documents.TextElement.SetFontSize(contenu, 14);

            if (site.EstPersonnel)
            {
                // Site ajouté par l'utilisateur : son adresse et un bouton pour le supprimer.
                var ligne = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
                var supprimer = new Wpf.Ui.Controls.Button
                {
                    Content = Textes.T("Param.SupprimerSite"),
                    Icon = new SymbolIcon(SymbolRegular.Delete24),
                    Margin = new Thickness(8, 0, 0, 0),
                };
                supprimer.Click += async (_, _) => await SupprimerSiteAsync(site);
                DockPanel.SetDock(supprimer, Dock.Right);
                ligne.Children.Add(supprimer);
                ligne.Children.Add(new System.Windows.Controls.TextBlock
                {
                    Text = site.Accueil, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = site.Accueil,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (System.Windows.Media.Brush)FindResource("TextFillColorSecondaryBrush"),
                });
                contenu.Children.Add(ligne);
            }

            // Afficher ou masquer le site dans le menu du bouton globe.
            var afficher = new CheckBox
            {
                Content = Textes.T("Param.AfficherSite"),
                IsChecked = !site.EstMasque(_vm.Parametres),
                Margin = new Thickness(0, 0, 0, 12),
            };
            afficher.Click += (_, _) => site.Masquer(_vm.Parametres, afficher.IsChecked != true);
            contenu.Children.Add(afficher);

            contenu.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = Textes.T("Param.LogicielsSite"), TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6),
            });

            var choisis = site.Logiciels(_vm.Parametres);
            var cases = new WrapPanel { Margin = new Thickness(0, 0, 0, 16) };
            var boutons = new List<(Section Logiciel, CheckBox Case)>();
            foreach (var logiciel in LogosLogiciels.Logiciels)
            {
                var libelle = new StackPanel { Orientation = Orientation.Horizontal };
                libelle.Children.Add(LogosLogiciels.Logo(logiciel));
                libelle.Children.Add(new System.Windows.Controls.TextBlock
                {
                    Text = logiciel.Libelle(), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                });
                var caseACocher = new CheckBox { Content = libelle, IsChecked = choisis.Contains(logiciel), Margin = new Thickness(0, 0, 24, 0) };
                // Chaque changement est enregistré tout de suite.
                caseACocher.Click += (_, _) =>
                    site.ChoisirLogiciels(_vm.Parametres, boutons.Where(b => b.Case.IsChecked == true).Select(b => b.Logiciel));
                boutons.Add((logiciel, caseACocher));
                cases.Children.Add(caseACocher);
            }
            contenu.Children.Add(cases);

            // Comptes : connexion complète pour BiblioCAD et BIMobject, champs remplis pour les autres sites.
            contenu.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = site.ConnexionAutomatique ? Textes.T("Param.ComptesSite") : Textes.T("Param.ComptesSiteRemplis"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6),
            });
            contenu.Children.Add(new ComptesSite(site, _vm.Parametres));

            SectionsSites.Children.Add(new Expander
            {
                // Dans le cadre : un petit écart entre les sites, aucun au-dessus du premier.
                Margin = new Thickness(0, SectionsSites.Children.Count == 0 ? 0 : 12, 0, 0),
                FontSize = 16,
                Header = site.Nom,
                Content = contenu,
                IsExpanded = site.Nom == siteADeplier,
            });
        }
    }

    private void BoutonAjouterSite_Click(object sender, RoutedEventArgs e) => AjouterSite();

    /// <summary>« Ajouter un site » : le bouton laisse place au formulaire, curseur dans le champ du nom.</summary>
    private void BoutonOuvrirAjoutSite_Click(object sender, RoutedEventArgs e) => AfficherFormulaireSite(true);

    private void BoutonAnnulerSite_Click(object sender, RoutedEventArgs e) => AfficherFormulaireSite(false);

    /// <summary>Affiche le formulaire (et cache le bouton), ou l'inverse en vidant les champs.</summary>
    private void AfficherFormulaireSite(bool visible)
    {
        FormulaireSite.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        BoutonOuvrirAjoutSite.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
        if (visible)
        {
            SaisieNomSite.Focus();
            return;
        }
        SaisieNomSite.Text = "";
        SaisieAdresseSite.Text = "";
        ErreurSite.Visibility = Visibility.Collapsed;
    }

    /// <summary>Entrée dans le champ de l'adresse = « Ajouter ».</summary>
    private void SaisieAdresseSite_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Enter) return;
        e.Handled = true;
        AjouterSite();
    }

    /// <summary>Ajoute le site tapé ; la section du nouveau site s'ouvre pour cocher ses logiciels.</summary>
    private void AjouterSite()
    {
        var nom = SaisieNomSite.Text.Trim();
        var erreur = SiteWeb.AjouterPersonnel(_vm.Parametres, nom, SaisieAdresseSite.Text);
        ErreurSite.Text = erreur ?? "";
        ErreurSite.Visibility = erreur is null ? Visibility.Collapsed : Visibility.Visible;
        if (erreur is not null) return;
        AfficherFormulaireSite(false);
        AfficherSites(nom);
    }

    /// <summary>Supprime un site ajouté, après confirmation. La bibliothèque n'est pas touchée.</summary>
    private async Task SupprimerSiteAsync(SiteWeb site)
    {
        var confirmation = new Wpf.Ui.Controls.MessageBox
        {
            Owner = this,
            Title = Textes.T("Site.ConfirmTitre"),
            Content = Textes.T("Site.Confirm", site.Nom),
            PrimaryButtonText = Textes.T("Param.SupprimerSite"),
            CloseButtonText = Textes.T("Bouton.Annuler"),
            IsSecondaryButtonEnabled = false,
        };
        if (await confirmation.ShowDialogAsync() != Wpf.Ui.Controls.MessageBoxResult.Primary)
            return;
        site.SupprimerPersonnel(_vm.Parametres);
        AfficherSites();
    }

    private void AfficherDossiersSuivis()
    {
        var dossiers = _vm.ListerDossiersSuivis();
        ListeDossiersSuivis.ItemsSource = dossiers;
        TexteAucunDossier.Visibility = dossiers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void BoutonNePlusSuivre_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string dossier) return;
        _vm.RetirerDossierSuivi(dossier);
        AfficherDossiersSuivis();
    }

    private void ChoixTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initialisation || ChoixTheme.SelectedIndex < 0) return;
        var theme = (ThemeChoisi)ChoixTheme.SelectedIndex;
        _vm.Parametres.Theme = theme;
        _vm.Parametres.Enregistrer();
        ServiceTheme.Appliquer(theme, _fenetrePrincipale);
    }

    /// <summary>
    /// Vrai si l'utilisateur a cliqué sur « Appliquer » : la fenêtre principale doit alors être
    /// reconstruite dans la nouvelle langue (sans fermer le logiciel).
    /// </summary>
    public bool ReconstructionDemandee { get; private set; }

    /// <summary>La langue est enregistrée tout de suite, et appliquée avec le bouton « Appliquer ».</summary>
    private void ChoixLangue_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initialisation || ChoixLangue.SelectedIndex < 0) return;
        _vm.Parametres.Langue = (LangueChoisie)ChoixLangue.SelectedIndex;
        _vm.Parametres.Enregistrer();
        var aAppliquer = _vm.Parametres.Langue != Textes.Langue;
        TexteLangue.Visibility = aAppliquer ? Visibility.Visible : Visibility.Collapsed;
        BoutonAppliquer.IsEnabled = aAppliquer;
    }

    /// <summary>Illustrator : en lien ou incorporé (appliqué tout de suite, aux prochains placements).</summary>
    private void ChoixPlacement_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initialisation || ChoixPlacement.SelectedIndex < 0) return;
        _vm.Parametres.IllustratorIncorporer = ChoixPlacement.SelectedIndex == 1;
        _vm.Parametres.Enregistrer();
    }

    private void BoutonAppliquer_Click(object sender, RoutedEventArgs e)
    {
        ReconstructionDemandee = true;
        Close();
    }

    private void BoutonOuvrirBase_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(InfosApplication.DossierDonnees);
        Process.Start("explorer.exe", InfosApplication.DossierDonnees);
    }

    private void BoutonViderCache_Click(object sender, RoutedEventArgs e)
    {
        ServiceVignettes.ViderCache();
        TexteCache.Text = Textes.T("Param.CacheVide");
    }

    private void BoutonFermer_Click(object sender, RoutedEventArgs e) => Close();

    // ---- Doublons et sauvegarde ----------------------------------------------------------------

    private void BoutonRechercheOrdinateur_Click(object sender, RoutedEventArgs e) =>
        new RechercheOrdinateurWindow(_vm) { Owner = this }.ShowDialog();

    private void BoutonDoublons_Click(object sender, RoutedEventArgs e) =>
        new DoublonsWindow(_vm) { Owner = this }.ShowDialog();

    /// <summary>Ouvre la fenêtre « Partager des éléments » (un .zip de copies, au choix des sections / dossiers).</summary>
    private void BoutonPartager_Click(object sender, RoutedEventArgs e) =>
        new PartageWindow(_vm) { Owner = this }.ShowDialog();

    /// <summary>Message sous les boutons de sauvegarde (rouge en cas d'erreur).</summary>
    private void AfficherSauvegarde(string texte, bool erreur)
    {
        TexteSauvegarde.Text = texte;
        TexteSauvegarde.Foreground = erreur
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xE0, 0x45, 0x3A))
            : (System.Windows.Media.Brush)FindResource("TextFillColorSecondaryBrush");
        TexteSauvegarde.Visibility = Visibility.Visible;
    }

    /// <summary>« Sauvegarder… » : choix de l'emplacement, puis création du .zip.</summary>
    private void BoutonSauvegarder_Click(object sender, RoutedEventArgs e)
    {
        var choix = new Microsoft.Win32.SaveFileDialog
        {
            Title = Textes.T("Param.Sauvegarder"),
            Filter = "Sauvegarde ArchiThèque (*.zip)|*.zip",
            FileName = $"ArchiThèque {DateTime.Now:yyyy-MM-dd}.zip",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (choix.ShowDialog(this) != true) return;
        try
        {
            Sauvegarde.Creer(choix.FileName, InfosApplication.DossierDonnees);
            AfficherSauvegarde(Textes.T("Sauvegarde.Faite", choix.FileName), erreur: false);
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            AfficherSauvegarde(Textes.T("Sauvegarde.Erreur", erreur.Message), erreur: true);
        }
    }

    /// <summary>
    /// « Restaurer… » : choix du .zip, vérification, confirmation, puis redémarrage d'ArchiThèque.
    /// La restauration elle-même a lieu au démarrage (l'état actuel est gardé dans « sauvegardes »).
    /// </summary>
    private async void BoutonRestaurer_Click(object sender, RoutedEventArgs e)
    {
        var choix = new Microsoft.Win32.OpenFileDialog
        {
            Title = Textes.T("Param.Restaurer"),
            Filter = "Sauvegarde ArchiThèque (*.zip)|*.zip",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (choix.ShowDialog(this) != true) return;
        if (Sauvegarde.Verifier(choix.FileName) is { } cle)
        {
            AfficherSauvegarde(Textes.T(cle), erreur: true);
            return;
        }

        var confirmation = new Wpf.Ui.Controls.MessageBox
        {
            Owner = this,
            Title = Textes.T("Param.Restaurer"),
            Content = Textes.T("Sauvegarde.Confirm", Path.GetFileName(choix.FileName)),
            PrimaryButtonText = Textes.T("Sauvegarde.Redemarrer"),
            CloseButtonText = Textes.T("Bouton.Annuler"),
            IsSecondaryButtonEnabled = false,
        };
        if (await confirmation.ShowDialogAsync() != Wpf.Ui.Controls.MessageBoxResult.Primary)
            return;

        try
        {
            Sauvegarde.PreparerRestauration(choix.FileName, InfosApplication.DossierDonnees);
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
        {
            AfficherSauvegarde(Textes.T("Sauvegarde.Erreur", erreur.Message), erreur: true);
            return;
        }
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { ArgumentList = { "--attendre", Environment.ProcessId.ToString() } });
        Application.Current.Shutdown();
    }
}
