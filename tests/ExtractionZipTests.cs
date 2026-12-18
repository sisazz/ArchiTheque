using System.IO.Compression;
using ArchiTheque.Core;

namespace ArchiTheque.Tests;

/// <summary>Tests de l'extraction prudente des .zip (limites de taille et de nombre, tailles truquées, chemins).</summary>
public sealed class ExtractionZipTests : IDisposable
{
    private readonly string _racine = Path.Combine(Path.GetTempPath(), "ArchiThequeTests", Guid.NewGuid().ToString("N"));
    private string Cible => Path.Combine(_racine, "cible");

    public ExtractionZipTests() => Directory.CreateDirectory(_racine);

    private string CreerZip(params (string Nom, int Taille)[] fichiers)
    {
        var zip = Path.Combine(_racine, Guid.NewGuid().ToString("N") + ".zip");
        using var archive = ZipFile.Open(zip, ZipArchiveMode.Create);
        foreach (var (nom, taille) in fichiers)
        {
            using var flux = archive.CreateEntry(nom).Open();
            flux.Write(new byte[taille]);
        }
        return zip;
    }

    [Fact]
    public void Un_zip_normal_est_extrait()
    {
        ExtractionZip.Extraire(CreerZip(("a.dwg", 100), ("sous/b.rfa", 50)), Cible);
        Assert.Equal(100, new FileInfo(Path.Combine(Cible, "a.dwg")).Length);
        Assert.True(File.Exists(Path.Combine(Cible, "sous", "b.rfa")));
    }

    [Fact]
    public void Un_zip_trop_gros_ou_trop_garni_est_refuse_sans_rien_ecrire()
    {
        var zip = CreerZip(("a.dwg", 600), ("b.dwg", 600));
        Assert.Throws<InvalidDataException>(() => ExtractionZip.Extraire(zip, Cible, tailleMax: 1000));
        Assert.Throws<InvalidDataException>(() => ExtractionZip.Extraire(zip, Cible, nombreMax: 1));
        Assert.False(Directory.Exists(Cible));
    }

    [Fact]
    public void Une_taille_annoncee_truquee_ne_permet_pas_de_depasser_la_limite()
    {
        // Le .zip contient 5 Mo mais annonce 100 octets (champ « taille » du répertoire central).
        var zip = CreerZip(("a.dwg", 5_000_000));
        var octets = File.ReadAllBytes(zip);
        var position = octets.AsSpan().LastIndexOf("PK\u0001\u0002"u8);
        BitConverter.TryWriteBytes(octets.AsSpan(position + 24), 100);
        File.WriteAllBytes(zip, octets);

        try { ExtractionZip.Extraire(zip, Cible, tailleMax: 1000); }
        catch (InvalidDataException) { /* refusé : très bien aussi */ }
        var ecrit = Directory.Exists(Cible)
            ? new DirectoryInfo(Cible).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;
        Assert.InRange(ecrit, 0, 1000);
    }

    [Fact]
    public void Un_chemin_qui_sort_du_dossier_est_refuse()
    {
        Assert.ThrowsAny<IOException>(() => ExtractionZip.Extraire(CreerZip(("../dehors.dwg", 10)), Cible));
        Assert.False(File.Exists(Path.Combine(_racine, "dehors.dwg")));
    }

    public void Dispose()
    {
        try { Directory.Delete(_racine, recursive: true); } catch (IOException) { }
    }
}
