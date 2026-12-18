using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using ArchiTheque.App.ViewModels;
using ArchiTheque.Core;
using Wpf.Ui.Controls;

namespace ArchiTheque.App;

/// <summary>
/// Fenêtre « Partager des éléments » (ouverte depuis Paramètres → Sauvegarde) : l'arbre des sections et
/// dossiers avec une case devant chacun. Chaque case concerne les éléments rangés directement à cet endroit ;
/// cocher une branche coche aussi tout ce qu'elle contient. Le .zip créé contient des copies.
/// </summary>
public partial class PartageWindow : FluentWindow
{
    private readonly MainViewModel _vm;

    /// <summary>Une ligne de l'arbre : sa case, son endroit, ses éléments directs et ses sous-lignes.</summary>
    private sealed record Ligne(CheckBox Case, Section Section, long? DossierId, IReadOnlyList<ElementViewModel> Elements, List<Ligne> Enfants);

    private readonly List<Ligne> _lignes = [];
    private string? _dernierZip;

    public PartageWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        foreach (var section in Enum.GetValues<Section>())
            AjouterLigne(section, null, section.Libelle(), 0);
        MettreAJourTotal();
    }

    /// <summary>Ajoute la ligne d'une section ou d'un dossier, puis celles de ses sous-dossiers (décalées).</summary>
    private Ligne AjouterLigne(Section section, long? dossierId, string nom, int profondeur)
    {
        var elements = _vm.TousLesElements
            .Where(e => e.Donnees.Dossiers.TryGetValue(section, out var d) && d == dossierId).ToList();
        var caseACocher = new CheckBox
        {
            Content = $"{nom}  ({elements.Count})",
            Margin = new Thickness(profondeur * 24, 2, 0, 2),
            FontWeight = profondeur == 0 ? FontWeights.SemiBold : FontWeights.Normal,
        };
        var ligne = new Ligne(caseACocher, section, dossierId, elements, []);
        _lignes.Add(ligne);
        ListeNoeuds.Children.Add(caseACocher);

        foreach (var dossier in _vm.DossiersVirtuels.Values
                     .Where(d => d.Section == section && d.ParentId == dossierId)
                     .OrderBy(d => d.Nom, StringComparer.CurrentCultureIgnoreCase))
            ligne.Enfants.Add(AjouterLigne(section, dossier.Id, dossier.Nom, profondeur + 1));

        // Cocher / décocher une branche fait de même pour tout ce qu'elle contient.
        caseACocher.Click += (_, _) =>
        {
            Cocher(ligne.Enfants, caseACocher.IsChecked == true);
            MettreAJourTotal();
        };
        return ligne;
    }

    private static void Cocher(IEnumerable<Ligne> lignes, bool coche)
    {
        foreach (var ligne in lignes)
        {
            ligne.Case.IsChecked = coche;
            Cocher(ligne.Enfants, coche);
        }
    }

    /// <summary>Éléments choisis, chacun à l'endroit coché (un élément peut être à deux endroits).</summary>
    private List<ElementAPartager> Choisis() =>
        _lignes.Where(l => l.Case.IsChecked == true)
            .SelectMany(l => l.Elements.Select(e => new ElementAPartager(e.Donnees, l.Section, l.DossierId)))
            .ToList();

    private void MettreAJourTotal()
    {
        var choisis = Choisis();
        var taille = choisis.Sum(c => c.Ressource.Taille);
        TexteTotal.Text = Textes.T("Partage.Total", choisis.Count, Textes.Taille(taille));
        BoutonPartager.IsEnabled = choisis.Count > 0;
    }

    private void BoutonToutCocher_Click(object sender, RoutedEventArgs e)
    {
        Cocher(_lignes, true);
        MettreAJourTotal();
    }

    private void BoutonToutDecocher_Click(object sender, RoutedEventArgs e)
    {
        Cocher(_lignes, false);
        MettreAJourTotal();
    }

    /// <summary>Choix de l'emplacement du .zip, puis création en arrière-plan (la fenêtre reste utilisable).</summary>
    private async void BoutonPartager_Click(object sender, RoutedEventArgs e)
    {
        var choisis = Choisis();
        var choix = new Microsoft.Win32.SaveFileDialog
        {
            Title = Textes.T("Partage.Titre"),
            Filter = "Archive .zip (*.zip)|*.zip",
            FileName = $"ArchiThèque - partage {DateTime.Now:yyyy-MM-dd}.zip",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (choix.ShowDialog(this) != true) return;

        BoutonPartager.IsEnabled = false;
        BoutonFermer.IsEnabled = false;
        BoutonAfficher.Visibility = Visibility.Collapsed;
        ListeNoeuds.IsEnabled = false;
        var interfaceUtilisateur = Dispatcher;
        AfficherEtat(Textes.T("Partage.EnCours", 0, choisis.Count), erreur: false);
        try
        {
            var dossiers = _vm.DossiersVirtuels;
            var resultat = await Task.Run(() => Partage.Creer(choix.FileName, choisis, dossiers,
                n => interfaceUtilisateur.BeginInvoke(() => TexteEtat.Text = Textes.T("Partage.EnCours", n, choisis.Count))));
            var message = Textes.T("Partage.Fait", resultat.Elements, resultat.Fichiers, Textes.Taille(resultat.Taille));
            if (resultat.Manquants > 0) message += " " + Textes.T("Partage.Manquants", resultat.Manquants);
            AfficherEtat(message, erreur: false);
            _dernierZip = choix.FileName;
            BoutonAfficher.Visibility = Visibility.Visible;
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
        {
            AfficherEtat(Textes.T("Sauvegarde.Erreur", erreur.Message), erreur: true);
        }
        finally
        {
            BoutonFermer.IsEnabled = true;
            ListeNoeuds.IsEnabled = true;
            MettreAJourTotal();
        }
    }

    private void AfficherEtat(string texte, bool erreur)
    {
        TexteEtat.Text = texte;
        TexteEtat.Foreground = erreur
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xE0, 0x45, 0x3A))
            : (System.Windows.Media.Brush)FindResource("TextFillColorSecondaryBrush");
        TexteEtat.Visibility = Visibility.Visible;
    }

    /// <summary>Ouvre l'Explorateur sur le .zip créé (pour l'envoyer, le copier sur une clé…).</summary>
    private void BoutonAfficher_Click(object sender, RoutedEventArgs e)
    {
        if (_dernierZip is not null && File.Exists(_dernierZip))
            Process.Start("explorer.exe", $"/select,\"{_dernierZip}\"");
    }

    private void BoutonFermer_Click(object sender, RoutedEventArgs e) => Close();
}
