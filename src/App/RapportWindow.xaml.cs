using System.Windows;
using Wpf.Ui.Controls;

namespace ArchiTheque.App;

/// <summary>Fenêtre qui affiche le rapport d'indexation.</summary>
public partial class RapportWindow : FluentWindow
{
    public RapportWindow(string texte)
    {
        InitializeComponent();
        TexteRapport.Text = texte;
    }

    private void BoutonFermer_Click(object sender, RoutedEventArgs e) => Close();
}
