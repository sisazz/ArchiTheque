using System.IO.Compression;
using ArchiTheque.Core;

namespace ArchiTheque.Tests;

/// <summary>Tests de la sauvegarde / restauration (.zip avec la base et les réglages).</summary>
public sealed class SauvegardeTests : IDisposable
{
    private readonly string _racine = Path.Combine(Path.GetTempPath(), "ArchiThequeTests", Guid.NewGuid().ToString("N"));
    private string Donnees => Path.Combine(_racine, "donnees");

    public SauvegardeTests() => Directory.CreateDirectory(Donnees);

    private int NombreDossiers()
    {
        using var baseDeDonnees = new BaseDeDonnees(Path.Combine(Donnees, "architheque.db"));
        return baseDeDonnees.ListerDossiers().Count;
    }

    [Fact]
    public void Une_sauvegarde_restauree_remet_la_base_et_les_reglages_et_garde_l_etat_precedent()
    {
        using (var baseDeDonnees = new BaseDeDonnees(Path.Combine(Donnees, "architheque.db")))
            baseDeDonnees.CreerDossier(Section.Revit, null, "Portes");
        new Parametres { TailleVignettes = 200 }.Enregistrer(Path.Combine(Donnees, "parametres.json"));

        var zip = Path.Combine(_racine, "sauvegarde.zip");
        Sauvegarde.Creer(zip, Donnees);
        Assert.Null(Sauvegarde.Verifier(zip));

        // Après la sauvegarde, l'utilisateur change des choses…
        using (var baseDeDonnees = new BaseDeDonnees(Path.Combine(Donnees, "architheque.db")))
            baseDeDonnees.CreerDossier(Section.Revit, null, "Fenêtres");
        new Parametres { TailleVignettes = 100 }.Enregistrer(Path.Combine(Donnees, "parametres.json"));
        Assert.Equal(2, NombreDossiers());

        // … puis restaure : au « démarrage », la sauvegarde est appliquée.
        Sauvegarde.PreparerRestauration(zip, Donnees);
        Assert.True(Sauvegarde.AppliquerRestaurationEnAttente(Donnees));

        Assert.Equal(1, NombreDossiers());
        Assert.Equal(200, Parametres.Charger(Path.Combine(Donnees, "parametres.json")).TailleVignettes);
        Assert.False(File.Exists(Path.Combine(Donnees, Sauvegarde.NomRestaurationEnAttente)));
        // L'état d'avant la restauration est gardé, sous forme de sauvegarde.
        var securite = Assert.Single(Directory.GetFiles(Path.Combine(Donnees, "sauvegardes"), "avant-restauration-*.zip"));
        Assert.Null(Sauvegarde.Verifier(securite));
        Assert.False(Sauvegarde.AppliquerRestaurationEnAttente(Donnees)); // rien en attente
    }

    [Fact]
    public void Un_zip_quelconque_n_est_pas_accepte()
    {
        var zip = Path.Combine(_racine, "autre.zip");
        File.WriteAllText(Path.Combine(_racine, "notes.txt"), "bonjour");
        using (var archive = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create))
            archive.CreateEntryFromFile(Path.Combine(_racine, "notes.txt"), "architheque.db");
        Assert.NotNull(Sauvegarde.Verifier(zip));
        File.WriteAllText(Path.Combine(_racine, "pas-un-zip.zip"), "rien");
        Assert.NotNull(Sauvegarde.Verifier(Path.Combine(_racine, "pas-un-zip.zip")));
    }

    [Fact]
    public void Une_sauvegarde_abimee_ne_change_rien()
    {
        using (var baseDeDonnees = new BaseDeDonnees(Path.Combine(Donnees, "architheque.db")))
            baseDeDonnees.CreerDossier(Section.Revit, null, "Portes");

        // Bon début de fichier, mais le reste n'est pas une base.
        var fausse = Path.Combine(_racine, "fausse.db");
        File.WriteAllText(fausse, "SQLite format 3\0" + new string('x', 5000));
        var zip = Path.Combine(_racine, "abimee.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
            archive.CreateEntryFromFile(fausse, "architheque.db");
        Assert.Null(Sauvegarde.Verifier(zip));

        Sauvegarde.PreparerRestauration(zip, Donnees);
        Assert.Throws<InvalidDataException>(() => Sauvegarde.AppliquerRestaurationEnAttente(Donnees));
        Assert.Equal(1, NombreDossiers());
        Assert.False(Sauvegarde.AppliquerRestaurationEnAttente(Donnees)); // pas de nouvel essai à chaque démarrage
        Assert.Empty(Directory.GetDirectories(Donnees, "restauration-*"));
    }

    [Fact]
    public void Une_base_actuelle_abimee_peut_etre_remplacee_et_reste_gardee()
    {
        using (var baseDeDonnees = new BaseDeDonnees(Path.Combine(Donnees, "architheque.db")))
            baseDeDonnees.CreerDossier(Section.Revit, null, "Portes");
        var zip = Path.Combine(_racine, "bonne.zip");
        Sauvegarde.Creer(zip, Donnees);

        File.WriteAllText(Path.Combine(Donnees, "architheque.db"), "abîmée");
        Sauvegarde.PreparerRestauration(zip, Donnees);
        Assert.True(Sauvegarde.AppliquerRestaurationEnAttente(Donnees));
        Assert.Equal(1, NombreDossiers());
        Assert.Contains(Directory.GetFiles(Path.Combine(Donnees, "sauvegardes")), f => f.EndsWith(".db"));
    }

    public void Dispose()
    {
        try { Directory.Delete(_racine, recursive: true); }
        catch (IOException) { /* fichier encore ouvert : sans gravité */ }
    }
}
