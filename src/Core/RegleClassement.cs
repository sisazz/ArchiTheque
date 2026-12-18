using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ArchiTheque.Core;

/// <summary>Raison pour laquelle un fichier n'est pas indexé.</summary>
public enum MotifExclusion
{
    /// <summary>Type volontairement ignoré (.bak, .txt).</summary>
    TypeIgnore,

    /// <summary>Copie de sauvegarde Revit (ex. « famille.0001.rfa ») dont le fichier principal existe.</summary>
    CopieSauvegardeRevit,

    /// <summary>Extension absente de la liste des types gérés.</summary>
    TypeNonPrisEnCharge,
}

/// <summary>
/// Règles validées avec l'utilisateur : quels fichiers indexer, et dans quelle(s) section(s) les ranger.
/// Ces règles ne font que LIRE les noms de fichiers : elles ne modifient jamais rien sur le disque.
/// </summary>
public sealed class RegleClassement
{
    /// <summary>Types de fichiers indexés (décision 2b du cadrage).</summary>
    public static readonly IReadOnlySet<string> ExtensionsIndexees = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".rfa", ".rvt", ".adsklib",          // Revit
        ".dwg",                              // AutoCAD
        ".ifc", ".skp",                      // maquettes
        ".jpg", ".jpeg", ".png", ".tif", ".tiff", ".psd", ".ai", ".svg", // images
    };

    /// <summary>Types volontairement ignorés (sauvegardes AutoCAD, notices texte).</summary>
    public static readonly IReadOnlySet<string> ExtensionsIgnorees = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".bak", ".txt",
    };

    /// <summary>
    /// Correspondance par défaut entre le nom du dossier principal et la section (décisions P1 et P5).
    /// La comparaison ignore les majuscules et les accents.
    /// </summary>
    public static IReadOnlyDictionary<string, Section> CorrespondanceParDefaut { get; } = new Dictionary<string, Section>
    {
        ["revit"] = Section.Revit,
        ["autocad"] = Section.AutoCAD,
        ["bibliothèques autocad"] = Section.AutoCAD,
        ["illustrator"] = Section.Illustrator,
        ["logo"] = Section.Logos,
    };

    // Copies de sauvegarde créées automatiquement par Revit : « nom.0001.rfa », « nom.0002.rvt »…
    private static readonly Regex MotifSauvegardeRevit = new(
        @"^(?<base>.+)\.\d{4}(?<ext>\.(rfa|rvt))$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly Dictionary<string, Section> _dossiers = new(StringComparer.Ordinal);

    /// <param name="correspondance">Correspondance dossier → section ; celle par défaut si absente.</param>
    public RegleClassement(IReadOnlyDictionary<string, Section>? correspondance = null)
    {
        foreach (var (dossier, section) in correspondance ?? CorrespondanceParDefaut)
            _dossiers[Normaliser(dossier)] = section;
    }

    /// <summary>
    /// Indique si un fichier doit être écarté de l'indexation, et pourquoi.
    /// Renvoie <c>null</c> si le fichier doit être indexé.
    /// </summary>
    public MotifExclusion? Exclusion(string cheminComplet)
    {
        var nom = Path.GetFileName(cheminComplet);
        var extension = Path.GetExtension(nom);

        if (ExtensionsIgnorees.Contains(extension))
            return MotifExclusion.TypeIgnore;
        if (!ExtensionsIndexees.Contains(extension))
            return MotifExclusion.TypeNonPrisEnCharge;

        // Décision P2 : une copie de sauvegarde Revit est ignorée SEULEMENT si son fichier
        // principal existe à côté. Une copie « orpheline » est indexée pour ne rien perdre.
        var correspondance = MotifSauvegardeRevit.Match(nom);
        if (correspondance.Success)
        {
            var dossier = Path.GetDirectoryName(cheminComplet) ?? "";
            var principal = Path.Combine(dossier, correspondance.Groups["base"].Value + correspondance.Groups["ext"].Value);
            if (File.Exists(principal))
                return MotifExclusion.CopieSauvegardeRevit;
        }

        return null;
    }

    /// <summary>
    /// Section(s) d'un fichier, d'après son chemin relatif à la racine de la bibliothèque.
    /// Le dossier principal (premier niveau) décide ; seule exception : un .dwg rangé
    /// dans le dossier Revit apparaît aussi dans AutoCAD (décision P6).
    /// </summary>
    public IReadOnlyList<Section> Sections(string cheminRelatif)
    {
        var morceaux = cheminRelatif.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);

        // Fichier posé directement à la racine, ou dossier principal inconnu : « À classer ».
        if (morceaux.Length < 2 || !_dossiers.TryGetValue(Normaliser(morceaux[0]), out var section))
            return [Section.AClasser];

        var estDwg = string.Equals(Path.GetExtension(cheminRelatif), ".dwg", StringComparison.OrdinalIgnoreCase);
        if (section == Section.Revit && estDwg)
            return [Section.Revit, Section.AutoCAD];

        return [section];
    }

    /// <summary>Met en minuscules et retire les accents, pour que « Bibliotheques AutoCAD » soit reconnu.</summary>
    private static string Normaliser(string texte)
    {
        var decompose = texte.Trim().Normalize(NormalizationForm.FormD);
        var resultat = new StringBuilder(decompose.Length);
        foreach (var caractere in decompose)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caractere) != UnicodeCategory.NonSpacingMark)
                resultat.Append(char.ToLowerInvariant(caractere));
        }
        return resultat.ToString();
    }
}
