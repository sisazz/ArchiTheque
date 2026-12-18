using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using ArchiTheque.App.ViewModels;
using ArchiTheque.Core;
using Wpf.Ui.Controls;
using Image = System.Windows.Controls.Image;

namespace ArchiTheque.App;

/// <summary>
/// Fenêtre « Doublons » (ouverte depuis les Paramètres) : un cadre par groupe de fichiers identiques.
/// L'utilisateur coche celui à garder ; « Garder celui-ci » envoie les autres à la Corbeille après confirmation,
/// et reporte leurs sections, favori et tags sur celui gardé. Rien n'est supprimé sans son clic.
/// </summary>
public partial class DoublonsWindow : FluentWindow
{
    private readonly MainViewModel _vm;

    public DoublonsWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        Afficher();
    }

    /// <summary>(Re)construit la liste : appelé à l'ouverture et après chaque groupe traité.</summary>
    private void Afficher()
    {
        ListeGroupes.Children.Clear();
        var groupes = _vm.GroupesDoublons();
        TexteResume.Text = groupes.Count == 0 ? Textes.T("Doublons.Aucun") : Textes.T("Doublons.Resume", groupes.Count);

        var numero = 0;
        foreach (var groupe in groupes)
        {
            numero++;
            var contenu = new StackPanel();
            contenu.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = Textes.T("Doublons.Groupe", groupe.Count, Textes.Taille(groupe[0].Donnees.Taille)),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8),
            });

            // Une ligne par fichier : bouton rond (celui à garder), vignette, nom, emplacement complet.
            var choix = new List<(RadioButton Bouton, ElementViewModel Element)>();
            foreach (var element in groupe)
            {
                var ligne = new DockPanel();
                var vignette = new Border
                {
                    Width = 48, Height = 48, CornerRadius = new CornerRadius(4), Background = Brushes.White,
                    Margin = new Thickness(0, 0, 10, 0),
                    Child = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(2) },
                };
                // La vignette arrive en arrière-plan : liaison pour qu'elle s'affiche dès qu'elle est prête.
                ((Image)vignette.Child).SetBinding(Image.SourceProperty, new Binding(nameof(ElementViewModel.Vignette)) { Source = element });
                ligne.Children.Add(vignette);

                var textes = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                textes.Children.Add(new System.Windows.Controls.TextBlock { Text = element.Nom, TextTrimming = TextTrimming.CharacterEllipsis });
                textes.Children.Add(new System.Windows.Controls.TextBlock
                {
                    Text = element.Chemin, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = element.Chemin,
                    Foreground = (Brush)FindResource("TextFillColorSecondaryBrush"),
                });
                ligne.Children.Add(textes);

                var bouton = new RadioButton
                {
                    GroupName = "groupe" + numero,
                    Content = ligne,
                    IsChecked = choix.Count == 0, // le premier est celui proposé
                    Margin = new Thickness(0, 0, 0, 6),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                };
                choix.Add((bouton, element));
                contenu.Children.Add(bouton);
            }

            var garder = new Wpf.Ui.Controls.Button
            {
                Content = Textes.T("Doublons.Garder"),
                Icon = new SymbolIcon(SymbolRegular.Checkmark24),
                Appearance = ControlAppearance.Primary,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 6, 0, 0),
            };
            garder.Click += async (_, _) =>
            {
                var garde = choix.First(c => c.Bouton.IsChecked == true).Element;
                await GarderAsync(garde, choix.Select(c => c.Element).Where(e => e != garde).ToList());
            };
            contenu.Children.Add(garder);

            // Cadre du groupe : même apparence que les cadres des Paramètres.
            ListeGroupes.Children.Add(new Card { Padding = new Thickness(16), Margin = new Thickness(0, 0, 0, 12), Content = contenu });
        }
    }

    /// <summary>Confirmation (liste des fichiers envoyés à la Corbeille), puis traitement du groupe.</summary>
    private async Task GarderAsync(ElementViewModel garde, IReadOnlyList<ElementViewModel> autres)
    {
        var confirmation = new Wpf.Ui.Controls.MessageBox
        {
            Owner = this,
            Title = Textes.T("Doublons.Titre"),
            Content = Textes.T("Doublons.Confirm", garde.Nom, string.Join("\n", autres.Select(a => "• " + a.Chemin))),
            PrimaryButtonText = Textes.T("Doublons.Garder"),
            CloseButtonText = Textes.T("Bouton.Annuler"),
            IsSecondaryButtonEnabled = false,
        };
        if (await confirmation.ShowDialogAsync() != Wpf.Ui.Controls.MessageBoxResult.Primary)
            return;

        var erreur = _vm.GarderDoublon(garde, autres);
        TexteErreur.Text = erreur ?? "";
        TexteErreur.Visibility = erreur is null ? Visibility.Collapsed : Visibility.Visible;
        Afficher();
    }

    private void BoutonFermer_Click(object sender, RoutedEventArgs e) => Close();
}
