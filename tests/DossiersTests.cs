using ArchiTheque.Core;
using Microsoft.Data.Sqlite;

namespace ArchiTheque.Tests;

/// <summary>
/// Tests des dossiers virtuels et du classement manuel (jalon J2b), sur une petite bibliothèque
/// temporaire : la vraie bibliothèque et la vraie base ne sont jamais touchées.
/// </summary>
public sealed class DossiersTests : IDisposable
{
    private readonly string _dossierTemp = Path.Combine(Path.GetTempPath(), "ArchiThequeTests", Guid.NewGuid().ToString("N"));
    private readonly string _biblio;
    private readonly BaseDeDonnees _base;

    public DossiersTests()
    {
        _biblio = Path.Combine(_dossierTemp, "ressources");
        Creer(@"revit\Canape.rfa", "canape");
        Creer(@"revit\Chaise.rfa", "chaise");
        Creer(@"divers\photo.png", "photo");
        _base = new BaseDeDonnees(Path.Combine(_dossierTemp, "test.db"));
        new Indexeur(_base).Indexer(_biblio);
    }

    private long Id(string nom) => _base.ListerRessources().Single(r => r.Nom == nom).Id;
    private RessourceResume Ressource(string nom) => _base.ListerRessources().Single(r => r.Nom == nom);

    [Fact]
    public void Creer_renommer_et_ranger_dans_un_dossier()
    {
        var mobilier = _base.CreerDossier(Section.Revit, null, "Mobilier");
        var canapes = _base.CreerDossier(Section.Revit, mobilier, "Canapés");
        _base.ClasserDansDossier([Id("Canape")], Section.Revit, canapes);
        _base.RenommerDossier(canapes, "Sofas");

        Assert.Equal(canapes, Ressource("Canape").Dossiers[Section.Revit]);
        Assert.Equal("Sofas", _base.ListerDossiers().Single(d => d.Id == canapes).Nom);
        Assert.Null(Ressource("Chaise").Dossiers[Section.Revit]); // pas touchée
    }

    /// <summary>Pendant une indexation (écriture en cours), la fenêtre doit pouvoir lire la base sans attendre.</summary>
    [Fact]
    public void La_base_se_lit_pendant_une_ecriture()
    {
        _base.EnTransaction(() =>
        {
            _base.CreerDossier(Section.Revit, null, "En cours");
            var duree = System.Diagnostics.Stopwatch.StartNew();
            using var lecture = new BaseDeDonnees(_base.Chemin);
            Assert.Equal(3, lecture.ListerRessources().Count);
            Assert.Empty(lecture.ListerDossiers()); // pas encore validé : invisible pour les autres
            Assert.True(duree.Elapsed < TimeSpan.FromSeconds(5));
        });
    }

    [Fact]
    public void Un_nom_vide_ou_deja_pris_est_refuse()
    {
        _base.CreerDossier(Section.Revit, null, "Mobilier");

        Assert.Throws<ArgumentException>(() => _base.CreerDossier(Section.Revit, null, "  "));
        Assert.Throws<ArgumentException>(() => _base.CreerDossier(Section.Revit, null, "mobilier")); // sans tenir compte des majuscules
        _base.CreerDossier(Section.AutoCAD, null, "Mobilier"); // autorisé : autre section
    }

    [Fact]
    public void Supprimer_un_dossier_fait_remonter_son_contenu()
    {
        var mobilier = _base.CreerDossier(Section.Revit, null, "Mobilier");
        var canapes = _base.CreerDossier(Section.Revit, mobilier, "Canapés");
        var sousDossier = _base.CreerDossier(Section.Revit, canapes, "Cuir");
        _base.CreerDossier(Section.Revit, mobilier, "Cuir"); // même nom que le sous-dossier qui va remonter
        _base.ClasserDansDossier([Id("Canape")], Section.Revit, canapes);

        _base.SupprimerDossier(canapes);

        Assert.Equal(mobilier, Ressource("Canape").Dossiers[Section.Revit]);
        var remonte = _base.ListerDossiers().Single(d => d.Id == sousDossier);
        Assert.Equal(mobilier, remonte.ParentId);
        Assert.Equal("Cuir (2)", remonte.Nom);
        Assert.DoesNotContain(_base.ListerDossiers(), d => d.Id == canapes);
    }

