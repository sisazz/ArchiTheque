using ArchiTheque.Core;

namespace ArchiTheque.Tests;

/// <summary>Tests des paramètres enregistrés et de la lecture des miniatures intégrées.</summary>
public sealed class ParametresEtApercusTests : IDisposable
{
    private readonly string _dossierTemp = Path.Combine(Path.GetTempPath(), "ArchiThequeTests", Guid.NewGuid().ToString("N"));

    public ParametresEtApercusTests() => Directory.CreateDirectory(_dossierTemp);

    [Fact]
    public void Les_parametres_sont_conserves_apres_enregistrement()
    {
        var chemin = Path.Combine(_dossierTemp, "parametres.json");
        new Parametres { TailleVignettes = 200, Theme = ThemeChoisi.Sombre, IllustratorIncorporer = true }.Enregistrer(chemin);

        var relus = Parametres.Charger(chemin);
        Assert.Equal(200, relus.TailleVignettes);
        Assert.Equal(ThemeChoisi.Sombre, relus.Theme);
        Assert.True(relus.IllustratorIncorporer);
        Assert.False(new Parametres().IllustratorIncorporer); // par défaut : en lien
    }

    [Fact]
    public void Le_compte_choisi_est_garde_pour_chaque_site_et_l_ancien_reglage_BiblioCAD_est_repris()
    {
        var chemin = Path.Combine(_dossierTemp, "comptes.json");
        var parametres = new Parametres();
        parametres.ChoisirCompte("BIMobject", "b1");
        parametres.Enregistrer(chemin);
        Assert.Equal("b1", Parametres.Charger(chemin).CompteActif("bimobject"));

        // Fichier écrit par l'ancienne version : un seul champ « CompteBiblioCAD ».
        File.WriteAllText(chemin, """{ "CompteBiblioCAD": "a1" }""");
        var relus = Parametres.Charger(chemin);
        Assert.Equal("a1", relus.CompteActif("BiblioCAD"));
        relus.Enregistrer(chemin);
        Assert.DoesNotContain("\"CompteBiblioCAD\"", File.ReadAllText(chemin));
        Assert.Equal("a1", Parametres.Charger(chemin).CompteActif("BiblioCAD"));
    }

    [Fact]
    public void Sites_ajoutes_et_sites_masques_sont_gardes()
    {
        var chemin = Path.Combine(_dossierTemp, "sites.json");
        var parametres = new Parametres();
        parametres.SitesPersonnels.Add(new SitePersonnel("Mon site", "https://www.exemple.com/"));
        parametres.SitesMasques.Add("dwgfree");
        parametres.Enregistrer(chemin);

        var relus = Parametres.Charger(chemin);
        Assert.Equal(new SitePersonnel("Mon site", "https://www.exemple.com/"), Assert.Single(relus.SitesPersonnels));
        Assert.Equal(["dwgfree"], relus.SitesMasques);

        // Fichier d'une version précédente, sans ces réglages : listes vides, jamais nulles.
        File.WriteAllText(chemin, """{ "SitesPersonnels": null }""");
        var anciens = Parametres.Charger(chemin);
        Assert.Empty(anciens.SitesPersonnels);
        Assert.Empty(anciens.SitesMasques);
    }

    [Fact]
    public void Un_fichier_de_parametres_absent_ou_abime_donne_les_valeurs_par_defaut()
    {
        var chemin = Path.Combine(_dossierTemp, "abime.json");
        File.WriteAllText(chemin, "{ pas du json");

        Assert.Equal(ThemeChoisi.CommeWindows, Parametres.Charger(chemin).Theme);
        Assert.Equal(128, Parametres.Charger(Path.Combine(_dossierTemp, "absent.json")).TailleVignettes);
    }

    [Fact]
    public void Un_faux_fichier_revit_ou_autocad_ne_fait_pas_planter_la_lecture()
    {
        var faux = Path.Combine(_dossierTemp, "faux.rfa");
        File.WriteAllText(faux, "ceci n'est pas une famille Revit");
        var fauxDwg = Path.Combine(_dossierTemp, "faux.dwg");
        File.WriteAllText(fauxDwg, "AC1032 mais rien derrière");

        Assert.Null(ApercuIntegre.Extraire(faux));
        Assert.Null(ApercuIntegre.Extraire(fauxDwg));
    }

    /// <summary>
    /// Test sur de vrais fichiers du dossier de test, s'il est présent sur ce poste
    /// (lecture seule). Sinon, le test ne vérifie rien.
    /// </summary>
    [Fact]
    public void Les_miniatures_des_vrais_fichiers_de_test_sont_lues()
    {
        var dossierTest = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"..\..\..\..\teste - ressources"));
        if (!Directory.Exists(dossierTest)) return;

        var rfa = Directory.EnumerateFiles(dossierTest, "Canape*.rfa", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(dossierTest, "*.rfa", SearchOption.AllDirectories))
            .Select(ApercuIntegre.Extraire).FirstOrDefault(a => a is not null);
        var dwg = Directory.EnumerateFiles(dossierTest, "*.dwg", SearchOption.AllDirectories)
            .Select(ApercuIntegre.Extraire).FirstOrDefault(a => a is not null);

        Assert.NotNull(rfa);
        Assert.Equal(0x89, rfa![0]); // signature PNG
        Assert.NotNull(dwg);
    }

    public void Dispose() => Directory.Delete(_dossierTemp, recursive: true);
}
