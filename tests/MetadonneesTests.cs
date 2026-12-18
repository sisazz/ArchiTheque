using System.Text;
using ArchiTheque.Core;

namespace ArchiTheque.Tests;

/// <summary>
/// Tests du jalon J3 : tags, favoris, source / licence, description, version Revit, matériaux PBR,
/// dossiers suivis. Bibliothèque et base temporaires : rien de réel n'est touché.
/// </summary>
public sealed class MetadonneesTests : IDisposable
{
    private readonly string _dossierTemp = Path.Combine(Path.GetTempPath(), "ArchiThequeTests", Guid.NewGuid().ToString("N"));
    private readonly string _biblio;
    private readonly BaseDeDonnees _base;

    public MetadonneesTests()
    {
        _biblio = Path.Combine(_dossierTemp, "ressources");
        Creer(@"revit\Canape.rfa", "canape");
        Creer(@"illustrator\textures\chene_diffuse.jpg", "a");
        Creer(@"illustrator\textures\chene_Normal.jpg", "b");
        Creer(@"illustrator\textures\chene_roughness_4k.jpg", "c");
        Creer(@"illustrator\textures\herbe.jpg", "d");
        Creer(@"illustrator\textures\eau_normal.jpg", "e"); // seule : pas de matériau
        _base = new BaseDeDonnees(Path.Combine(_dossierTemp, "test.db"));
        new Indexeur(_base).Indexer(_biblio);
    }

    private RessourceResume R(string nom) => _base.ListerRessources().Single(r => r.Nom == nom);

    [Fact]
    public void Tags_description_source_et_favoris_sont_enregistres()
    {
        var canape = R("Canape").Id;
        var herbe = R("herbe").Id;

        _base.AjouterTag([canape, herbe], "Extérieur");
        _base.AjouterTag([canape], "extérieur"); // même tag, autre écriture : pas de doublon
        _base.AjouterTag([canape], "Cuir");
        _base.DefinirDescription(canape, "  Canapé trois places  ");
        _base.DefinirSource([canape, herbe], "bimobject.com");
        _base.DefinirFavori([canape], true);

        Assert.Equal(["Cuir", "Extérieur"], R("Canape").Tags);
        Assert.Equal(["Extérieur"], R("herbe").Tags);
        Assert.Equal("Canapé trois places", R("Canape").Description);
        Assert.Equal("bimobject.com", R("herbe").Source);
        Assert.True(R("Canape").Favori);
        Assert.False(R("herbe").Favori);
        Assert.Equal(["Cuir", "Extérieur"], _base.ListerTags());

        _base.RetirerTag([canape], "Cuir");
        Assert.Equal(["Extérieur"], _base.ListerTags()); // « Cuir » n'est plus utilisé : il disparaît
    }

    [Fact]
    public void Le_nom_personnalise_est_enregistre_sans_toucher_au_fichier()
    {
        var canape = R("Canape");
        _base.DefinirNomPersonnalise(canape.Id, "  Canapé d'angle  ");

        var renomme = _base.ListerRessources().Single(r => r.Id == canape.Id);
        Assert.Equal("Canapé d'angle", renomme.NomPersonnalise);
        Assert.Equal("Canape", renomme.Nom);                 // le nom du fichier ne change pas
        Assert.True(File.Exists(canape.Chemin));             // le fichier est toujours là, sous son nom

        // Une nouvelle indexation conserve le nom choisi.
        new Indexeur(_base).Indexer(_biblio);
        Assert.Equal("Canapé d'angle", R("Canape").NomPersonnalise);

        // Un nom vide rétablit le nom du fichier.
        _base.DefinirNomPersonnalise(canape.Id, "   ");
        Assert.Null(R("Canape").NomPersonnalise);
    }

    [Fact]
    public void Le_reglage_des_sous_dossiers_est_memorise_par_dossier()
    {
        Assert.Empty(_base.ListerSousDossiersMasques()); // par défaut : tout est affiché

        _base.DefinirSousDossiersMasques("Illustrator:", true);
        _base.DefinirSousDossiersMasques("Illustrator:", true); // deux fois : pas d'erreur
        _base.DefinirSousDossiersMasques("Revit:12", true);
        Assert.Equal(["Illustrator:", "Revit:12"], _base.ListerSousDossiersMasques().Order());

        _base.DefinirSousDossiersMasques("Illustrator:", false);
        Assert.Equal(["Revit:12"], _base.ListerSousDossiersMasques());
    }

