using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using ArchiTheque.App.ViewModels;
using ArchiTheque.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;
using Wpf.Ui.Controls;

namespace ArchiTheque.App;

/// <summary>Un dossier de l'ordinateur qui contient des fichiers trouvés : sa case coche tous ses fichiers.</summary>
public sealed class DossierTrouve(string chemin, Action surChangement) : ObservableObject
{
    private bool _enCours;

    public string Chemin { get; } = chemin;
    public List<LigneTrouvee> Fichiers { get; } = [];
    public string Libelle => $"{Chemin}  ({Fichiers.Count})";

    /// <summary>Tout coché, rien de coché, ou « en partie » (null).</summary>
    public bool? Coche
    {
        get => Fichiers.All(f => f.Coche) ? true : Fichiers.Any(f => f.Coche) ? null : false;
        set
        {
            _enCours = true; // un seul recalcul à la fin, pas un par fichier
            foreach (var fichier in Fichiers) fichier.Coche = value == true;
            _enCours = false;
            Rafraichir();
        }
    }

    public void Rafraichir()
    {
        if (_enCours) return;
        OnPropertyChanged(nameof(Coche));
        surChangement();
    }
}

/// <summary>Un fichier trouvé sur l'ordinateur.</summary>
public sealed class LigneTrouvee(FichierTrouve fichier, DossierTrouve dossier) : ObservableObject
{
    private bool _coche;

    public FichierTrouve Fichier { get; } = fichier;
    public string Nom => Path.GetFileName(Fichier.Chemin);
    public string Taille => Textes.Taille(Fichier.Taille);
    public string Note => Fichier.EnDouble ? Textes.T("Scan.Double") : "";
    public string Cle => RechercheOrdinateur.Cle(Nom, Fichier.Taille);

    public bool Coche
    {
        get => _coche;
        set
        {
            if (SetProperty(ref _coche, value)) dossier.Rafraichir();
        }
    }
}

/// <summary>
/// « Rechercher sur l'ordinateur » (Paramètres → Dossiers suivis) : liste les fichiers Revit et AutoCAD des disques
/// cochés, puis copie dans la bibliothèque ceux que l'utilisateur choisit. Les originaux sont conservés par défaut ;
/// s'il demande de les supprimer, chacun part à la Corbeille, après confirmation et vérification de sa copie.
/// </summary>
public partial class RechercheOrdinateurWindow : FluentWindow
{
    private readonly MainViewModel _vm;
    private readonly IReadOnlyList<string> _suivis;
    private List<DossierTrouve> _dossiers = [];
    private string _destinationRevit = "";
    private string _destinationAutoCAD = "";
    private CancellationTokenSource? _travail; // recherche ou copie en cours
    private bool _groupe;                      // changement de beaucoup de cases à la fois

