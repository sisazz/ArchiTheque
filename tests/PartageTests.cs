using System.IO.Compression;
using ArchiTheque.Core;

namespace ArchiTheque.Tests;

/// <summary>Tests du partage d'éléments (.zip rangé comme l'arbre, avec une fiche d'infos).</summary>
public sealed class PartageTests : IDisposable
{
    private readonly string _racine = Path.Combine(Path.GetTempPath(), "ArchiThequeTests", Guid.NewGuid().ToString("N"));

    public PartageTests() => Directory.CreateDirectory(_racine);

    private RessourceResume Fichier(long id, string sousDossier, string nom)
    {
        var dossier = Path.Combine(_racine, sousDossier);
        Directory.CreateDirectory(dossier);
        var chemin = Path.Combine(dossier, nom);
        File.WriteAllText(chemin, "contenu " + id);
        return new RessourceResume(id, chemin, nom, Path.GetFileNameWithoutExtension(nom), Path.GetExtension(nom),
            new FileInfo(chemin).Length, "e" + id, false, new Dictionary<Section, long?>());
    }

    [Fact]
    public void Le_zip_reprend_l_arbre_evite_les_noms_en_double_et_contient_la_fiche()
    {
        var dossiers = new Dictionary<long, Dossier>
        {
            [1] = new(1, Section.Revit, null, "Portes"),
            [2] = new(2, Section.Revit, 1, "Intérieures"),
        };
        var porteA = Fichier(10, "a", "porte.rfa") with { Tags = ["bois"], Description = "battante" };
        var porteB = Fichier(11, "b", "porte.rfa");
        var table = Fichier(12, "c", "table.dwg") with { NomPersonnalise = "Grande table" };
        var disparu = Fichier(13, "d", "vieux.dwg");
        File.Delete(disparu.Chemin);

        var zip = Path.Combine(_racine, "partage.zip");
        var resultat = Partage.Creer(zip,
        [
            new(porteA, Section.Revit, 2),
            new(porteB, Section.Revit, 2),
            new(table, Section.AutoCAD, null),
            new(disparu, Section.AutoCAD, null),
        ], dossiers);

        Assert.Equal(new ResultatPartage(3, 3, porteA.Taille + porteB.Taille + table.Taille, 1), resultat);
        using var archive = ZipFile.OpenRead(zip);
        var noms = archive.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["AutoCAD/table.dwg", "Revit/Portes/Intérieures/porte (2).rfa", "Revit/Portes/Intérieures/porte.rfa", Partage.NomFiche], noms);

        using var lecteur = new StreamReader(archive.GetEntry(Partage.NomFiche)!.Open());
        var fiche = lecteur.ReadToEnd();
        Assert.Contains("\"nom\": \"Grande table\"", fiche);
        Assert.Contains("\"bois\"", fiche);
        Assert.Contains("battante", fiche);
        Assert.True(File.Exists(porteA.Chemin)); // les originaux ne sont pas touchés
    }

    public void Dispose()
    {
        try { Directory.Delete(_racine, recursive: true); }
        catch (IOException) { /* sans gravité */ }
    }
}