    [Fact]
    public void Deplacer_et_ajouter_vers_une_autre_section()
    {
        _base.DeplacerVersSection([Id("photo")], Section.AClasser, Section.Illustrator, null);
        Assert.Equal([Section.Illustrator], Ressource("photo").Sections);

        _base.AjouterASection([Id("photo")], Section.Revit, null);
        Assert.Equal([Section.Revit, Section.Illustrator], Ressource("photo").Sections);
    }

    [Fact]
    public void Reindexer_ne_defait_pas_les_classements_manuels()
    {
        var mobilier = _base.CreerDossier(Section.Revit, null, "Mobilier");
        _base.ClasserDansDossier([Id("Canape")], Section.Revit, mobilier);
        _base.DeplacerVersSection([Id("photo")], Section.AClasser, Section.Illustrator, null);

        new Indexeur(_base).Indexer(_biblio);

        Assert.Equal(mobilier, Ressource("Canape").Dossiers[Section.Revit]);
        Assert.Equal([Section.Illustrator], Ressource("photo").Sections);
    }

    [Fact]
    public void Un_changement_de_racine_garde_les_dossiers_et_le_classement_manuel()
    {
        // Indexation depuis le sous-dossier « revit » : tout est « À classer ».
        var autreBase = new BaseDeDonnees(Path.Combine(_dossierTemp, "autre.db"));
        using (autreBase)
        {
            new Indexeur(autreBase).Indexer(Path.Combine(_biblio, "revit"));
            var canape = autreBase.ListerRessources().Single(r => r.Nom == "Canape").Id;
            autreBase.DeplacerVersSection([canape], Section.AClasser, Section.Logos, null); // choix manuel

            new Indexeur(autreBase).Indexer(_biblio); // racine plus large

            var ressources = autreBase.ListerRessources();
            Assert.Equal([Section.Logos], ressources.Single(r => r.Nom == "Canape").Sections); // manuel conservé
            Assert.Equal([Section.Revit], ressources.Single(r => r.Nom == "Chaise").Sections); // reclassé
        }
    }

    [Fact]
    public void Une_base_de_la_version_precedente_est_mise_a_jour_sans_perte()
    {
        // On fabrique une base « version 1 » (format des jalons J1 et J2a).
        var chemin = Path.Combine(_dossierTemp, "ancienne.db");
        using (var connexion = new SqliteConnection($"Data Source={chemin};Pooling=False"))
        {
            connexion.Open();
            using var commande = connexion.CreateCommand();
            commande.CommandText = """
                CREATE TABLE ressource (id INTEGER PRIMARY KEY, chemin TEXT NOT NULL UNIQUE COLLATE NOCASE,
                    racine TEXT NOT NULL COLLATE NOCASE, chemin_relatif TEXT NOT NULL, nom TEXT NOT NULL,
                    extension TEXT NOT NULL, taille INTEGER NOT NULL, date_modification INTEGER NOT NULL,
                    empreinte TEXT NOT NULL, date_ajout TEXT NOT NULL, date_derniere_vue TEXT NOT NULL,
                    introuvable INTEGER NOT NULL DEFAULT 0);
                CREATE TABLE ressource_section (ressource_id INTEGER NOT NULL REFERENCES ressource(id) ON DELETE CASCADE,
                    section TEXT NOT NULL, PRIMARY KEY (ressource_id, section));
                INSERT INTO ressource VALUES (1, 'C:\x\revit\a.rfa', 'C:\x', 'revit\a.rfa', 'a', '.rfa', 1, 0, 'E', 'd', 'd', 0);
                INSERT INTO ressource_section VALUES (1, 'revit');
                PRAGMA user_version = 1;
                """;
            commande.ExecuteNonQuery();
        }

        using var miseAJour = new BaseDeDonnees(chemin);
        var ressource = Assert.Single(miseAJour.ListerRessources());
        Assert.Equal([Section.Revit], ressource.Sections);
        var dossier = miseAJour.CreerDossier(Section.Revit, null, "Nouveau");
        miseAJour.ClasserDansDossier([ressource.Id], Section.Revit, dossier);
        Assert.Equal(dossier, miseAJour.ListerRessources().Single().Dossiers[Section.Revit]);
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
