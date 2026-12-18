namespace ArchiTheque.Core;

/// <summary>
/// Les grandes sections de la bibliothèque : une par logiciel, plus « Logos » (rattachée
/// à aucun logiciel) et « À classer » (fichiers dont le dossier principal n'est pas reconnu).
/// </summary>
public enum Section
{
    Revit,
    AutoCAD,
    Illustrator,
    Logos,
    AClasser,
}

/// <summary>
/// Conversions entre une <see cref="Section"/>, son code stocké en base et son libellé affiché.
/// </summary>
public static class SectionExtensions
{
    /// <summary>Code court et stable, enregistré dans la base de données.</summary>
    public static string Code(this Section section) => section switch
    {
        Section.Revit => "revit",
        Section.AutoCAD => "autocad",
        Section.Illustrator => "illustrator",
        Section.Logos => "logos",
        _ => "a_classer",
    };

    /// <summary>Nom affiché à l'utilisateur, dans la langue choisie.</summary>
    public static string Libelle(this Section section) => Textes.T(section switch
    {
        Section.Revit => "Section.Revit",
        Section.AutoCAD => "Section.AutoCAD",
        Section.Illustrator => "Section.Illustrator",
        Section.Logos => "Section.Logos",
        _ => "Section.AClasser",
    });

    /// <summary>Retrouve une section à partir de son code en base.</summary>
    public static Section DepuisCode(string code) => code switch
    {
        "revit" => Section.Revit,
        "autocad" => Section.AutoCAD,
        "illustrator" => Section.Illustrator,
        "logos" => Section.Logos,
        _ => Section.AClasser,
    };
}
