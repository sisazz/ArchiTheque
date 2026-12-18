using ArchiTheque.Core;

namespace ArchiTheque.App;

/// <summary>
/// Site de ressources accessible depuis le bouton globe de la fenêtre principale.
/// Ses téléchargements sont proposés au rangement dans la bibliothèque.
/// </summary>
/// <param name="Nom">Nom affiché dans le menu, dans le titre de la fenêtre et dans les Paramètres
/// (sert aussi à ranger ses comptes dans le coffre de Windows : « ArchiThèque:Nom:… »).</param>
/// <param name="Accueil">Page ouverte au départ (et par le bouton « Accueil »).</param>
/// <param name="ConnexionAutomatique">Vrai si ArchiThèque connecte ce site tout seul, jusqu'au bout ;
/// pour les autres, il remplit les champs de la page de connexion et l'utilisateur valide.</param>
/// <param name="PageConnexion">Adresse (hôte) de la page de connexion quand elle est sur un autre domaine
/// que le site (ex. BIMobject se connecte sur accounts.bim.com) ; null si elle est sur le site.</param>
public sealed record SiteWeb(string Nom, string Accueil, bool ConnexionAutomatique = false, string? PageConnexion = null)
{
    public static readonly SiteWeb BiblioCAD = new("BiblioCAD", "https://www.bibliocad.com/fr/", ConnexionAutomatique: true)
        { LogicielsParDefaut = [Section.Revit, Section.AutoCAD] };
    public static readonly SiteWeb BIMobject = new("BIMobject", "https://www.bimobject.com/fr",
        ConnexionAutomatique: true, PageConnexion: "accounts.bim.com") { LogicielsParDefaut = [Section.Revit] };
    public static readonly SiteWeb DwgFree = new("dwgfree", "https://dwgfree.com/") { LogicielsParDefaut = [Section.AutoCAD] };
    public static readonly SiteWeb Skalgubbar = new("Skalgubbar", "https://skalgubbar.se/") { LogicielsParDefaut = [Section.Illustrator] };

    /// <summary>Logiciels proposés tant que l'utilisateur n'a rien réglé dans les Paramètres.</summary>
    public IReadOnlyList<Section> LogicielsParDefaut { get; init; } = Array.Empty<Section>();

    /// <summary>Vrai pour un site ajouté par l'utilisateur (il peut le supprimer).</summary>
    public bool EstPersonnel { get; init; }

    /// <summary>Logiciels pour lesquels ce site est utile (réglés dans les Paramètres, sinon ceux par défaut).</summary>
    public IReadOnlyList<Section> Logiciels(Parametres parametres) =>
        parametres.LogicielsSites.TryGetValue(Nom, out var codes)
            ? codes.Select(SectionExtensions.DepuisCode).Order().Distinct().ToList()
            : LogicielsParDefaut;

    /// <summary>Enregistre les logiciels choisis pour ce site.</summary>
    public void ChoisirLogiciels(Parametres parametres, IEnumerable<Section> logiciels)
    {
        parametres.LogicielsSites[Nom] = logiciels.Order().Select(s => s.Code()).ToList();
        parametres.Enregistrer();
    }

    /// <summary>Sites fournis avec ArchiThèque, dans l'ordre d'affichage.</summary>
    public static IReadOnlyList<SiteWeb> Fournis { get; } = [BiblioCAD, BIMobject, DwgFree, Skalgubbar];

    /// <summary>Tous les sites : ceux fournis, puis ceux ajoutés par l'utilisateur (masqués compris).</summary>
    public static IReadOnlyList<SiteWeb> Tous(Parametres parametres) =>
        // Adresses revérifiées à chaque lecture : le fichier des réglages a pu être modifié ou restauré.
        Fournis.Concat(parametres.SitesPersonnels.Where(p => p.Nom is not null && AdresseWeb(p.Adresse) is not null).Select(p => new SiteWeb(p.Nom, p.Adresse) { EstPersonnel = true })).ToList();

    /// <summary>Sites affichés dans le menu du bouton globe (sans ceux masqués dans les Paramètres).</summary>
    public static IReadOnlyList<SiteWeb> Visibles(Parametres parametres) =>
        Tous(parametres).Where(s => !s.EstMasque(parametres)).ToList();

