using System.Text.Json;
using System.Text.Json.Serialization;

namespace ArchiTheque.Core;

/// <summary>Thème de l'interface.</summary>
public enum ThemeChoisi
{
    /// <summary>Suit automatiquement le réglage clair / sombre de Windows.</summary>
    CommeWindows,
    Clair,
    Sombre,
}

/// <summary>
/// Réglages de l'utilisateur, conservés d'une ouverture à l'autre dans un petit fichier
/// « parametres.json » placé à côté de la base de données.
/// </summary>
public sealed class Parametres
{
    /// <summary>Taille des vignettes dans la galerie, en pixels.</summary>
    public double TailleVignettes { get; set; } = 128;

    public const double TailleMin = 64;
    public const double TailleMax = 256;

    /// <summary>Thème de l'interface.</summary>
    public ThemeChoisi Theme { get; set; } = ThemeChoisi.CommeWindows;

    /// <summary>Langue de l'interface (appliquée au démarrage).</summary>
    public LangueChoisie Langue { get; set; } = LangueChoisie.Francais;

    /// <summary>
    /// Version de Revit utilisée : une famille enregistrée dans une version plus récente est signalée,
    /// car elle ne pourra pas être ouverte.
    /// </summary>
    public int VersionRevitInstallee { get; set; } = 2026;

    /// <summary>
    /// Illustrator : vrai pour incorporer les images dans le document, faux pour les placer en lien
    /// (réglage par défaut : document plus léger, image mise à jour si le fichier change).
    /// </summary>
    public bool IllustratorIncorporer { get; set; }

    /// <summary>
    /// Compte utilisé pour la connexion automatique, pour chaque site (« BiblioCAD », « BIMobject »…) :
    /// seulement son identifiant interne. Les comptes eux-mêmes sont dans le coffre de Windows, jamais
    /// dans ce fichier.
    /// </summary>
    public Dictionary<string, string> ComptesActifs { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Logiciels choisis pour chaque site (codes « revit », « autocad », « illustrator ») : leurs logos
    /// s'affichent à côté du nom du site. Un site absent garde ses logiciels par défaut.
    /// </summary>
    public Dictionary<string, List<string>> LogicielsSites { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Ancien réglage (BiblioCAD seul) : repris dans <see cref="ComptesActifs"/> au chargement.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CompteBiblioCAD { get; set; }

    /// <summary>Identifiant du compte choisi pour ce site, ou null.</summary>
    public string? CompteActif(string site) => ComptesActifs.GetValueOrDefault(site);

    /// <summary>Choisit (ou oublie, avec null) le compte utilisé pour ce site.</summary>
    public void ChoisirCompte(string site, string? id)
    {
        if (id is null) ComptesActifs.Remove(site);
        else ComptesActifs[site] = id;
    }

    /// <summary>Date de la précédente ouverture d'ArchiThèque (pour la liste « Nouveautés »).</summary>
    public DateTime? DerniereOuverture { get; set; }

    /// <summary>« Récemment utilisés » : identifiants des derniers éléments insérés ou ouverts, du plus récent au plus ancien.</summary>
    public List<long> RecemmentUtilises { get; set; } = [];

    /// <summary>Sites de ressources ajoutés par l'utilisateur dans les Paramètres (en plus de ceux fournis).</summary>
    public List<SitePersonnel> SitesPersonnels { get; set; } = [];

    /// <summary>Noms des sites fournis que l'utilisateur a masqués du menu du bouton globe.</summary>
    public List<string> SitesMasques { get; set; } = [];

    /// <summary>Emplacement par défaut du fichier de paramètres.</summary>
    public static string CheminParDefaut => Path.Combine(InfosApplication.DossierDonnees, "parametres.json");

    private static readonly JsonSerializerOptions OptionsJson = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Lit les paramètres ; en cas d'absence ou d'erreur, renvoie les valeurs par défaut.</summary>
    public static Parametres Charger(string? chemin = null)
    {
        try
        {
            var json = File.ReadAllText(chemin ?? CheminParDefaut);
            var parametres = JsonSerializer.Deserialize<Parametres>(json, OptionsJson) ?? new Parametres();
            parametres.TailleVignettes = Math.Clamp(parametres.TailleVignettes, TailleMin, TailleMax);
            // Le dictionnaire relu ne garde pas la comparaison sans majuscules : on le recrée.
            parametres.ComptesActifs = new Dictionary<string, string>(
                parametres.ComptesActifs ?? [], StringComparer.OrdinalIgnoreCase);
            parametres.LogicielsSites = new Dictionary<string, List<string>>(
                parametres.LogicielsSites ?? [], StringComparer.OrdinalIgnoreCase);
            parametres.RecemmentUtilises ??= [];
            parametres.SitesPersonnels ??= [];
            parametres.SitesMasques ??= [];
            if (parametres.CompteBiblioCAD is { } ancien)
            {
                parametres.ComptesActifs.TryAdd("BiblioCAD", ancien);
                parametres.CompteBiblioCAD = null;
            }
            return parametres;
        }
        catch (Exception erreur) when (erreur is IOException or JsonException or UnauthorizedAccessException)
        {
            return new Parametres();
        }
    }

    /// <summary>Enregistre les paramètres (les erreurs d'écriture sont sans conséquence).</summary>
    public void Enregistrer(string? chemin = null)
    {
        try
        {
            var cible = chemin ?? CheminParDefaut;
            Directory.CreateDirectory(Path.GetDirectoryName(cible)!);
            File.WriteAllText(cible, JsonSerializer.Serialize(this, OptionsJson));
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
        {
            // Un réglage non enregistré n'est pas grave : il reprendra sa valeur par défaut.
        }
    }
}

/// <summary>Site de ressources ajouté par l'utilisateur : un nom (affiché dans le menu) et une adresse.</summary>
public sealed record SitePersonnel(string Nom, string Adresse);
