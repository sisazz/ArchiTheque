using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace ArchiTheque.Core;

/// <summary>
/// Sauvegarde et restauration d'ArchiThèque dans un seul fichier .zip : la base (classement, dossiers
/// virtuels, favoris, tags, noms…) et les réglages (dont les sites ajoutés). Vos fichiers de ressources ne
/// sont pas dedans, ni les mots de passe (ils restent dans le coffre de Windows).
/// La restauration se fait au démarrage suivant : rien n'est remplacé pendant que le logiciel tourne.
/// </summary>
public static class Sauvegarde
{
    private const string NomBase = "architheque.db";
    private const string NomParametres = "parametres.json";

    /// <summary>Fichier déposé par « Restaurer… », appliqué au prochain démarrage.</summary>
    public const string NomRestaurationEnAttente = "restauration-en-attente.zip";

    /// <summary>Crée le .zip de sauvegarde (le remplace s'il existe).</summary>
    public static void Creer(string cheminZip, string dossierDonnees)
    {
        var temporaire = Path.Combine(Path.GetTempPath(), "architheque-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            // Copie cohérente de la base, même si elle est ouverte (mécanisme de sauvegarde de SQLite).
            var baseActuelle = Path.Combine(dossierDonnees, NomBase);
            if (File.Exists(baseActuelle))
            {
                using var source = new SqliteConnection($"Data Source={baseActuelle};Mode=ReadOnly;Pooling=False");
                using var copie = new SqliteConnection($"Data Source={temporaire};Pooling=False");
                source.Open();
                copie.Open();
                source.BackupDatabase(copie);
            }

            if (File.Exists(cheminZip)) File.Delete(cheminZip);
            using var zip = ZipFile.Open(cheminZip, ZipArchiveMode.Create);
            if (File.Exists(temporaire))
                zip.CreateEntryFromFile(temporaire, NomBase);
            var parametres = Path.Combine(dossierDonnees, NomParametres);
            if (File.Exists(parametres))
                zip.CreateEntryFromFile(parametres, NomParametres);
        }
        finally
        {
            if (File.Exists(temporaire)) File.Delete(temporaire);
        }
    }

    /// <summary>
    /// Vérifie que le .zip est bien une sauvegarde d'ArchiThèque (il contient une base SQLite).
    /// Renvoie null si c'est le cas, sinon la clé du message d'erreur.
    /// </summary>
    public static string? Verifier(string cheminZip)
    {
        try
        {
            using var zip = ZipFile.OpenRead(cheminZip);
            var entree = zip.GetEntry(NomBase);
            if (entree is null) return "Sauvegarde.PasUneSauvegarde";
            using var flux = entree.Open();
            var entete = new byte[16];
            var lus = flux.ReadAtLeast(entete, entete.Length, throwOnEndOfStream: false);
            return lus == 16 && System.Text.Encoding.ASCII.GetString(entete, 0, 15) == "SQLite format 3"
                ? null : "Sauvegarde.PasUneSauvegarde";
        }
        catch (Exception erreur) when (erreur is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return "Sauvegarde.PasUneSauvegarde";
        }
    }

    /// <summary>Prépare la restauration : le .zip est copié, il sera appliqué au prochain démarrage.</summary>
    public static void PreparerRestauration(string cheminZip, string dossierDonnees)
    {
        Directory.CreateDirectory(dossierDonnees);
        File.Copy(cheminZip, Path.Combine(dossierDonnees, NomRestaurationEnAttente), overwrite: true);
    }

    /// <summary>
    /// Au démarrage : s'il y a une restauration en attente, la base et les réglages actuels sont d'abord
    /// sauvegardés dans « sauvegardes\avant-restauration-….zip » (rien n'est perdu), puis remplacés par ceux du .zip.
    /// Renvoie vrai si une restauration a été faite.
    /// </summary>
    /// <remarks>
    /// Les fichiers du .zip sont d'abord extraits à côté et contrôlés ; les fichiers en service ne sont remplacés
    /// qu'ensuite, d'un coup. Si le .zip est abîmé, une erreur est levée et rien n'a changé.
    /// </remarks>
    public static bool AppliquerRestaurationEnAttente(string dossierDonnees)
    {
        var enAttente = Path.Combine(dossierDonnees, NomRestaurationEnAttente);
        if (!File.Exists(enAttente)) return false;
        var travail = Path.Combine(dossierDonnees, "restauration-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            if (Verifier(enAttente) is { } cle) throw new InvalidDataException(Textes.T(cle));

            Directory.CreateDirectory(travail);
            using (var zip = ZipFile.OpenRead(enAttente))
            {
                foreach (var nom in new[] { NomBase, NomParametres })
                {
                    if (zip.GetEntry(nom) is not { } entree) continue;
                    if (entree.Length > ExtractionZip.TailleMax) throw new InvalidDataException(Textes.T("Zip.TropGros"));
                    entree.ExtractToFile(Path.Combine(travail, nom));
                }
            }
            ControlerBase(Path.Combine(travail, NomBase));

            // Copie de sécurité de l'état actuel, sous la même forme qu'une sauvegarde (restaurable de la même façon).
            var securite = Path.Combine(dossierDonnees, "sauvegardes");
            Directory.CreateDirectory(securite);
            var nomSecurite = Path.Combine(securite, "avant-restauration-" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
            var baseActuelle = Path.Combine(dossierDonnees, NomBase);
            try
            {
                Creer(nomSecurite + ".zip", dossierDonnees);
            }
            catch (SqliteException)
            {
                // Base actuelle abîmée (c'est peut-être pour cela qu'on restaure) : copie telle quelle.
                foreach (var suffixe in new[] { "", "-wal" })
                    if (File.Exists(baseActuelle + suffixe))
                        File.Copy(baseActuelle + suffixe, nomSecurite + ".db" + suffixe);
            }

            // Le journal de l'ancienne base (mode WAL) ne correspond plus à la base restaurée : il est retiré.
            SqliteConnection.ClearAllPools();
            foreach (var annexe in new[] { NomBase + "-wal", NomBase + "-shm", NomBase + "-journal" })
            {
                var chemin = Path.Combine(dossierDonnees, annexe);
                if (File.Exists(chemin)) File.Delete(chemin);
            }

            foreach (var nom in new[] { NomBase, NomParametres })
                if (File.Exists(Path.Combine(travail, nom)))
                    File.Move(Path.Combine(travail, nom), Path.Combine(dossierDonnees, nom), overwrite: true);
            return true;
        }
        finally
        {
            File.Delete(enAttente);
            if (Directory.Exists(travail)) Directory.Delete(travail, recursive: true);
        }
    }

    /// <summary>Vérifie que la base extraite est saine et ne vient pas d'une version plus récente d'ArchiThèque.</summary>
    private static void ControlerBase(string chemin)
    {
        try
        {
            using var connexion = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = chemin, Pooling = false }.ToString());
            connexion.Open();
            using var commande = connexion.CreateCommand();
            commande.CommandText = "PRAGMA quick_check(1);";
            if (commande.ExecuteScalar() as string != "ok")
                throw new InvalidDataException(Textes.T("Sauvegarde.Abimee"));
            commande.CommandText = "PRAGMA user_version;";
            if ((long)commande.ExecuteScalar()! is < 1 or > BaseDeDonnees.VersionSchema)
                throw new InvalidDataException(Textes.T("Sauvegarde.AutreVersion"));
        }
        catch (SqliteException)
        {
            throw new InvalidDataException(Textes.T("Sauvegarde.Abimee"));
        }
    }
}
