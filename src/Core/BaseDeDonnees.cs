using System.Globalization;
using Microsoft.Data.Sqlite;

namespace ArchiTheque.Core;

/// <summary>Ce que la base sait déjà d'un fichier, pour savoir s'il a changé depuis le dernier scan.</summary>
public sealed record RessourceConnue(long Id, string Racine, long Taille, long DateModificationTicks, bool VersionLue);

/// <summary>Une image d'un matériau PBR (voir <see cref="RegroupementPbr"/>).</summary>
public sealed record MapPbr(RoleMap Role, string Nom, string Chemin);

/// <summary>
/// Résumé d'une ressource, tel qu'affiché dans la galerie. <see cref="Dossiers"/> donne, pour chaque
/// section où elle apparaît, le dossier virtuel qui la contient (<c>null</c> = à la racine de la section).
/// </summary>
public sealed record RessourceResume(
    long Id, string Chemin, string CheminRelatif, string Nom, string Extension,
    long Taille, string Empreinte, bool Introuvable, IReadOnlyDictionary<Section, long?> Dossiers)
{
    /// <summary>Sections où la ressource apparaît, dans l'ordre d'affichage.</summary>
    public IReadOnlyList<Section> Sections => Dossiers.Keys.Order().ToList();

    public string Description { get; init; } = "";

    /// <summary>Nom choisi par l'utilisateur dans ArchiThèque ; <c>null</c> = nom du fichier. Le fichier n'est jamais renommé.</summary>
    public string? NomPersonnalise { get; init; }

    /// <summary>Site d'origine, auteur, conditions d'utilisation… (texte libre).</summary>
    public string Source { get; init; } = "";

    public bool Favori { get; init; }
    public VersionRevit? VersionRevit { get; init; }
    public DateTime DateAjout { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>Pour l'image principale d'un matériau PBR : toutes ses maps (elle comprise). Vide sinon.</summary>
    public IReadOnlyList<MapPbr> Maps { get; init; } = [];

    /// <summary>Nom du matériau PBR (ex. « chene ») ; <c>null</c> si ce n'est pas un matériau PBR.</summary>
    public string? NomMateriau { get; init; }

    /// <summary>Vrai pour une map secondaire d'un matériau PBR : elle n'est pas affichée seule dans la galerie.</summary>
    public bool EstMapSecondaire { get; init; }
}

/// <summary>Un dossier virtuel créé par l'utilisateur dans une section (n'existe que dans la base).</summary>
public sealed record Dossier(long Id, Section Section, long? ParentId, string Nom);

/// <summary>Groupe de fichiers au contenu identique.</summary>
public sealed record GroupeDoublons(string Empreinte, long Taille, IReadOnlyList<string> Chemins);

/// <summary>
/// Accès à la base SQLite d'ArchiThèque. Elle ne contient que des MÉTADONNÉES :
/// les fichiers eux-mêmes restent à leur place et ne sont jamais copiés ni modifiés.
/// </summary>
public sealed class BaseDeDonnees : IDisposable
{
    /// <summary>Version du schéma, pour pouvoir le faire évoluer plus tard sans perdre de données.</summary>
    internal const int VersionSchema = 4;

    private readonly SqliteConnection _connexion;
    private SqliteTransaction? _transaction;

    /// <summary>Emplacement standard : C:\Users\…\AppData\Local\ArchiThèque\architheque.db (décision J1-2).</summary>
    public static string CheminParDefaut => Path.Combine(InfosApplication.DossierDonnees, "architheque.db");

    /// <summary>Chemin du fichier de base de données ouvert.</summary>
    public string Chemin { get; }

    /// <summary>Ouvre la base (et la crée si elle n'existe pas encore).</summary>
    public BaseDeDonnees(string chemin)
    {
        Chemin = Path.GetFullPath(chemin);
        Directory.CreateDirectory(Path.GetDirectoryName(Chemin)!);

        // Pooling désactivé : le fichier est vraiment libéré à la fermeture (utile pour les tests).
        var parametres = new SqliteConnectionStringBuilder { DataSource = Chemin, Pooling = false };
        _connexion = new SqliteConnection(parametres.ToString());
        _connexion.Open();
        Executer("PRAGMA foreign_keys = ON;");
        // Mode « WAL » : l'actualisation en arrière-plan n'empêche pas de modifier une fiche en même temps.
        Executer("PRAGMA journal_mode = WAL;");
        CreerSchema();
    }

    private void CreerSchema()
    {
        long versionActuelle;
        using (var lecture = Commande("PRAGMA user_version;"))
            versionActuelle = (long)lecture.ExecuteScalar()!;

        Executer("""
            CREATE TABLE IF NOT EXISTS ressource (
                id                  INTEGER PRIMARY KEY,
                chemin              TEXT    NOT NULL UNIQUE COLLATE NOCASE, -- chemin complet du fichier
                racine              TEXT    NOT NULL COLLATE NOCASE,        -- dossier indexé qui le contient
                chemin_relatif      TEXT    NOT NULL,
                nom                 TEXT    NOT NULL,
                extension           TEXT    NOT NULL,
                taille              INTEGER NOT NULL,                       -- en octets
                date_modification   INTEGER NOT NULL,                       -- date du fichier (ticks UTC)
                empreinte           TEXT    NOT NULL,                       -- SHA-256, pour les doublons
                date_ajout          TEXT    NOT NULL,
                date_derniere_vue   TEXT    NOT NULL,                       -- dernier scan où il était présent
                introuvable         INTEGER NOT NULL DEFAULT 0,             -- 1 si absent au dernier scan
                classement_manuel   INTEGER NOT NULL DEFAULT 0,             -- 1 si l'utilisateur a changé ses sections
                description         TEXT    NOT NULL DEFAULT '',
                source              TEXT    NOT NULL DEFAULT '',            -- site d'origine, licence…
                favori              INTEGER NOT NULL DEFAULT 0,
                version_revit       INTEGER,                                -- année de la version Revit d'origine
                version_approx      INTEGER NOT NULL DEFAULT 0,             -- 1 si déduite d'une date de compilation
                version_lue         INTEGER NOT NULL DEFAULT 0,             -- 1 une fois la version recherchée
                groupe_id           INTEGER REFERENCES ressource(id) ON DELETE SET NULL, -- image principale du matériau PBR
                role_map            TEXT,                                   -- rôle dans le matériau PBR
                nom_personnalise    TEXT                                    -- nom choisi dans ArchiThèque (le fichier garde le sien)
            );
            CREATE INDEX IF NOT EXISTS ix_ressource_empreinte ON ressource(empreinte);
            CREATE INDEX IF NOT EXISTS ix_ressource_racine    ON ressource(racine);

            -- Dossiers virtuels créés par l'utilisateur ; ils n'existent que dans la base.
            CREATE TABLE IF NOT EXISTS dossier (
                id        INTEGER PRIMARY KEY,
                section   TEXT    NOT NULL,
                parent_id INTEGER REFERENCES dossier(id),   -- NULL = directement dans la section
                nom       TEXT    NOT NULL
            );

            -- Une ressource peut apparaître dans plusieurs sections sans être dupliquée,
            -- et dans un seul dossier par section (décision 10c).
            CREATE TABLE IF NOT EXISTS ressource_section (
                ressource_id INTEGER NOT NULL REFERENCES ressource(id) ON DELETE CASCADE,
                section      TEXT    NOT NULL,
                dossier_id   INTEGER REFERENCES dossier(id) ON DELETE SET NULL, -- NULL = racine de la section
                PRIMARY KEY (ressource_id, section)
            );

            -- Tags libres (jalon J3).
            CREATE TABLE IF NOT EXISTS tag (
                id  INTEGER PRIMARY KEY,
                nom TEXT NOT NULL UNIQUE COLLATE NOCASE
            );
            CREATE TABLE IF NOT EXISTS ressource_tag (
                ressource_id INTEGER NOT NULL REFERENCES ressource(id) ON DELETE CASCADE,
                tag_id       INTEGER NOT NULL REFERENCES tag(id) ON DELETE CASCADE,
                PRIMARY KEY (ressource_id, tag_id)
            );

            -- Dossiers revérifiés à chaque ouverture (décision 2d).
            CREATE TABLE IF NOT EXISTS dossier_suivi (
                chemin TEXT PRIMARY KEY COLLATE NOCASE
            );

            -- Dossiers et sections dont la galerie n'affiche pas le contenu des sous-dossiers (clic droit).
            -- Clé : « section:identifiant du dossier » (identifiant vide pour une section).
            CREATE TABLE IF NOT EXISTS sous_dossiers_masques (
                cle TEXT PRIMARY KEY
            );
            """);

        // Mise à jour d'une base créée par une version précédente : on ajoute les nouvelles colonnes,
        // sans rien perdre des données existantes.
        if (versionActuelle == 1)
        {
            Executer("""
                ALTER TABLE ressource ADD COLUMN classement_manuel INTEGER NOT NULL DEFAULT 0;
                ALTER TABLE ressource_section ADD COLUMN dossier_id INTEGER REFERENCES dossier(id) ON DELETE SET NULL;
                """);
        }
        if (versionActuelle is 1 or 2)
        {
            Executer("""
                ALTER TABLE ressource ADD COLUMN description TEXT NOT NULL DEFAULT '';
                ALTER TABLE ressource ADD COLUMN source TEXT NOT NULL DEFAULT '';
                ALTER TABLE ressource ADD COLUMN favori INTEGER NOT NULL DEFAULT 0;
                ALTER TABLE ressource ADD COLUMN version_revit INTEGER;
                ALTER TABLE ressource ADD COLUMN version_approx INTEGER NOT NULL DEFAULT 0;
                ALTER TABLE ressource ADD COLUMN version_lue INTEGER NOT NULL DEFAULT 0;
                ALTER TABLE ressource ADD COLUMN groupe_id INTEGER REFERENCES ressource(id) ON DELETE SET NULL;
                ALTER TABLE ressource ADD COLUMN role_map TEXT;
                """);
            // Les dossiers déjà indexés deviennent des dossiers suivis.
            foreach (var racine in LireRacines())
                AjouterDossierSuivi(racine);
        }
        if (versionActuelle is >= 1 and <= 3)
            Executer("ALTER TABLE ressource ADD COLUMN nom_personnalise TEXT;");
        // Écrit seulement si nécessaire : sinon, chaque ouverture attendrait la fin d'une indexation en cours.
        if (versionActuelle != VersionSchema)
            Executer($"PRAGMA user_version = {VersionSchema};");
    }

    /// <summary>Exécute un ensemble d'opérations d'un seul bloc : tout est enregistré, ou rien.</summary>
    public void EnTransaction(Action operations)
    {
        // Déjà dans un bloc : on s'y joint simplement.
        if (_transaction is not null)
        {
            operations();
            return;
        }

        using var transaction = _connexion.BeginTransaction();
        _transaction = transaction;
        try
        {
            operations();
            transaction.Commit();
        }
        finally
        {
            _transaction = null;
        }
    }

    // Condition SQL « le fichier se trouve dans le dossier $prefixe » (prefixe = dossier + « \ »).
    // On compare le début du chemin plutôt que d'utiliser LIKE, car « _ » et « % » sont fréquents dans les noms.
    private const string DansLeDossier = "substr(chemin, 1, length($prefixe)) = $prefixe COLLATE NOCASE";

    private static string Prefixe(string dossier) => dossier + Path.DirectorySeparatorChar;

    /// <summary>
    /// Ressources déjà connues situées dans ce dossier (quelle que soit la racine sous laquelle
    /// elles ont été indexées), rangées par chemin complet.
    /// </summary>
    public Dictionary<string, RessourceConnue> ChargerRessources(string dossier)
    {
        var resultat = new Dictionary<string, RessourceConnue>(StringComparer.OrdinalIgnoreCase);
        using var commande = Commande($"SELECT id, chemin, racine, taille, date_modification, version_lue FROM ressource WHERE {DansLeDossier};");
        commande.Parameters.AddWithValue("$prefixe", Prefixe(dossier));
        using var lecteur = commande.ExecuteReader();
        while (lecteur.Read())
            resultat[lecteur.GetString(1)] = new RessourceConnue(
                lecteur.GetInt64(0), lecteur.GetString(2), lecteur.GetInt64(3), lecteur.GetInt64(4), lecteur.GetInt64(5) != 0);
        return resultat;
    }

    /// <summary>
    /// Rattache une ressource à une racine plus large (ex. on indexe « ressources » après avoir indexé
    /// « ressources\illustrator ») et recalcule ses sections d'après la nouvelle racine.
    /// Un classement fait à la main n'est jamais défait ; et les sections qui restent valables
    /// gardent leur dossier virtuel.
    /// </summary>
    public void ChangerRacine(long id, string racine, string cheminRelatif, IEnumerable<Section> sections)
    {
        using (var commande = Commande("UPDATE ressource SET racine = $racine, chemin_relatif = $relatif WHERE id = $id;"))
        {
            commande.Parameters.AddWithValue("$id", id);
            commande.Parameters.AddWithValue("$racine", racine);
            commande.Parameters.AddWithValue("$relatif", cheminRelatif);
            commande.ExecuteNonQuery();
        }

        bool manuel;
        using (var lecture = Commande("SELECT classement_manuel FROM ressource WHERE id = $id;"))
        {
            lecture.Parameters.AddWithValue("$id", id);
            manuel = (long)lecture.ExecuteScalar()! != 0;
        }
        if (manuel) return;

        var codesVoulus = sections.Select(s => s.Code()).ToHashSet();
        using (var suppression = Commande("DELETE FROM ressource_section WHERE ressource_id = $id AND section NOT IN (SELECT value FROM json_each($codes));"))
        {
            suppression.Parameters.AddWithValue("$id", id);
            suppression.Parameters.AddWithValue("$codes", System.Text.Json.JsonSerializer.Serialize(codesVoulus));
            suppression.ExecuteNonQuery();
        }
        AjouterSections(id, sections); // INSERT OR IGNORE : les sections existantes gardent leur dossier
    }

    // ---------------------------------------------------------------------------------------------
    //  Dossiers virtuels (jalon J2b). Ils n'existent que dans la base : aucun dossier réel n'est
    //  créé, renommé ou supprimé sur le disque.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Tous les dossiers virtuels, triés par nom.</summary>
    public IReadOnlyList<Dossier> ListerDossiers()
    {
        using var commande = Commande("SELECT id, section, parent_id, nom FROM dossier ORDER BY nom COLLATE NOCASE;");
        var resultat = new List<Dossier>();
        using var lecteur = commande.ExecuteReader();
        while (lecteur.Read())
            resultat.Add(new Dossier(lecteur.GetInt64(0), SectionExtensions.DepuisCode(lecteur.GetString(1)),
                lecteur.IsDBNull(2) ? null : lecteur.GetInt64(2), lecteur.GetString(3)));
        return resultat;
    }

    /// <summary>Crée un dossier dans une section (à sa racine si <paramref name="parentId"/> est <c>null</c>).</summary>
    public long CreerDossier(Section section, long? parentId, string nom)
    {
        nom = VerifierNom(section, parentId, nom, null);
        using var commande = Commande("INSERT INTO dossier (section, parent_id, nom) VALUES ($section, $parent, $nom) RETURNING id;");
        commande.Parameters.AddWithValue("$section", section.Code());
        commande.Parameters.AddWithValue("$parent", (object?)parentId ?? DBNull.Value);
        commande.Parameters.AddWithValue("$nom", nom);
        return (long)commande.ExecuteScalar()!;
    }

    /// <summary>Renomme un dossier.</summary>
    public void RenommerDossier(long id, string nom)
    {
        var dossier = LireDossier(id);
        nom = VerifierNom(dossier.Section, dossier.ParentId, nom, id);
        using var commande = Commande("UPDATE dossier SET nom = $nom WHERE id = $id;");
        commande.Parameters.AddWithValue("$id", id);
        commande.Parameters.AddWithValue("$nom", nom);
        commande.ExecuteNonQuery();
    }

    /// <summary>
    /// Supprime un dossier. Son contenu (éléments et sous-dossiers) remonte dans le dossier parent
    /// (décision J2b-2) : rien n'est perdu. Un sous-dossier dont le nom existe déjà dans le parent
    /// reçoit un suffixe « (2) », « (3) »…
    /// </summary>
    public void SupprimerDossier(long id)
    {
        var dossier = LireDossier(id);
        EnTransaction(() =>
        {
            foreach (var enfant in ListerDossiers().Where(d => d.ParentId == id))
            {
                var nom = enfant.Nom;
                for (int n = 2; !NomDisponible(dossier.Section, dossier.ParentId, nom, enfant.Id); n++)
                    nom = $"{enfant.Nom} ({n})";
                using var deplacement = Commande("UPDATE dossier SET parent_id = $parent, nom = $nom WHERE id = $id;");
                deplacement.Parameters.AddWithValue("$id", enfant.Id);
                deplacement.Parameters.AddWithValue("$parent", (object?)dossier.ParentId ?? DBNull.Value);
                deplacement.Parameters.AddWithValue("$nom", nom);
                deplacement.ExecuteNonQuery();
            }

            using (var elements = Commande("UPDATE ressource_section SET dossier_id = $parent WHERE dossier_id = $id;"))
            {
                elements.Parameters.AddWithValue("$id", id);
                elements.Parameters.AddWithValue("$parent", (object?)dossier.ParentId ?? DBNull.Value);
                elements.ExecuteNonQuery();
            }

            using var suppression = Commande("DELETE FROM dossier WHERE id = $id;");
            suppression.Parameters.AddWithValue("$id", id);
            suppression.ExecuteNonQuery();
        });
    }

    /// <summary>Range des ressources dans un dossier de la même section (<c>null</c> = racine de la section).</summary>
    public void ClasserDansDossier(IEnumerable<long> ressources, Section section, long? dossierId)
    {
        EnTransaction(() =>
        {
            foreach (var id in ressources)
            {
                using var commande = Commande("UPDATE ressource_section SET dossier_id = $dossier WHERE ressource_id = $id AND section = $section;");
                commande.Parameters.AddWithValue("$id", id);
                commande.Parameters.AddWithValue("$section", section.Code());
                commande.Parameters.AddWithValue("$dossier", (object?)dossierId ?? DBNull.Value);
                commande.ExecuteNonQuery();
            }
        });
    }

    /// <summary>
    /// « Déplacer ici » : retire les ressources de la section source et les place dans la section cible.
    /// Le classement devient manuel : une nouvelle indexation ne le défera pas.
    /// </summary>
    public void DeplacerVersSection(IEnumerable<long> ressources, Section source, Section cible, long? dossierId)
    {
        EnTransaction(() =>
        {
            foreach (var id in ressources)
            {
                AjouterOuRanger(id, cible, dossierId);
                if (source != cible)
                {
                    using var retrait = Commande("DELETE FROM ressource_section WHERE ressource_id = $id AND section = $section;");
                    retrait.Parameters.AddWithValue("$id", id);
                    retrait.Parameters.AddWithValue("$section", source.Code());
                    retrait.ExecuteNonQuery();
                }
                MarquerManuel(id);
            }
        });
    }

    /// <summary>
    /// « Ajouter aussi ici » : la ressource apparaît en plus dans la section cible, sans être dupliquée.
    /// Le classement devient manuel.
    /// </summary>
    public void AjouterASection(IEnumerable<long> ressources, Section cible, long? dossierId)
    {
        EnTransaction(() =>
        {
            foreach (var id in ressources)
            {
                AjouterOuRanger(id, cible, dossierId);
                MarquerManuel(id);
            }
        });
    }

    /// <summary>
    /// « Retirer de … » : la ressource quitte cette section mais reste dans les autres ; le fichier n'est
    /// pas touché. Si c'était sa seule section, elle va dans « À classer » pour rester visible.
    /// Le classement devient manuel : une nouvelle indexation ne la remettra pas.
    /// </summary>
    public void RetirerDeSection(IEnumerable<long> ressources, Section section)
    {
        EnTransaction(() =>
        {
            foreach (var id in ressources)
            {
                using (var retrait = Commande("DELETE FROM ressource_section WHERE ressource_id = $id AND section = $section;"))
                {
                    retrait.Parameters.AddWithValue("$id", id);
                    retrait.Parameters.AddWithValue("$section", section.Code());
                    retrait.ExecuteNonQuery();
                }
                using (var reste = Commande("SELECT count(*) FROM ressource_section WHERE ressource_id = $id;"))
                {
                    reste.Parameters.AddWithValue("$id", id);
                    if ((long)reste.ExecuteScalar()! == 0)
                        AjouterOuRanger(id, Section.AClasser, null);
                }
                MarquerManuel(id);
            }
        });
    }

    private void AjouterOuRanger(long id, Section section, long? dossierId)
    {
        using var commande = Commande("""
            INSERT INTO ressource_section (ressource_id, section, dossier_id) VALUES ($id, $section, $dossier)
            ON CONFLICT (ressource_id, section) DO UPDATE SET dossier_id = excluded.dossier_id;
            """);
        commande.Parameters.AddWithValue("$id", id);
        commande.Parameters.AddWithValue("$section", section.Code());
        commande.Parameters.AddWithValue("$dossier", (object?)dossierId ?? DBNull.Value);
        commande.ExecuteNonQuery();
    }

    private void MarquerManuel(long id)
    {
        using var commande = Commande("UPDATE ressource SET classement_manuel = 1 WHERE id = $id;");
        commande.Parameters.AddWithValue("$id", id);
        commande.ExecuteNonQuery();
    }

    private Dossier LireDossier(long id) =>
        ListerDossiers().FirstOrDefault(d => d.Id == id)
        ?? throw new ArgumentException(Textes.T("Erreur.DossierIntrouvable"));

    /// <summary>Vérifie qu'un nom est valable et libre parmi les dossiers voisins ; renvoie le nom nettoyé.</summary>
    private string VerifierNom(Section section, long? parentId, string nom, long? exclure)
    {
        nom = nom.Trim();
        if (nom.Length == 0)
            throw new ArgumentException(Textes.T("Erreur.NomVide"));
        if (!NomDisponible(section, parentId, nom, exclure))
            throw new ArgumentException(Textes.T("Erreur.NomPris", nom));
        return nom;
    }

    private bool NomDisponible(Section section, long? parentId, string nom, long? exclure)
    {
        using var commande = Commande("""
            SELECT COUNT(*) FROM dossier
            WHERE section = $section AND parent_id IS $parent AND nom = $nom COLLATE NOCASE AND id IS NOT $exclure;
            """);
        commande.Parameters.AddWithValue("$section", section.Code());
        commande.Parameters.AddWithValue("$parent", (object?)parentId ?? DBNull.Value);
        commande.Parameters.AddWithValue("$nom", nom);
        commande.Parameters.AddWithValue("$exclure", (object?)exclure ?? DBNull.Value);
        return (long)commande.ExecuteScalar()! == 0;
    }

    private void AjouterSections(long id, IEnumerable<Section> sections)
    {
        foreach (var section in sections)
        {
            using var ajout = Commande("INSERT OR IGNORE INTO ressource_section (ressource_id, section) VALUES ($id, $section);");
            ajout.Parameters.AddWithValue("$id", id);
            ajout.Parameters.AddWithValue("$section", section.Code());
            ajout.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// Retire une ressource de la base (après l'envoi de son fichier à la Corbeille), avec ses classements
    /// et ses tags ; pour un matériau PBR, ses maps secondaires sont retirées aussi.
    /// </summary>
    public void SupprimerRessource(long id)
    {
        EnTransaction(() =>
        {
            using var commande = Commande("DELETE FROM ressource WHERE id = $id OR groupe_id = $id;");
            commande.Parameters.AddWithValue("$id", id);
            commande.ExecuteNonQuery();
            Executer("DELETE FROM tag WHERE id NOT IN (SELECT tag_id FROM ressource_tag);");
        });
    }

    /// <summary>Ajoute une nouvelle ressource et ses sections.</summary>
    public long Inserer(string racine, string chemin, string cheminRelatif, long taille,
        long dateModificationTicks, string empreinte, IEnumerable<Section> sections, string maintenant)
    {
        using var commande = Commande("""
            INSERT INTO ressource (chemin, racine, chemin_relatif, nom, extension, taille,
                                   date_modification, empreinte, date_ajout, date_derniere_vue)
            VALUES ($chemin, $racine, $relatif, $nom, $ext, $taille, $date, $empreinte, $maintenant, $maintenant)
            RETURNING id;
            """);
        commande.Parameters.AddWithValue("$chemin", chemin);
        commande.Parameters.AddWithValue("$racine", racine);
        commande.Parameters.AddWithValue("$relatif", cheminRelatif);
        commande.Parameters.AddWithValue("$nom", Path.GetFileNameWithoutExtension(chemin));
        commande.Parameters.AddWithValue("$ext", Path.GetExtension(chemin).ToLowerInvariant());
        commande.Parameters.AddWithValue("$taille", taille);
        commande.Parameters.AddWithValue("$date", dateModificationTicks);
        commande.Parameters.AddWithValue("$empreinte", empreinte);
        commande.Parameters.AddWithValue("$maintenant", maintenant);
        var id = (long)commande.ExecuteScalar()!;
        AjouterSections(id, sections);
        return id;
    }

    /// <summary>
    /// Met à jour un fichier modifié depuis le dernier scan. Les sections ne sont PAS touchées,
    /// pour conserver les classements faits à la main.
    /// </summary>
    public void MettreAJour(long id, long taille, long dateModificationTicks, string empreinte, string maintenant)
    {
        using var commande = Commande("""
            UPDATE ressource
            SET taille = $taille, date_modification = $date, empreinte = $empreinte,
                date_derniere_vue = $maintenant, introuvable = 0, version_lue = 0
            WHERE id = $id;
            """);
        commande.Parameters.AddWithValue("$id", id);
        commande.Parameters.AddWithValue("$taille", taille);
        commande.Parameters.AddWithValue("$date", dateModificationTicks);
        commande.Parameters.AddWithValue("$empreinte", empreinte);
        commande.Parameters.AddWithValue("$maintenant", maintenant);
        commande.ExecuteNonQuery();
    }

    /// <summary>Note qu'un fichier inchangé a bien été vu lors de ce scan.</summary>
    public void MarquerVue(long id, string maintenant)
    {
        using var commande = Commande("UPDATE ressource SET date_derniere_vue = $maintenant, introuvable = 0 WHERE id = $id;");
        commande.Parameters.AddWithValue("$id", id);
        commande.Parameters.AddWithValue("$maintenant", maintenant);
        commande.ExecuteNonQuery();
    }

    /// <summary>
    /// Marque « introuvables » les ressources du dossier qui n'ont pas été vues lors de ce scan
    /// (fichier déplacé, renommé ou supprimé à la main). Elles restent en base, avec leurs métadonnées.
    /// </summary>
    public IReadOnlyList<string> MarquerIntrouvables(string dossier, string maintenant)
    {
        using var commande = Commande($"""
            UPDATE ressource SET introuvable = 1
            WHERE {DansLeDossier} AND date_derniere_vue <> $maintenant
            RETURNING chemin_relatif;
            """);
        commande.Parameters.AddWithValue("$prefixe", Prefixe(dossier));
        commande.Parameters.AddWithValue("$maintenant", maintenant);
        var resultat = new List<string>();
        using var lecteur = commande.ExecuteReader();
        while (lecteur.Read())
            resultat.Add(lecteur.GetString(0));
        resultat.Sort(StringComparer.CurrentCultureIgnoreCase);
        return resultat;
    }

    /// <summary>Nombre de ressources présentes par section, pour un dossier.</summary>
    public IReadOnlyDictionary<Section, int> CompterParSection(string dossier)
    {
        using var commande = Commande($"""
            SELECT s.section, COUNT(*)
            FROM ressource_section s JOIN ressource r ON r.id = s.ressource_id
            WHERE {DansLeDossier.Replace("chemin", "r.chemin")} AND r.introuvable = 0
            GROUP BY s.section;
            """);
        commande.Parameters.AddWithValue("$prefixe", Prefixe(dossier));
        var resultat = new Dictionary<Section, int>();
        using var lecteur = commande.ExecuteReader();
        while (lecteur.Read())
            resultat[SectionExtensions.DepuisCode(lecteur.GetString(0))] = lecteur.GetInt32(1);
        return resultat;
    }

    /// <summary>
    /// Toutes les ressources de la base, avec leurs sections, métadonnées, tags et maps PBR, triées par nom.
    /// </summary>
    public IReadOnlyList<RessourceResume> ListerRessources()
    {
        var tags = LireTagsParRessource();

        using var commande = Commande("""
            SELECT r.id, r.chemin, r.chemin_relatif, r.nom, r.extension, r.taille, r.empreinte,
                   r.introuvable, group_concat(s.section || ':' || ifnull(s.dossier_id, '')),
                   r.description, r.source, r.favori, r.version_revit, r.version_approx, r.date_ajout,
                   r.groupe_id, r.role_map, r.nom_personnalise
            FROM ressource r LEFT JOIN ressource_section s ON s.ressource_id = r.id
            GROUP BY r.id
            ORDER BY r.nom COLLATE NOCASE;
            """);
        var lignes = new List<(RessourceResume Ressource, long? GroupeId, RoleMap? Role)>();
        using (var lecteur = commande.ExecuteReader())
        {
            while (lecteur.Read())
            {
                // Format lu : « revit:12,autocad: » → Revit dans le dossier 12, AutoCAD à la racine.
                var dossiers = new Dictionary<Section, long?>();
                var liste = lecteur.IsDBNull(8) ? "" : lecteur.GetString(8);
                foreach (var paire in liste.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    var morceaux = paire.Split(':');
                    dossiers[SectionExtensions.DepuisCode(morceaux[0])] =
                        morceaux.Length > 1 && long.TryParse(morceaux[1], out var dossierId) ? dossierId : null;
                }
                var id = lecteur.GetInt64(0);
                var ressource = new RessourceResume(
                    id, lecteur.GetString(1), lecteur.GetString(2), lecteur.GetString(3),
                    lecteur.GetString(4), lecteur.GetInt64(5), lecteur.GetString(6), lecteur.GetInt64(7) != 0, dossiers)
                {
                    Description = lecteur.GetString(9),
                    Source = lecteur.GetString(10),
                    Favori = lecteur.GetInt64(11) != 0,
                    VersionRevit = lecteur.IsDBNull(12) ? null : new VersionRevit(lecteur.GetInt32(12), lecteur.GetInt64(13) != 0),
                    DateAjout = DateTime.TryParse(lecteur.GetString(14), CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind, out var dateAjout) ? dateAjout : DateTime.MinValue,
                    Tags = tags.GetValueOrDefault(id) ?? [],
                    NomPersonnalise = lecteur.IsDBNull(17) ? null : lecteur.GetString(17),
                };
                lignes.Add((ressource,
                    lecteur.IsDBNull(15) ? null : lecteur.GetInt64(15),
                    lecteur.IsDBNull(16) ? null : Enum.Parse<RoleMap>(lecteur.GetString(16))));
            }
        }

        // Matériaux PBR : l'image principale reçoit la liste de ses maps ; les autres sont marquées secondaires.
        var membresParGroupe = lignes.Where(l => l.GroupeId is not null && l.Role is not null)
            .GroupBy(l => l.GroupeId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(l => l.Role).ToList());

        return lignes.Select(l =>
        {
            if (l.GroupeId is not { } groupe || !membresParGroupe.TryGetValue(groupe, out var membres))
                return l.Ressource;
            if (groupe != l.Ressource.Id)
                return l.Ressource with { EstMapSecondaire = true };
            return l.Ressource with
            {
                Maps = membres.Select(m => new MapPbr(m.Role!.Value, Path.GetFileName(m.Ressource.Chemin), m.Ressource.Chemin)).ToList(),
                NomMateriau = RegroupementPbr.Analyser(l.Ressource.Nom)?.Base ?? l.Ressource.Nom,
            };
        }).ToList();
    }

    // ---------------------------------------------------------------------------------------------
    //  Métadonnées (jalon J3) : description, source / licence, favoris, tags.
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Change le nom affiché d'une ressource, dans la base seulement : le fichier garde son nom.
    /// Un nom vide rétablit le nom du fichier.
    /// </summary>
    public void DefinirNomPersonnalise(long id, string? nom)
    {
        using var commande = Commande("UPDATE ressource SET nom_personnalise = $nom WHERE id = $id;");
        commande.Parameters.AddWithValue("$id", id);
        commande.Parameters.AddWithValue("$nom", string.IsNullOrWhiteSpace(nom) ? DBNull.Value : (object)nom.Trim());
        commande.ExecuteNonQuery();
    }

    /// <summary>Change la description d'une ressource.</summary>
    public void DefinirDescription(long id, string description)
    {
        using var commande = Commande("UPDATE ressource SET description = $texte WHERE id = $id;");
        commande.Parameters.AddWithValue("$id", id);
        commande.Parameters.AddWithValue("$texte", description.Trim());
        commande.ExecuteNonQuery();
    }

    /// <summary>Change la source / licence de plusieurs ressources à la fois.</summary>
    public void DefinirSource(IEnumerable<long> ressources, string source)
    {
        EnTransaction(() =>
        {
            foreach (var id in ressources)
            {
                using var commande = Commande("UPDATE ressource SET source = $texte WHERE id = $id;");
                commande.Parameters.AddWithValue("$id", id);
                commande.Parameters.AddWithValue("$texte", source.Trim());
                commande.ExecuteNonQuery();
            }
        });
    }

    /// <summary>Ajoute ou retire des favoris.</summary>
    public void DefinirFavori(IEnumerable<long> ressources, bool favori)
    {
        EnTransaction(() =>
        {
            foreach (var id in ressources)
            {
                using var commande = Commande("UPDATE ressource SET favori = $favori WHERE id = $id;");
                commande.Parameters.AddWithValue("$id", id);
                commande.Parameters.AddWithValue("$favori", favori ? 1 : 0);
                commande.ExecuteNonQuery();
            }
        });
    }

    /// <summary>Ajoute un tag à plusieurs ressources (le tag est créé s'il n'existe pas encore).</summary>
    public void AjouterTag(IEnumerable<long> ressources, string nom)
    {
        nom = nom.Trim();
        if (nom.Length == 0) return;
        EnTransaction(() =>
        {
            long tagId;
            using (var creation = Commande("""
                INSERT INTO tag (nom) VALUES ($nom) ON CONFLICT (nom) DO UPDATE SET nom = nom RETURNING id;
                """))
            {
                creation.Parameters.AddWithValue("$nom", nom);
                tagId = (long)creation.ExecuteScalar()!;
            }
            foreach (var id in ressources)
            {
                using var lien = Commande("INSERT OR IGNORE INTO ressource_tag (ressource_id, tag_id) VALUES ($id, $tag);");
                lien.Parameters.AddWithValue("$id", id);
                lien.Parameters.AddWithValue("$tag", tagId);
                lien.ExecuteNonQuery();
            }
        });
    }

    /// <summary>Retire un tag de plusieurs ressources ; un tag qui n'est plus utilisé disparaît.</summary>
    public void RetirerTag(IEnumerable<long> ressources, string nom)
    {
        EnTransaction(() =>
        {
            foreach (var id in ressources)
            {
                using var retrait = Commande("""
                    DELETE FROM ressource_tag
                    WHERE ressource_id = $id AND tag_id = (SELECT id FROM tag WHERE nom = $nom);
                    """);
                retrait.Parameters.AddWithValue("$id", id);
                retrait.Parameters.AddWithValue("$nom", nom);
                retrait.ExecuteNonQuery();
            }
            Executer("DELETE FROM tag WHERE id NOT IN (SELECT tag_id FROM ressource_tag);");
        });
    }

    /// <summary>Tous les tags existants, triés par nom (pour les suggestions de saisie).</summary>
    public IReadOnlyList<string> ListerTags()
    {
        using var commande = Commande("SELECT nom FROM tag ORDER BY nom COLLATE NOCASE;");
        var resultat = new List<string>();
        using var lecteur = commande.ExecuteReader();
        while (lecteur.Read())
            resultat.Add(lecteur.GetString(0));
        return resultat;
    }

    private Dictionary<long, List<string>> LireTagsParRessource()
    {
        using var commande = Commande("""
            SELECT rt.ressource_id, t.nom FROM ressource_tag rt JOIN tag t ON t.id = rt.tag_id
            ORDER BY t.nom COLLATE NOCASE;
            """);
        var resultat = new Dictionary<long, List<string>>();
        using var lecteur = commande.ExecuteReader();
        while (lecteur.Read())
        {
            var id = lecteur.GetInt64(0);
            if (!resultat.TryGetValue(id, out var liste))
                resultat[id] = liste = [];
            liste.Add(lecteur.GetString(1));
        }
        return resultat;
    }

    // ---------------------------------------------------------------------------------------------
    //  Version Revit et matériaux PBR (renseignés par l'indexation).
    // ---------------------------------------------------------------------------------------------

    /// <summary>Enregistre la version Revit d'origine (ou son absence) d'une ressource.</summary>
    public void DefinirVersionRevit(long id, VersionRevit? version)
    {
        using var commande = Commande("""
            UPDATE ressource SET version_revit = $annee, version_approx = $approx, version_lue = 1 WHERE id = $id;
            """);
        commande.Parameters.AddWithValue("$id", id);
        commande.Parameters.AddWithValue("$annee", (object?)version?.Annee ?? DBNull.Value);
        commande.Parameters.AddWithValue("$approx", version?.Approximative == true ? 1 : 0);
        commande.ExecuteNonQuery();
    }

    /// <summary>
    /// Recalcule les matériaux PBR pour toutes les images situées dans un dossier.
    /// Renvoie le nombre de matériaux trouvés ; <paramref name="modifie"/> indique si quelque chose a changé.
    /// </summary>
    public int MettreAJourGroupesPbr(string dossier, out bool modifie)
    {
        var images = new List<(long Id, string Chemin)>();
        var avant = new HashSet<(long, long?, string?)>();
        using (var lecture = Commande($"SELECT id, chemin, groupe_id, role_map, introuvable FROM ressource WHERE {DansLeDossier};"))
        {
            lecture.Parameters.AddWithValue("$prefixe", Prefixe(dossier));
            using var lecteur = lecture.ExecuteReader();
            while (lecteur.Read())
            {
                var id = lecteur.GetInt64(0);
                if (lecteur.GetInt64(4) == 0)
                    images.Add((id, lecteur.GetString(1)));
                if (!lecteur.IsDBNull(2))
                    avant.Add((id, lecteur.GetInt64(2), lecteur.GetString(3)));
            }
        }

        var groupes = RegroupementPbr.Grouper(images);
        var apres = groupes.SelectMany(g => g.Membres.Select(m => (m.Id, (long?)g.PrincipalId, (string?)m.Role.ToString()))).ToHashSet();
        modifie = !avant.SetEquals(apres);
        if (!modifie) return groupes.Count;
        EnTransaction(() =>
        {
            using (var remiseAZero = Commande($"UPDATE ressource SET groupe_id = NULL, role_map = NULL WHERE {DansLeDossier};"))
            {
                remiseAZero.Parameters.AddWithValue("$prefixe", Prefixe(dossier));
                remiseAZero.ExecuteNonQuery();
            }
            foreach (var groupe in groupes)
            {
                foreach (var (id, role) in groupe.Membres)
                {
                    using var commande = Commande("UPDATE ressource SET groupe_id = $groupe, role_map = $role WHERE id = $id;");
                    commande.Parameters.AddWithValue("$id", id);
                    commande.Parameters.AddWithValue("$groupe", groupe.PrincipalId);
                    commande.Parameters.AddWithValue("$role", role.ToString());
                    commande.ExecuteNonQuery();
                }
            }
        });
        return groupes.Count;
    }

    // ---------------------------------------------------------------------------------------------
    //  Affichage du contenu des sous-dossiers, réglé dossier par dossier (clic droit dans l'arbre).
    // ---------------------------------------------------------------------------------------------

    /// <summary>Clés des dossiers et sections qui n'affichent pas le contenu de leurs sous-dossiers.</summary>
    public IReadOnlySet<string> ListerSousDossiersMasques()
    {
        using var commande = Commande("SELECT cle FROM sous_dossiers_masques;");
        var resultat = new HashSet<string>();
        using var lecteur = commande.ExecuteReader();
        while (lecteur.Read())
            resultat.Add(lecteur.GetString(0));
        return resultat;
    }

    /// <summary>Masque (ou affiche de nouveau) le contenu des sous-dossiers pour un dossier ou une section.</summary>
    public void DefinirSousDossiersMasques(string cle, bool masques)
    {
        using var commande = Commande(masques
            ? "INSERT OR IGNORE INTO sous_dossiers_masques (cle) VALUES ($cle);"
            : "DELETE FROM sous_dossiers_masques WHERE cle = $cle;");
        commande.Parameters.AddWithValue("$cle", cle);
        commande.ExecuteNonQuery();
    }

    // ---------------------------------------------------------------------------------------------
    //  Dossiers suivis : revérifiés à chaque ouverture d'ArchiThèque (décision 2d).
    // ---------------------------------------------------------------------------------------------

    /// <summary>Dossiers suivis, triés par chemin.</summary>
    public IReadOnlyList<string> ListerDossiersSuivis()
    {
        using var commande = Commande("SELECT chemin FROM dossier_suivi ORDER BY chemin COLLATE NOCASE;");
        var resultat = new List<string>();
        using var lecteur = commande.ExecuteReader();
        while (lecteur.Read())
            resultat.Add(lecteur.GetString(0));
        return resultat;
    }

    /// <summary>
    /// Ajoute un dossier suivi. S'il est déjà couvert par un dossier suivi plus large, rien ne change ;
    /// s'il est plus large que des dossiers déjà suivis, il les remplace.
    /// </summary>
    public void AjouterDossierSuivi(string dossier)
    {
        dossier = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dossier));
        var existants = ListerDossiersSuivis();
        if (existants.Any(e => string.Equals(e, dossier, StringComparison.OrdinalIgnoreCase)
                               || dossier.StartsWith(e + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            return;

        EnTransaction(() =>
        {
            foreach (var plusEtroit in existants.Where(e => e.StartsWith(dossier + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                RetirerDossierSuivi(plusEtroit);
            using var ajout = Commande("INSERT OR IGNORE INTO dossier_suivi (chemin) VALUES ($chemin);");
            ajout.Parameters.AddWithValue("$chemin", dossier);
            ajout.ExecuteNonQuery();
        });
    }

    /// <summary>Arrête de suivre un dossier (ses éléments restent dans la galerie).</summary>
    public void RetirerDossierSuivi(string dossier)
    {
        using var commande = Commande("DELETE FROM dossier_suivi WHERE chemin = $chemin;");
        commande.Parameters.AddWithValue("$chemin", dossier);
        commande.ExecuteNonQuery();
    }

    private IReadOnlyList<string> LireRacines()
    {
        using var commande = Commande("SELECT DISTINCT racine FROM ressource;");
        var resultat = new List<string>();
        using var lecteur = commande.ExecuteReader();
        while (lecteur.Read())
            resultat.Add(lecteur.GetString(0));
        return resultat;
    }

    /// <summary>Groupes de fichiers présents au contenu identique, dans toute la base.</summary>
    public IReadOnlyList<GroupeDoublons> Doublons()
    {
        using var commande = Commande("""
            SELECT empreinte, taille, chemin FROM ressource
            WHERE introuvable = 0 AND empreinte IN (
                SELECT empreinte FROM ressource WHERE introuvable = 0
                GROUP BY empreinte HAVING COUNT(*) > 1)
            ORDER BY taille DESC, empreinte, chemin;
            """);
        var groupes = new List<GroupeDoublons>();
        using var lecteur = commande.ExecuteReader();
        string? empreinteCourante = null;
        List<string>? chemins = null;
        while (lecteur.Read())
        {
            var empreinte = lecteur.GetString(0);
            if (empreinte != empreinteCourante)
            {
                chemins = [];
                groupes.Add(new GroupeDoublons(empreinte, lecteur.GetInt64(1), chemins));
                empreinteCourante = empreinte;
            }
            chemins!.Add(lecteur.GetString(2));
        }
        return groupes;
    }

    /// <summary>
    /// Doublons : l'utilisateur garde un fichier, les autres sont partis à la Corbeille. On reporte sur celui
    /// gardé ce qui avait été mis sur les autres (sections et dossiers, favori, tags, description, source),
    /// puis les autres sont retirés de la base. Tout est fait d'un bloc.
    /// </summary>
    public void FusionnerDoublons(RessourceResume garde, IReadOnlyList<RessourceResume> autres)
    {
        EnTransaction(() =>
        {
            var sections = garde.Dossiers.Keys.ToHashSet();
            var description = garde.Description;
            var source = garde.Source;
            var favori = garde.Favori;
            foreach (var autre in autres)
            {
                foreach (var (section, dossierId) in autre.Dossiers)
                    if (sections.Add(section))
                    {
                        AjouterOuRanger(garde.Id, section, dossierId);
                        MarquerManuel(garde.Id);
                    }
                if (autre.Favori && !favori)
                {
                    DefinirFavori([garde.Id], true);
                    favori = true;
                }
                foreach (var tag in autre.Tags)
                    AjouterTag([garde.Id], tag);
                if (description.Length == 0 && autre.Description.Length > 0)
                    DefinirDescription(garde.Id, description = autre.Description);
                if (source.Length == 0 && autre.Source.Length > 0)
                    DefinirSource([garde.Id], source = autre.Source);
                SupprimerRessource(autre.Id);
            }

            // Rangé maintenant dans un vrai logiciel : il n'a plus à rester « À classer ».
            if (sections.Contains(Section.AClasser) && sections.Count > 1)
                RetirerDeSection([garde.Id], Section.AClasser);
        });
    }

    private SqliteCommand Commande(string sql)
    {
        var commande = _connexion.CreateCommand();
        commande.CommandText = sql;
        commande.Transaction = _transaction;
        return commande;
    }

    private void Executer(string sql)
    {
        using var commande = Commande(sql);
        commande.ExecuteNonQuery();
    }

    public void Dispose() => _connexion.Dispose();
}
