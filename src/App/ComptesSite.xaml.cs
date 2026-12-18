using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using ArchiTheque.App.Services;
using ArchiTheque.Core;

namespace ArchiTheque.App;

/// <summary>
/// Liste des comptes d'un site (BiblioCAD, BIMobject…) dans les Paramètres. Chaque compte est enregistré
/// dans le coffre de Windows dès que l'e-mail et le mot de passe sont remplis ; le compte coché est
/// celui utilisé pour se connecter, et ce choix est gardé dans les paramètres.
/// </summary>
public partial class ComptesSite : UserControl
{
    private readonly SiteWeb _site;
    private readonly Parametres _parametres;
    private readonly ObservableCollection<LigneCompte> _comptes = [];

    public ComptesSite(SiteWeb site, Parametres parametres)
    {
        InitializeComponent();
        _site = site;
        _parametres = parametres;
        ListeComptes.ItemsSource = _comptes;
        AfficherComptes();
    }

    /// <summary>Une ligne de la liste des comptes.</summary>
    public sealed class LigneCompte
    {
        public required string Id { get; init; }
        public required string Groupe { get; init; }
        public string Email { get; set; } = "";
        public string MotDePasse { get; set; } = "";
        public bool EstActif { get; init; }
    }

    /// <summary>Compte choisi pour ce site ; à défaut (choix absent ou supprimé), le premier de la liste.</summary>
    public static CompteSite? CompteActif(SiteWeb site, Parametres parametres)
    {
        var comptes = CoffreIdentifiants.Lister(site.CleComptes);
        return comptes.FirstOrDefault(c => c.Id == parametres.CompteActif(site.CleComptes)) ?? comptes.FirstOrDefault();
    }

    private void AfficherComptes()
    {
        var comptes = CoffreIdentifiants.Lister(_site.CleComptes);
        var actif = CompteActif(_site, _parametres)?.Id;
        _comptes.Clear();
        foreach (var compte in comptes)
            _comptes.Add(new LigneCompte
            {
                Id = compte.Id, Groupe = _site.Nom, Email = compte.Email, MotDePasse = compte.MotDePasse,
                EstActif = compte.Id == actif,
            });
        TexteIdentifiants.Text = comptes.Count == 0 ? Textes.T("Param.AucunIdentifiant") : "";
    }

    private void BoutonAjouterCompte_Click(object sender, RoutedEventArgs e)
    {
        _comptes.Add(new LigneCompte { Id = CoffreIdentifiants.NouvelId(), Groupe = _site.Nom, EstActif = _comptes.Count == 0 });
        TexteIdentifiants.Text = Textes.T("Param.IdentifiantsIncomplets");
    }

    /// <summary>Le mot de passe enregistré est rempli dans le champ (caché par des points, l'œil l'affiche).</summary>
    private void ChampMotDePasse_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is Wpf.Ui.Controls.PasswordBox champ && champ.DataContext is LigneCompte ligne)
            champ.Password = ligne.MotDePasse;
    }

    /// <summary>En quittant un champ : le compte est enregistré dans le coffre s'il est complet.</summary>
    private void ChampCompte_LostFocus(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not LigneCompte ligne) return;
        if (sender is Wpf.Ui.Controls.PasswordBox champ)
            ligne.MotDePasse = champ.Password;
        if (ligne.Email.Trim().Length == 0 || ligne.MotDePasse.Length == 0)
        {
            TexteIdentifiants.Text = Textes.T("Param.IdentifiantsIncomplets");
            return;
        }
        try
        {
            CoffreIdentifiants.Enregistrer(_site.CleComptes, new CompteSite(ligne.Id, ligne.Email.Trim(), ligne.MotDePasse));
            if (ligne.EstActif && _parametres.CompteActif(_site.CleComptes) is null)
                ChoisirCompte(ligne.Id);
            TexteIdentifiants.Text = Textes.T("Param.IdentifiantsEnregistres");
        }
        catch (System.ComponentModel.Win32Exception erreur)
        {
            TexteIdentifiants.Text = erreur.Message;
        }
    }

    private void CompteActif_Checked(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is LigneCompte ligne && ligne.Id != _parametres.CompteActif(_site.CleComptes))
            ChoisirCompte(ligne.Id);
    }

    /// <summary>Le choix est enregistré dans les paramètres : il est gardé après la fermeture d'ArchiThèque.</summary>
    private void ChoisirCompte(string? id)
    {
        _parametres.ChoisirCompte(_site.CleComptes, id);
        _parametres.Enregistrer();
    }

    private void BoutonSupprimerCompte_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not LigneCompte ligne) return;
        try
        {
            CoffreIdentifiants.Supprimer(_site.CleComptes, ligne.Id);
            if (_parametres.CompteActif(_site.CleComptes) == ligne.Id)
                ChoisirCompte(null);
            AfficherComptes();
        }
        catch (System.ComponentModel.Win32Exception erreur)
        {
            TexteIdentifiants.Text = erreur.Message;
        }
    }
}
