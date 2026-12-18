using ArchiTheque.Core;

namespace ArchiTheque.Tests;

/// <summary>
/// Tests de l'indexation sur une petite bibliothèque fabriquée dans un dossier temporaire,
/// avec une base temporaire : la vraie bibliothèque et la vraie base ne sont jamais touchées.
/// </summary>
public sealed class IndexeurTests : IDisposable
{
    private readonly string _dossierTemp = Path.Combine(Path.GetTempPath(), "ArchiThequeTests", Guid.NewGuid().ToString("N"));
    private readonly string _biblio;
    private readonly BaseDeDonnees _base;

    public IndexeurTests()
    {
        _biblio = Path.Combine(_dossierTemp, "ressources");
        Creer(@"revit\Canape.rfa", "canape");
        Creer(@"revit\Canape.0001.rfa", "ancienne version");      // sauvegarde avec principal → ignorée
        Creer(@"revit\Orpheline.0002.rfa", "orpheline");          // sauvegarde sans principal → indexée
        Creer(@"revit\Chaise\chaise.dwg", "chaise");              // .dwg dans Revit → Revit + AutoCAD
        Creer(@"revit\Chaise\notice.txt", "notice");              // ignoré
        Creer(@"bibliothèques autocad\table.dwg", "table");
        Creer(@"bibliothèques autocad\table.bak", "table");       // ignoré
        Creer(@"illustrator\textures\herbe.jpg", "herbe");
        Creer(@"illustrator\textures\herbe copie.jpg", "herbe");  // doublon de herbe.jpg
        Creer(@"logo\HAU.png", "logo");
        Creer(@"divers\inconnu.png", "inconnu");                  // dossier inconnu → À classer
        _base = new BaseDeDonnees(Path.Combine(_dossierTemp, "test.db"));
    }

    [Fact]
    public void Premiere_indexation_classe_ignore_et_detecte_les_doublons()
    {
        var rapport = new Indexeur(_base).Indexer(_biblio);

        Assert.Equal(11, rapport.FichiersAnalyses);
        Assert.Equal(8, rapport.Nouveaux);
        Assert.Equal(3, rapport.Ignores.Count);
        Assert.Contains(rapport.Ignores, i => i.Motif == MotifExclusion.CopieSauvegardeRevit);

        Assert.Equal(3, rapport.ParSection[Section.Revit]);        // Canape, Orpheline, chaise.dwg
        Assert.Equal(2, rapport.ParSection[Section.AutoCAD]);      // table.dwg + chaise.dwg
        Assert.Equal(2, rapport.ParSection[Section.Illustrator]);
        Assert.Equal(1, rapport.ParSection[Section.Logos]);
        Assert.Equal(1, rapport.ParSection[Section.AClasser]);

        var doublon = Assert.Single(rapport.Doublons);
        Assert.Equal(2, doublon.Chemins.Count);
    }

