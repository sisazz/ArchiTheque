using System.IO.Compression;
using ArchiTheque.Core;

namespace ArchiTheque.Tests;

/// <summary>
/// Tests du rangement des fichiers téléchargés (BiblioCAD), dans un dossier temporaire :
/// la vraie bibliothèque n'est jamais touchée.
/// </summary>
public sealed class RangementTelechargementTests : IDisposable
{
    private readonly string _dossierTemp = Path.Combine(Path.GetTempPath(), "ArchiThequeTests", Guid.NewGuid().ToString("N"));
    private readonly string _biblio;

    public RangementTelechargementTests()
    {
        _biblio = Path.Combine(_dossierTemp, "ressources");
        foreach (var dossier in new[] { "revit", "bibliothèques autocad", "illustrator", "logo" })
            Directory.CreateDirectory(Path.Combine(_biblio, dossier));
    }

    public void Dispose()
    {
        try { Directory.Delete(_dossierTemp, recursive: true); } catch (IOException) { }
    }

    [Theory]
    [InlineData("chaise.rfa", "revit")]
    [InlineData("table.dwg", "bibliothèques autocad")]
    [InlineData("arbre.png", "illustrator")]
    public void Le_dossier_est_suggere_selon_l_extension(string fichier, string attendu)
    {
        var suggestion = RangementTelechargement.SuggererDossier(fichier, [_biblio]);
        Assert.Equal(Path.Combine(_biblio, attendu), suggestion);
    }

    [Fact]
    public void Sans_dossier_correspondant_la_racine_est_suggeree()
    {
        Assert.Equal(_biblio, RangementTelechargement.SuggererDossier("maquette.skp", [_biblio]));
    }

    [Fact]
    public void Un_zip_est_extrait_et_seuls_les_fichiers_utiles_sont_gardes()
    {
        var zip = Path.Combine(_dossierTemp, "bloc.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            Ecrire(archive, "plan/bloc.dwg");
            Ecrire(archive, "lisez-moi.txt");
            Ecrire(archive, "apercu.jpg");
        }

        var fichiers = RangementTelechargement.FichiersUtiles(zip, Path.Combine(_dossierTemp, "extrait"));

        Assert.Equal(["apercu.jpg", "bloc.dwg"], fichiers.Select(Path.GetFileName));
    }

    [Fact]
    public void La_copie_n_ecrase_jamais_un_fichier_existant()
    {
        var source = Path.Combine(_dossierTemp, "chaise.rfa");
        File.WriteAllText(source, "nouvelle");
        var existant = Path.Combine(_biblio, "revit", "chaise.rfa");
        File.WriteAllText(existant, "ancienne");

        var copie = RangementTelechargement.CopierSansEcraser(source, Path.Combine(_biblio, "revit"));

        Assert.Equal(Path.Combine(_biblio, "revit", "chaise (2).rfa"), copie);
        Assert.Equal("ancienne", File.ReadAllText(existant));
    }

    [Fact]
    public void Un_dossier_hors_des_bibliotheques_est_reconnu()
    {
        Assert.Equal(_biblio, RangementTelechargement.BibliothequeContenant(Path.Combine(_biblio, "revit"), [_biblio]));
        Assert.Null(RangementTelechargement.BibliothequeContenant(_dossierTemp, [_biblio]));
        Assert.Null(RangementTelechargement.BibliothequeContenant(_biblio + "2", [_biblio]));
    }

    [Fact]
    public void Fichiers_deposes_zip_dossier_et_fichier_seuls_les_compatibles_sans_fichiers_Mac()
    {
        var depot = Path.Combine(_dossierTemp, "depot");
        Directory.CreateDirectory(Path.Combine(depot, "sous-dossier"));
        var zip = Path.Combine(depot, "paquet.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            Ecrire(archive, "machine.dwg");
            Ecrire(archive, "machine.dxf");
            Ecrire(archive, "__MACOSX/Textures/._inox.jpg");
            Ecrire(archive, "Textures/inox.jpg");
        }
        var famille = Path.Combine(depot, "porte.rfa");
        File.WriteAllText(famille, "x");
        File.WriteAllText(Path.Combine(depot, "sous-dossier", "logo.png"), "x");
        File.WriteAllText(Path.Combine(depot, "sous-dossier", "notes.txt"), "x");

        var travail = Path.Combine(_dossierTemp, "travail");
        var fichiers = RangementTelechargement.FichiersUtiles([zip, famille, Path.Combine(depot, "sous-dossier"), famille], travail);

        Assert.Equal(["machine.dwg", "inox.jpg", "porte.rfa", "logo.png"], fichiers.Select(Path.GetFileName));
        Assert.True(File.Exists(famille)); // l'original n'est pas touché
    }

    private static void Ecrire(ZipArchive archive, string nom)
    {
        using var flux = new StreamWriter(archive.CreateEntry(nom).Open());
        flux.Write(nom);
    }
}