    /// <summary>Vrai si l'utilisateur a masqué ce site du menu.</summary>
    public bool EstMasque(Parametres parametres) =>
        parametres.SitesMasques.Contains(Nom, StringComparer.OrdinalIgnoreCase);

    /// <summary>Affiche ou masque ce site dans le menu du bouton globe.</summary>
    public void Masquer(Parametres parametres, bool masque)
    {
        parametres.SitesMasques.RemoveAll(n => n.Equals(Nom, StringComparison.OrdinalIgnoreCase));
        if (masque) parametres.SitesMasques.Add(Nom);
        parametres.Enregistrer();
    }

    /// <summary>L'adresse si c'est bien celle d'un site (http ou https, avec un nom de domaine), sinon null.</summary>
    public static Uri? AdresseWeb(string? adresse) =>
        Uri.TryCreate(adresse, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && uri.Host.Contains('.') ? uri : null;

    /// <summary>
    /// Vérifie et ajoute un site personnel. Renvoie un message d'erreur, ou null si tout va bien.
    /// L'adresse peut être tapée sans « https:// » (il est ajouté).
    /// </summary>
    public static string? AjouterPersonnel(Parametres parametres, string nom, string adresse)
    {
        nom = nom.Trim();
        adresse = adresse.Trim();
        if (nom.Length == 0) return Textes.T("Site.NomVide");
        if (Tous(parametres).Any(s => s.Nom.Equals(nom, StringComparison.OrdinalIgnoreCase)))
            return Textes.T("Site.NomPris", nom);
        if (!adresse.Contains("://")) adresse = "https://" + adresse;
        if (AdresseWeb(adresse) is not { } uri)
            return Textes.T("Site.AdresseInvalide");
        parametres.SitesPersonnels.Add(new SitePersonnel(nom, uri.AbsoluteUri));
        parametres.Enregistrer();
        return null;
    }

    /// <summary>
    /// Nom sous lequel les comptes de ce site sont rangés dans le coffre de Windows. Pour un site ajouté, c'est son
    /// domaine : si un autre site reprend un jour le même nom, il ne reçoit pas les identifiants de l'ancien.
    /// </summary>
    public string CleComptes => EstPersonnel ? Domaine : Nom;

    /// <summary>Supprime un site personnel, ses réglages et ses comptes enregistrés. Rien n'est touché dans la bibliothèque.</summary>
    public void SupprimerPersonnel(Parametres parametres)
    {
        if (!EstPersonnel) return;
        parametres.SitesPersonnels.RemoveAll(p => p.Nom.Equals(Nom, StringComparison.OrdinalIgnoreCase));
        parametres.LogicielsSites.Remove(Nom);
        parametres.SitesMasques.RemoveAll(n => n.Equals(Nom, StringComparison.OrdinalIgnoreCase));
        // Les comptes ne restent pas dans le coffre, sauf si un autre site ajouté est sur le même domaine.
        if (!Tous(parametres).Any(s => s.EstPersonnel && s.CleComptes.Equals(CleComptes, StringComparison.OrdinalIgnoreCase)))
        {
            foreach (var compte in Services.CoffreIdentifiants.Lister(CleComptes))
                Services.CoffreIdentifiants.Supprimer(CleComptes, compte.Id);
            parametres.ChoisirCompte(CleComptes, null);
        }
        parametres.Enregistrer();
    }

    /// <summary>Domaine du site (ex. « bibliocad.com »), sans le « www. ».</summary>
    public string Domaine
    {
        get
        {
            var hote = new Uri(Accueil).Host;
            return hote.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? hote[4..] : hote;
        }
    }

    /// <summary>Vrai si l'adresse est une page de ce site, en https.</summary>
    public bool Contient(string? adresse) =>
        Uri.TryCreate(adresse, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && (uri.Host.Equals(Domaine, StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith("." + Domaine, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Vrai si l'adresse est la page de connexion propre au site (sur un autre domaine), en https.
    /// Avec <see cref="Contient"/>, ce sont les seules pages où un identifiant peut être envoyé.
    /// </summary>
    public bool EstPageConnexion(string? adresse) =>
        PageConnexion is not null
        && Uri.TryCreate(adresse, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.Equals(PageConnexion, StringComparison.OrdinalIgnoreCase);
}