    [Fact]
    public void Les_maps_pbr_sont_regroupees_en_un_materiau()
    {
        var ressources = _base.ListerRessources();
        var principal = Assert.Single(ressources, r => r.Maps.Count > 0);

        Assert.Equal("chene", principal.NomMateriau);
        Assert.Equal("chene_diffuse", principal.Nom); // l'image principale est la map « couleur »
        Assert.Equal([RoleMap.Couleur, RoleMap.Normal, RoleMap.Rugosite], principal.Maps.Select(m => m.Role));
        Assert.Equal(2, ressources.Count(r => r.EstMapSecondaire));
        Assert.False(R("eau_normal").EstMapSecondaire);
        Assert.Empty(R("eau_normal").Maps);
    }

    [Fact]
    public void Analyse_des_noms_pbr()
    {
        Assert.Equal(("bois", RoleMap.Couleur), RegroupementPbr.Analyser("bois_BaseColor"));
        Assert.Equal(("Brick Wall 02", RoleMap.Occlusion), RegroupementPbr.Analyser("Brick Wall 02_ao_2k"));
        Assert.Equal(("metal", RoleMap.Metal), RegroupementPbr.Analyser("metal-metallic"));
        Assert.Null(RegroupementPbr.Analyser("herbe"));
    }

    [Fact]
    public void Lecture_des_trois_formes_de_version_revit()
    {
        static byte[] Utf16(string texte) => Encoding.Unicode.GetBytes(texte);

        Assert.Equal(new VersionRevit(2024, false), InfosRevit.Analyser(Utf16("Worksharing: Not enabled\0Format: 2024\0Build: 24.1")));
        Assert.Equal(new VersionRevit(2012, false), InfosRevit.Analyser(Utf16("Autodesk Revit Architecture 2012 (Build: 20110309_2315(x64))")));
        Assert.Equal(new VersionRevit(2008, true), InfosRevit.Analyser(Utf16("Revit Build: 20070403_1700")));
        Assert.Null(InfosRevit.Analyser(Utf16("rien d'utile")));

        // Texte décalé d'un octet (cas réel de certains fichiers récents).
        var decale = new byte[] { 0 }.Concat(Utf16("Format: 2021")).ToArray();
        Assert.Equal(new VersionRevit(2021, false), InfosRevit.Analyser(decale));
    }

    [Fact]
    public void Les_dossiers_indexes_sont_suivis_sans_doublon()
    {
        Assert.Equal([_biblio], _base.ListerDossiersSuivis());

        _base.AjouterDossierSuivi(Path.Combine(_biblio, "revit")); // déjà couvert : ignoré
        Assert.Equal([_biblio], _base.ListerDossiersSuivis());

        _base.AjouterDossierSuivi(_dossierTemp); // plus large : remplace l'ancien
        Assert.Equal([_dossierTemp], _base.ListerDossiersSuivis());

        _base.RetirerDossierSuivi(_dossierTemp);
        Assert.Empty(_base.ListerDossiersSuivis());
        Assert.NotEmpty(_base.ListerRessources()); // les éléments restent
    }

    [Fact]
    public void Les_vraies_familles_de_test_donnent_leur_version()
    {
        var dossierTest = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"..\..\..\..\teste - ressources"));
        var famille = Directory.Exists(dossierTest)
            ? Directory.EnumerateFiles(dossierTest, "774 Cliff soffbord 75x75 High.rfa", SearchOption.AllDirectories).FirstOrDefault()
            : null;
        if (famille is null) return; // dossier de test absent sur ce poste

        Assert.Equal(new VersionRevit(2012, false), InfosRevit.LireVersion(famille));
    }

    private void Creer(string cheminRelatif, string contenu)
    {
        var chemin = Path.Combine(_biblio, cheminRelatif);
        Directory.CreateDirectory(Path.GetDirectoryName(chemin)!);
        File.WriteAllText(chemin, contenu);
    }

    public void Dispose()
    {
        _base.Dispose();
        Directory.Delete(_dossierTemp, recursive: true);
    }
}
