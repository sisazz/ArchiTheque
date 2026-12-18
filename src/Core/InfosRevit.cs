using System.Text;
using System.Text.RegularExpressions;

namespace ArchiTheque.Core;

/// <summary>Version de Revit dans laquelle un fichier a été enregistré.</summary>
/// <param name="Annee">Année de la version (ex. 2024).</param>
/// <param name="Approximative">Vrai si la version est déduite d'une date de compilation (très anciens fichiers).</param>
public sealed record VersionRevit(int Annee, bool Approximative)
{
    public override string ToString() => Approximative ? $"≈ {Annee}" : Annee.ToString();
}

/// <summary>
/// Lit la version de Revit d'origine dans le flux « BasicFileInfo » d'un .rfa / .rvt, sans ouvrir Revit.
/// Trois formes existent selon l'âge du fichier :
///   • Revit 2019 et + : « Format: 2024 » ;
///   • Revit 2010 à 2018 : « Autodesk Revit Architecture 2012 (Build: …) » ;
///   • plus ancien : seulement « Revit Build: 20070403_1700 » (date de compilation → version approximative).
/// </summary>
public static class InfosRevit
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase) { ".rfa", ".rvt", ".rte", ".rft" };

    private static readonly Regex MotifFormat = new(@"Format:\s*(20\d\d)", RegexOptions.CultureInvariant);
    private static readonly Regex MotifNom = new(@"Revit[^0-9\r\n]{0,40}?(20\d\d)(?!\d)", RegexOptions.CultureInvariant);
    private static readonly Regex MotifBuild = new(@"Revit Build:\s*(20\d\d)\d{4}", RegexOptions.CultureInvariant);

    public static bool EstPrisEnCharge(string chemin) => Extensions.Contains(Path.GetExtension(chemin));

    /// <summary>Renvoie la version d'origine, ou <c>null</c> si le fichier ne l'indique pas.</summary>
    public static VersionRevit? LireVersion(string chemin)
    {
        if (!EstPrisEnCharge(chemin)) return null;
        var flux = FichierCompose.LireFlux(chemin, "BasicFileInfo");
        return flux is null ? null : Analyser(flux);
    }

    /// <summary>Analyse le contenu du flux (public pour les tests).</summary>
    public static VersionRevit? Analyser(byte[] flux)
    {
        // Le texte est en UTF-16, mais pas toujours aligné : on le décode aux deux décalages possibles.
        var textes = new[]
        {
            Encoding.Unicode.GetString(flux),
            flux.Length > 1 ? Encoding.Unicode.GetString(flux, 1, flux.Length - 1) : "",
        };

        foreach (var texte in textes)
            if (MotifFormat.Match(texte) is { Success: true } format)
                return new VersionRevit(int.Parse(format.Groups[1].Value), false);
        foreach (var texte in textes)
            if (MotifNom.Match(texte) is { Success: true } nom)
                return new VersionRevit(int.Parse(nom.Groups[1].Value), false);
        foreach (var texte in textes)
            if (MotifBuild.Match(texte) is { Success: true } build)
                return new VersionRevit(int.Parse(build.Groups[1].Value) + 1, true); // compilée l'année précédant sa sortie
        return null;
    }
}
