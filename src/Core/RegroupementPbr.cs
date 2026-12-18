using System.Text.RegularExpressions;

namespace ArchiTheque.Core;

/// <summary>Rôle d'une image dans un matériau PBR.</summary>
public enum RoleMap
{
    Couleur,
    Normal,
    Rugosite,
    Relief,
    Hauteur,
    Occlusion,
    Metal,
    Speculaire,
    Brillance,
    Opacite,
}

/// <summary>
/// Repère les images qui forment un même matériau PBR (décision 12 du cadrage) :
/// « chene_diffuse.jpg », « chene_normal.jpg », « chene_roughness.jpg »… deviennent une seule ressource
/// « chene ». Les images doivent être dans le même dossier et partager le même début de nom.
/// </summary>
public static class RegroupementPbr
{
    /// <summary>Suffixes reconnus pour chaque rôle (sans tenir compte des majuscules).</summary>
    private static readonly Dictionary<string, RoleMap> Suffixes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["diffuse"] = RoleMap.Couleur, ["diff"] = RoleMap.Couleur, ["albedo"] = RoleMap.Couleur,
        ["basecolor"] = RoleMap.Couleur, ["base_color"] = RoleMap.Couleur, ["color"] = RoleMap.Couleur,
        ["colour"] = RoleMap.Couleur, ["col"] = RoleMap.Couleur,
        ["normal"] = RoleMap.Normal, ["nrm"] = RoleMap.Normal, ["nor"] = RoleMap.Normal,
        ["normalgl"] = RoleMap.Normal, ["normaldx"] = RoleMap.Normal, ["nor_gl"] = RoleMap.Normal, ["nor_dx"] = RoleMap.Normal,
        ["roughness"] = RoleMap.Rugosite, ["rough"] = RoleMap.Rugosite, ["rgh"] = RoleMap.Rugosite,
        ["bump"] = RoleMap.Relief,
        ["height"] = RoleMap.Hauteur, ["disp"] = RoleMap.Hauteur, ["displacement"] = RoleMap.Hauteur,
        ["ao"] = RoleMap.Occlusion, ["ambientocclusion"] = RoleMap.Occlusion, ["occlusion"] = RoleMap.Occlusion,
        ["metallic"] = RoleMap.Metal, ["metalness"] = RoleMap.Metal, ["metal"] = RoleMap.Metal,
        ["specular"] = RoleMap.Speculaire, ["spec"] = RoleMap.Speculaire,
        ["gloss"] = RoleMap.Brillance, ["glossiness"] = RoleMap.Brillance,
        ["opacity"] = RoleMap.Opacite, ["alpha"] = RoleMap.Opacite, ["mask"] = RoleMap.Opacite,
    };

    /// <summary>Extensions d'images concernées.</summary>
    public static readonly IReadOnlySet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".tif", ".tiff" };

    // « base » + séparateur + suffixe, éventuellement suivi d'une résolution (« _4k »).
    private static readonly Regex Motif = new(
        @"^(?<base>.+?)[ _\-.](?<suffixe>" + string.Join("|", Suffixes.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape))
        + @")(?:[ _\-.]?\d+k)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Analyse un nom de fichier (sans extension) : renvoie le nom du matériau et le rôle, ou <c>null</c>.</summary>
    public static (string Base, RoleMap Role)? Analyser(string nomSansExtension)
    {
        var resultat = Motif.Match(nomSansExtension);
        return resultat.Success
            ? (resultat.Groups["base"].Value, Suffixes[resultat.Groups["suffixe"].Value])
            : null;
    }

    /// <summary>Un groupe PBR : l'image principale (affichée dans la galerie) et toutes les maps.</summary>
    public sealed record Groupe(string Nom, long PrincipalId, IReadOnlyList<(long Id, RoleMap Role)> Membres);

    /// <summary>
    /// Forme les groupes à partir d'une liste d'images (identifiant + chemin complet). Un groupe n'existe
    /// que s'il réunit au moins deux images. L'image principale est la map « couleur » si elle existe.
    /// </summary>
    public static IReadOnlyList<Groupe> Grouper(IEnumerable<(long Id, string Chemin)> images)
    {
        var candidats = images
            .Where(i => Extensions.Contains(Path.GetExtension(i.Chemin)))
            .Select(i => (i.Id, Dossier: Path.GetDirectoryName(i.Chemin) ?? "", Analyse: Analyser(Path.GetFileNameWithoutExtension(i.Chemin))))
            .Where(i => i.Analyse is not null)
            .Select(i => (i.Id, i.Dossier, Base: i.Analyse!.Value.Base, Role: i.Analyse.Value.Role));

        var groupes = new List<Groupe>();
        foreach (var lot in candidats.GroupBy(c => (Dossier: c.Dossier.ToLowerInvariant(), Base: c.Base.ToLowerInvariant())))
        {
            var membres = lot.OrderBy(m => m.Role).ThenBy(m => m.Id).ToList();
            if (membres.Count < 2) continue;
            groupes.Add(new Groupe(membres[0].Base, membres[0].Id, membres.Select(m => (m.Id, m.Role)).ToList()));
        }
        return groupes;
    }
}