    [Fact]
    public void Un_fichier_illisible_est_signale_sans_arreter_les_autres()
    {
        using (new FileStream(Path.Combine(_biblio, @"logo\HAU.png"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var rapport = new Indexeur(_base).Indexer(_biblio);
            Assert.Equal(7, rapport.Nouveaux);
            Assert.Contains("HAU.png", Assert.Single(rapport.Erreurs));
        }
        Assert.Equal(1, new Indexeur(_base).Indexer(_biblio).Nouveaux); // retrouvé une fois libéré
    }

    [Fact]
    public void Un_fichier_modifie_recoit_sa_nouvelle_empreinte()
    {
        new Indexeur(_base).Indexer(_biblio);
        Creer(@"logo\HAU.png", "logo refait");
        Assert.Equal(1, new Indexeur(_base).Indexer(_biblio).MisAJour);
        Assert.Equal(Empreinte.Calculer(Path.Combine(_biblio, @"logo\HAU.png")),
            _base.ListerRessources().Single(r => r.Nom == "HAU").Empreinte);
    }

    [Fact]
    public void Deux_indexations_en_meme_temps_ne_se_genent_pas()
    {
        Parallel.For(0, 6, _ =>
        {
            using var autre = new BaseDeDonnees(_base.Chemin);
            new Indexeur(autre).Indexer(_biblio);
        });
        var ressources = _base.ListerRessources();
        Assert.Equal(8, ressources.Count);
        Assert.DoesNotContain(ressources, r => r.Introuvable);
    }

    [Fact]
    public void Supprimer_une_ressource_la_retire_de_la_base_avec_ses_tags()
    {
        new Indexeur(_base).Indexer(_biblio);
        var table = _base.ListerRessources().Single(r => r.Nom == "table");
        _base.AjouterTag([table.Id], "à jeter");

        _base.SupprimerRessource(table.Id);

        Assert.DoesNotContain(_base.ListerRessources(), r => r.Id == table.Id);
        Assert.DoesNotContain("à jeter", _base.ListerTags());
        Assert.Equal(7, _base.ListerRessources().Count); // les autres ne sont pas touchées
    }

    [Fact]
    public void Retirer_d_une_section_garde_les_autres_et_la_derniere_va_dans_A_classer()
    {
        new Indexeur(_base).Indexer(_biblio);
        var chaise = _base.ListerRessources().Single(r => r.Nom == "chaise");   // Revit + AutoCAD
        var table = _base.ListerRessources().Single(r => r.Nom == "table");     // AutoCAD seulement

        _base.RetirerDeSection([chaise.Id, table.Id], Section.AutoCAD);
        new Indexeur(_base).Indexer(_biblio); // une nouvelle indexation ne défait pas le retrait

        var apres = _base.ListerRessources();
        Assert.Equal([Section.Revit], apres.Single(r => r.Id == chaise.Id).Sections);
        Assert.Equal([Section.AClasser], apres.Single(r => r.Id == table.Id).Sections);
        Assert.True(File.Exists(table.Chemin)); // le fichier n'est pas touché
    }

    [Fact]
    public void Garder_un_doublon_reprend_les_sections_favori_et_tags_des_autres()
    {
        new Indexeur(_base).Indexer(_biblio);
        var chaise = _base.ListerRessources().Single(r => r.Nom == "chaise");   // Revit + AutoCAD
        var table = _base.ListerRessources().Single(r => r.Nom == "table");     // AutoCAD seulement
        _base.RetirerDeSection([chaise.Id], Section.AutoCAD);                   // chaise : Revit seulement
        _base.DefinirFavori([table.Id], true);
        _base.AjouterTag([table.Id], "bois");
        _base.DefinirDescription(table.Id, "en chêne");
        chaise = _base.ListerRessources().Single(r => r.Id == chaise.Id);
        table = _base.ListerRessources().Single(r => r.Id == table.Id);

        _base.FusionnerDoublons(chaise, [table]);

        var apres = _base.ListerRessources();
        Assert.DoesNotContain(apres, r => r.Id == table.Id);
        var gardee = apres.Single(r => r.Id == chaise.Id);
        Assert.Equal([Section.Revit, Section.AutoCAD], gardee.Sections);
        Assert.True(gardee.Favori);
        Assert.Contains("bois", gardee.Tags);
        Assert.Equal("en chêne", gardee.Description);
        Assert.True(File.Exists(table.Chemin)); // la base ne touche jamais aux fichiers (Corbeille gérée à part)
    }

    [Fact]
    public void Relancer_l_indexation_ne_cree_pas_de_double_entree()
    {
        new Indexeur(_base).Indexer(_biblio);
        var second = new Indexeur(_base).Indexer(_biblio);

        Assert.Equal(0, second.Nouveaux);
        Assert.Equal(8, second.Inchanges);
        Assert.Equal(3, second.ParSection[Section.Revit]);
    }

    [Fact]
    public void Un_fichier_modifie_est_mis_a_jour_et_un_fichier_disparu_est_signale()
    {
        new Indexeur(_base).Indexer(_biblio);

        // Modification d'un fichier de test (dans le dossier temporaire uniquement).
        var table = Path.Combine(_biblio, @"bibliothèques autocad\table.dwg");
        File.WriteAllText(table, "table modifiée");
        File.SetLastWriteTimeUtc(table, DateTime.UtcNow.AddMinutes(1));
        File.Delete(Path.Combine(_biblio, @"logo\HAU.png"));

        var rapport = new Indexeur(_base).Indexer(_biblio);

        Assert.Equal(1, rapport.MisAJour);
        Assert.Equal([@"logo\HAU.png"], rapport.Introuvables);
        Assert.False(rapport.ParSection.ContainsKey(Section.Logos));
    }

    [Fact]
    public void Indexer_un_sous_dossier_puis_le_dossier_parent_reclasse_sans_erreur()
    {
        // Indexé depuis « illustrator » : « textures » n'est pas un dossier principal → À classer.
        var avant = new Indexeur(_base).Indexer(Path.Combine(_biblio, "illustrator"));
        Assert.Equal(2, avant.ParSection[Section.AClasser]);

        // Puis depuis la vraie racine : les fichiers sont rattachés et reclassés dans Illustrator.
        var apres = new Indexeur(_base).Indexer(_biblio);
        Assert.Equal(2, apres.Reclasses);
        Assert.Equal(2, apres.ParSection[Section.Illustrator]);
        Assert.Equal(1, apres.ParSection[Section.AClasser]); // seul « divers\inconnu.png » reste à classer
        Assert.Equal(8, _base.ListerRessources().Count);
    }

    [Fact]
    public void Reindexer_un_sous_dossier_garde_la_racine_la_plus_large()
    {
        new Indexeur(_base).Indexer(_biblio);
        var sousDossier = new Indexeur(_base).Indexer(Path.Combine(_biblio, "illustrator"));

        Assert.Equal(0, sousDossier.Reclasses);
        Assert.Equal(2, sousDossier.ParSection[Section.Illustrator]);
        Assert.Empty(sousDossier.Introuvables); // les fichiers hors du sous-dossier ne sont pas « introuvables »
    }

    [Fact]
    public void ListerRessources_renvoie_les_sections_de_chaque_ressource()
    {
        new Indexeur(_base).Indexer(_biblio);
        var chaise = Assert.Single(_base.ListerRessources(), r => r.Nom == "chaise");
        Assert.Equal([Section.Revit, Section.AutoCAD], chaise.Sections);
    }

    [Fact]
    public void Le_rapport_texte_contient_les_rubriques_principales()
    {
        var texte = new Indexeur(_base).Indexer(_biblio).EnTexte();

        Assert.Contains("RÉPARTITION PAR SECTION", texte);
        Assert.Contains("DOUBLONS", texte);
        Assert.Contains("Copies de sauvegarde Revit", texte);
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
