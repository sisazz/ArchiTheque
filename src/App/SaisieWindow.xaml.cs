using System.Windows;
using System.Windows.Input;
using Wpf.Ui.Controls;

namespace ArchiTheque.App;

/// <summary>
/// Demande un nom à l'utilisateur. La validation est confiée à l'appelant : s'il refuse le nom
/// (nom vide ou déjà pris), son message s'affiche en rouge et la fenêtre reste ouverte.
/// </summary>
public partial class SaisieWindow : FluentWindow
{
    private readonly Func<string, string?> _valider;

    /// <param name="titre">Titre de la fenêtre.</param>
    /// <param name="valeurInitiale">Texte proposé au départ.</param>
    /// <param name="valider">Reçoit le nom saisi ; renvoie <c>null</c> si tout va bien, sinon le message d'erreur.</param>
    /// <param name="etiquette">Texte affiché au-dessus du champ ; par défaut « Nom du dossier ».</param>
    public SaisieWindow(string titre, string valeurInitiale, Func<string, string?> valider, string? etiquette = null)
    {
        InitializeComponent();
        _valider = valider;
        Title = titre;
        BarreTitre.Title = titre;
        ChampNom.Text = valeurInitiale;
        if (etiquette is not null)
            Etiquette.Text = etiquette;
        Loaded += (_, _) =>
        {
            ChampNom.Focus();
            ChampNom.SelectAll();
        };
    }

    private void Valider()
    {
        var erreur = _valider(ChampNom.Text);
        if (erreur is null)
        {
            DialogResult = true;
            return;
        }
        TexteErreur.Text = erreur;
        TexteErreur.Visibility = Visibility.Visible;
    }

    private void BoutonOk_Click(object sender, RoutedEventArgs e) => Valider();

    private void BoutonAnnuler_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void ChampNom_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Valider();
        else if (e.Key == Key.Escape) DialogResult = false;
    }
}