    public RechercheOrdinateurWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        _suivis = vm.ListerDossiersSuivis().Where(Directory.Exists).ToList();
        AfficherDisques();
        MettreAJourTotal();
        if (_suivis.Count == 0)
        {
            AfficherErreur(Textes.T("Nav.AucuneBibliotheque"));
            BoutonRechercher.IsEnabled = false;
            ZoneCopie.IsEnabled = false;
            return;
        }
        _destinationRevit = RangementTelechargement.SuggererDossier("x.rfa", _suivis) ?? _suivis[0];
        _destinationAutoCAD = RangementTelechargement.SuggererDossier("x.dwg", _suivis) ?? _suivis[0];
        AfficherDestinations();
    }

    /// <summary>Une case par disque branché ; ceux du réseau sont décochés au départ (recherche longue).</summary>
    private void AfficherDisques()
    {
        foreach (var disque in DriveInfo.GetDrives())
        {
            try
            {
                if (disque.DriveType is DriveType.CDRom or DriveType.Ram || !disque.IsReady) continue;
                var nom = disque.VolumeLabel.Length > 0 ? $"{disque.VolumeLabel} ({disque.Name})" : disque.Name;
                Disques.Children.Add(new CheckBox
                {
                    Content = nom, Tag = disque.Name, IsChecked = disque.DriveType != DriveType.Network,
                    Margin = new Thickness(0, 0, 24, 0),
                });
            }
            catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
            {
                // Disque débranché ou illisible : il n'est pas proposé.
            }
        }
    }

    // ---- Recherche ------------------------------------------------------------------------------

    private async void BoutonRechercher_Click(object sender, RoutedEventArgs e)
    {
        var racines = Disques.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (string)c.Tag).ToList();
        if (racines.Count == 0) return;
        _dossiers = [];
        AfficherLignes();
        var jeton = Commencer();
        AfficherEtat(Textes.T("Scan.EnCours", 0, racines[0]));
        try
        {
            var connus = _vm.TousLesElements.Select(x => new FichierConnu(Path.GetFileName(x.Chemin), x.Donnees.Taille, x.Donnees.Empreinte)).ToList();
            var (trouves, masques) = await Task.Run(() => RechercheOrdinateur.Chercher(racines, _suivis, connus, RechercheOrdinateur.FichiersAutodesk(),
                (dossier, nombre) => Dispatcher.BeginInvoke(() =>
                {
                    if (_travail is not null) AfficherEtat(Textes.T("Scan.EnCours", nombre, dossier));
                }), jeton));

            foreach (var groupe in trouves.GroupBy(f => Path.GetDirectoryName(f.Chemin)!, StringComparer.OrdinalIgnoreCase))
            {
                var dossier = new DossierTrouve(groupe.Key, MettreAJourTotal);
                dossier.Fichiers.AddRange(groupe.Select(f => new LigneTrouvee(f, dossier)));
                _dossiers.Add(dossier);
            }
            AfficherLignes();
            Terminer(Textes.T(jeton.IsCancellationRequested ? "Scan.Interrompu" : "Scan.Fini", trouves.Count)
                + (masques > 0 ? " " + Textes.T("Scan.Masques", masques) : ""));
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
        {
            Terminer("");
            AfficherErreur(erreur.Message);
        }
    }

    /// <summary>Liste à plat : chaque dossier, suivi de ses fichiers.</summary>
    private void AfficherLignes()
    {
        Lignes.ItemsSource = _dossiers.SelectMany(d => d.Fichiers.Cast<object>().Prepend(d)).ToList();
        BarreSelection.Visibility = _dossiers.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        MettreAJourTotal();
    }

    private void BoutonArreter_Click(object sender, RoutedEventArgs e) => _travail?.Cancel();

    /// <summary>Début d'un travail long : seul « Arrêter » reste utilisable.</summary>
    private CancellationToken Commencer()
    {
        _travail = new CancellationTokenSource();
        TexteErreur.Visibility = Visibility.Collapsed;
        Activer(false);
        return _travail.Token;
    }

    private void Terminer(string message)
    {
        _travail?.Dispose();
        _travail = null;
        Activer(true);
        AfficherEtat(message);
        MettreAJourTotal();
    }

    private void Activer(bool actif)
    {
        BoutonRechercher.Visibility = actif ? Visibility.Visible : Visibility.Collapsed;
        BoutonArreter.Visibility = actif ? Visibility.Collapsed : Visibility.Visible;
        Disques.IsEnabled = BarreSelection.IsEnabled = Lignes.IsEnabled = ZoneCopie.IsEnabled = BoutonFermer.IsEnabled = actif;
        BoutonCopier.IsEnabled = false; // remis par MettreAJourTotal
    }

    /// <summary>Fermeture pendant un travail : on l'arrête proprement (fichier en cours terminé), la fenêtre reste.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        if (_travail is not null)
        {
            _travail.Cancel();
            e.Cancel = true;
        }
        base.OnClosing(e);
    }

    // ---- Choix ----------------------------------------------------------------------------------

    private List<LigneTrouvee> Choisis() => _dossiers.SelectMany(d => d.Fichiers).Where(f => f.Coche).ToList();

    private void MettreAJourTotal()
    {
        if (_groupe) return;
        var choisis = Choisis();
        TexteTotal.Text = Textes.T("Partage.Total", choisis.Count, Textes.Taille(choisis.Sum(c => c.Fichier.Taille)));
        BoutonCopier.IsEnabled = choisis.Count > 0 && _travail is null;
    }

    private void Cocher(Func<LigneTrouvee, bool> choix)
    {
        _groupe = true;
        foreach (var fichier in _dossiers.SelectMany(d => d.Fichiers)) fichier.Coche = choix(fichier);
        _groupe = false;
        MettreAJourTotal();
    }

    private void BoutonToutCocher_Click(object sender, RoutedEventArgs e) => Cocher(f => !f.Fichier.EnDouble);

    private void BoutonToutDecocher_Click(object sender, RoutedEventArgs e) => Cocher(_ => false);

    private void BoutonDestinationRevit_Click(object sender, RoutedEventArgs e)
    {
        _destinationRevit = ChoisirDestination(_destinationRevit);
        AfficherDestinations();
    }

    private void BoutonDestinationAutoCAD_Click(object sender, RoutedEventArgs e)
    {
        _destinationAutoCAD = ChoisirDestination(_destinationAutoCAD);
        AfficherDestinations();
    }

    /// <summary>Choix d'un dossier ; il doit être dans une bibliothèque suivie, sinon ArchiThèque ne l'afficherait pas.</summary>
    private string ChoisirDestination(string actuelle)
    {
        var choix = new OpenFolderDialog { Title = Textes.T("Scan.Titre"), InitialDirectory = Directory.Exists(actuelle) ? actuelle : _suivis[0] };
        if (choix.ShowDialog(this) != true) return actuelle;
        if (RangementTelechargement.BibliothequeContenant(choix.FolderName, _suivis) is null)
        {
            AfficherErreur(Textes.T("Rangement.HorsBibliotheque", choix.FolderName, string.Join(", ", _suivis)));
            return actuelle;
        }
        TexteErreur.Visibility = Visibility.Collapsed;
        return choix.FolderName;
    }

    private void AfficherDestinations()
    {
        TexteDestinationRevit.Text = _destinationRevit;
        TexteDestinationRevit.ToolTip = _destinationRevit;
        TexteDestinationAutoCAD.Text = _destinationAutoCAD;
        TexteDestinationAutoCAD.ToolTip = _destinationAutoCAD;
    }

    // ---- Copie ----------------------------------------------------------------------------------

    private async void BoutonCopier_Click(object sender, RoutedEventArgs e)
    {
        var choisis = Choisis();
        var supprimer = ChoixSupprimer.IsChecked == true;
        string Destination(LigneTrouvee l) => l.Fichier.Section == Section.Revit ? _destinationRevit : _destinationAutoCAD;
        if (PlaceInsuffisante(choisis, Destination) is { } manque)
        {
            AfficherErreur(manque);
            return;
        }
        if (supprimer && !await ConfirmerAsync(choisis.Count)) return;

        var jeton = Commencer();
        var copies = new List<LigneTrouvee>();
        var echecs = new List<string>();
        int supprimes = 0, gardes = 0;
        await Task.Run(() =>
        {
            foreach (var ligne in choisis)
            {
                if (jeton.IsCancellationRequested) break;
                var numero = copies.Count + echecs.Count + 1;
                Dispatcher.BeginInvoke(() =>
                {
                    if (_travail is not null) AfficherEtat(Textes.T("Scan.Copie", numero, choisis.Count, ligne.Nom));
                });
                try
                {
                    RechercheOrdinateur.CopierEtVerifier(ligne.Fichier.Chemin, Destination(ligne));
                    copies.Add(ligne);
                }
                catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
                {
                    echecs.Add($"{ligne.Nom} ({erreur.Message})");
                    continue; // pas de copie sûre : l'original n'est pas touché
                }
                if (!supprimer) continue;
                if (MettreALaCorbeille(ligne.Fichier.Chemin)) supprimes++;
                else gardes++;
            }
        });

        var bibliotheques = copies.Select(l => RangementTelechargement.BibliothequeContenant(Destination(l), _suivis)!)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        try
        {
            while (_vm.IndexationEnCours)
                await Task.Delay(300); // une actualisation est déjà en cours : on attend qu'elle finisse
            foreach (var racine in bibliotheques)
                await _vm.IndexerAsync(racine);
        }
        catch (Exception erreur)
        {
            echecs.Add(erreur.Message); // les copies sont faites ; « Actualiser » les affichera
        }

        // Les fichiers copiés quittent la liste, avec leurs doubles : ils sont maintenant dans la bibliothèque.
        var faits = copies.Select(l => l.Cle).ToHashSet();
        foreach (var dossier in _dossiers) dossier.Fichiers.RemoveAll(l => faits.Contains(l.Cle));
        _dossiers.RemoveAll(d => d.Fichiers.Count == 0);
        AfficherLignes();
        Terminer(string.Join(" ", new[]
        {
            Textes.T("Scan.CopieFinie", copies.Count),
            supprimes > 0 ? Textes.T("Scan.Supprimes", supprimes) : "",
            gardes > 0 ? Textes.T("Scan.NonSupprimes", gardes) : "",
        }.Where(t => t.Length > 0)));
        if (echecs.Count > 0) AfficherErreur(Textes.T("Scan.Echecs", echecs.Count, echecs[0]));
    }

    /// <summary>
    /// Envoie un original à la Corbeille. Renvoie faux s'il est gardé : fichier ouvert ou protégé, ou disque sans
    /// Corbeille (clé USB, réseau), où Windows l'effacerait pour de bon.
    /// </summary>
    private bool MettreALaCorbeille(string fichier)
    {
        try
        {
            if (new DriveInfo(Path.GetPathRoot(fichier)!).DriveType != DriveType.Fixed) return false;
            if (RangementTelechargement.BibliothequeContenant(Path.GetDirectoryName(fichier)!, _suivis) is not null) return false;
            FileSystem.DeleteFile(fichier, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            return !File.Exists(fichier);
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException or OperationCanceledException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Message si un des disques de destination n'a pas assez de place, sinon null.</summary>
    private static string? PlaceInsuffisante(List<LigneTrouvee> choisis, Func<LigneTrouvee, string> destination)
    {
        foreach (var disque in choisis.GroupBy(l => Path.GetPathRoot(destination(l)) ?? "", StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var taille = disque.Sum(l => l.Fichier.Taille);
                var libre = new DriveInfo(disque.Key).AvailableFreeSpace;
                if (taille > libre)
                    return Textes.T("Scan.PlaceInsuffisante", disque.Key, Textes.Taille(taille), Textes.Taille(libre));
            }
            catch (Exception erreur) when (erreur is IOException or ArgumentException or UnauthorizedAccessException)
            {
                // Place inconnue (dossier réseau) : la copie signalera elle-même un disque plein.
            }
        }
        return null;
    }

    private async Task<bool> ConfirmerAsync(int nombre)
    {
        var confirmation = new Wpf.Ui.Controls.MessageBox
        {
            Owner = this,
            Title = Textes.T("Scan.ConfirmTitre"),
            Content = Textes.T("Scan.Confirm", nombre),
            PrimaryButtonText = Textes.T("Scan.ConfirmOui"),
            CloseButtonText = Textes.T("Bouton.Annuler"),
            IsSecondaryButtonEnabled = false,
        };
        return await confirmation.ShowDialogAsync() == Wpf.Ui.Controls.MessageBoxResult.Primary;
    }

    private void AfficherEtat(string texte)
    {
        TexteEtat.Text = texte;
        TexteEtat.ToolTip = texte;
        TexteEtat.Visibility = texte.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AfficherErreur(string texte)
    {
        TexteErreur.Text = texte;
        TexteErreur.Visibility = Visibility.Visible;
    }

    private void BoutonFermer_Click(object sender, RoutedEventArgs e) => Close();
}
