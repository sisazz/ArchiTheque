using ArchiTheque.Core;

namespace ArchiTheque.Tests;

/// <summary>Vérifie les règles de classement validées avec l'utilisateur.</summary>
public class RegleClassementTests
{
    private readonly RegleClassement _regles = new();

    [Theory]
    [InlineData(@"revit\A) SOFAS\Canape.rfa", Section.Revit)]
    [InlineData(@"revit\S9000\textures\RAL7016.jpg", Section.Revit)]          // image dans Revit → Revit
    [InlineData(@"revit\Loj Sun chair\chair.ifc", Section.Revit)]
    [InlineData(@"bibliothèques autocad\table.dwg", Section.AutoCAD)]         // P5 : nom actuel
    [InlineData(@"Bibliotheques AutoCAD\table.dwg", Section.AutoCAD)]         // sans accent, majuscules
    [InlineData(@"autocad\table.dwg", Section.AutoCAD)]                       // P5 : nom court
    [InlineData(@"illustrator\textures\herbe.jpg", Section.Illustrator)]      // textures → Illustrator seul
    [InlineData(@"illustrator\entitées détourées\personnages\homme.png", Section.Illustrator)]
    [InlineData(@"logo\HAU.png", Section.Logos)]                              // section à part
    [InlineData(@"divers\photo.jpg", Section.AClasser)]                       // dossier inconnu
    [InlineData(@"photo.jpg", Section.AClasser)]                              // fichier à la racine
    public void Le_dossier_principal_decide_de_la_section(string chemin, Section attendue)
    {
        Assert.Equal([attendue], _regles.Sections(chemin));
    }

    [Fact]
    public void Un_dwg_du_dossier_revit_apparait_aussi_dans_autocad()
    {
        Assert.Equal([Section.Revit, Section.AutoCAD], _regles.Sections(@"revit\Loj Sun chair\chair.DWG"));
    }

    [Theory]
    [InlineData(@"C:\biblio\autocad\Hammock.bak", MotifExclusion.TypeIgnore)]
    [InlineData(@"C:\biblio\revit\notice.TXT", MotifExclusion.TypeIgnore)]
    [InlineData(@"C:\biblio\revit\archive.zip", MotifExclusion.TypeNonPrisEnCharge)]
    public void Les_types_ignores_sont_exclus(string chemin, MotifExclusion attendu)
    {
        Assert.Equal(attendu, _regles.Exclusion(chemin));
    }

    [Theory]
    [InlineData(@"C:\biblio\revit\Canape.rfa")]
    [InlineData(@"C:\biblio\illustrator\arbre.PNG")]
    [InlineData(@"C:\biblio\revit\modele.skp")]
    public void Les_types_geres_sont_indexes(string chemin)
    {
        Assert.Null(_regles.Exclusion(chemin));
    }
}
