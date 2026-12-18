using System.IO;
using System.Windows;
using ArchiTheque.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Win32;
using Wpf.Ui.Controls;

namespace ArchiTheque.App;

/// <summary>Un fichier téléchargé et le dossier où le ranger.</summary>
public sealed partial class LigneRangement : ObservableObject
{
    public required string Source { get; init; }
    public string Nom => Path.GetFileName(Source);

    [ObservableProperty]
    private string _dossier = "";

    [ObservableProperty]
    private bool _garder = true;
}

/// <summary>
/// « Ranger les fichiers téléchargés » : ArchiThèque suggère un dossier pour chaque fichier selon son extension,
/// l'utilisateur le garde ou en choisit un autre. Le dossier doit être dans une bibliothèque suivie, sinon
/// le fichier n'apparaîtrait pas dans ArchiThèque. Cette fenêtre ne copie rien elle-même.
/// </summary>
public partial class RangementWindow : FluentWindow
{
    private readonly IReadOnlyList<string> _dossiersSuivis;
    private readonly List<LigneRangement> _lignes;

    /// <summary>Fichiers à copier et dossier choisi pour chacun (rempli quand on clique « Ranger »).</summary>
    public IReadOnlyList<(string Source, string Destination)> Choix { get; private set; } = [];

    public RangementWindow(IReadOnlyList<string> fichiers, IReadOnlyList<string> dossiersSuivis)
    {
        InitializeComponent();
        _dossiersSuivis = dossiersSuivis;
        Title = Textes.T("Rangement.Titre");
        BarreTitre.Title = Title;
        _lignes = fichiers.Select(f => new LigneRangement
        {
            Source = f,
            Dossier = RangementTelechargement.SuggererDossier(f, dossiersSuivis) ?? dossiersSuivis[0],
        }).ToList();
        Lignes.ItemsSource = _lignes;
    }

    private void BoutonChanger_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not LigneRangement ligne) return;
        var choix = new OpenFolderDialog
        {
            Title = Textes.T("Rangement.Titre"),
            InitialDirectory = Directory.Exists(ligne.Dossier) ? ligne.Dossier : _dossiersSuivis[0],
        };
        if (choix.ShowDialog(this) == true)
            ligne.Dossier = choix.FolderName;
    }

    private void BoutonRanger_Click(object sender, RoutedEventArgs e)
    {
        var gardees = _lignes.Where(l => l.Garder).ToList();
        var horsBibliotheque = gardees.FirstOrDefault(l =>
            RangementTelechargement.BibliothequeContenant(l.Dossier, _dossiersSuivis) is null);
        if (horsBibliotheque is not null)
        {
            TexteErreur.Text = Textes.T("Rangement.HorsBibliotheque", horsBibliotheque.Dossier,
                string.Join(", ", _dossiersSuivis));
            TexteErreur.Visibility = Visibility.Visible;
            return;
        }
        Choix = gardees.Select(l => (l.Source, l.Dossier)).ToList();
        DialogResult = true;
    }

    private void BoutonAnnuler_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
