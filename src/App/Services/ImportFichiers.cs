using System.IO;
using System.Windows;
using ArchiTheque.App.ViewModels;
using ArchiTheque.Core;

namespace ArchiTheque.App.Services;

/// <summary>
/// Intégration de nouveaux fichiers dans la bibliothèque, commune aux téléchargements (sites de ressources)
/// et aux fichiers glissés depuis l'Explorateur : tri des fichiers compatibles (les .zip sont ouverts),
/// fenêtre « Ranger » pour choisir les dossiers, COPIE sans écraser, puis réindexation.
/// Les fichiers d'origine ne sont jamais déplacés ni modifiés.
/// </summary>
internal static class ImportFichiers
{
    /// <summary>
    /// Range les fichiers compatibles trouvés dans <paramref name="sources"/> et renvoie le message à afficher.
    /// <paramref name="dossierTravail"/> (dans le dossier temporaire d'ArchiThèque) est supprimé à la fin.
    /// </summary>
    /// <param name="nom">Nom affiché dans les messages (fichier téléchargé ou premier fichier déposé).</param>
    public static async Task<string> RangerAsync(Window proprietaire, MainViewModel vm, IReadOnlyList<string> sources,
        string dossierTravail, string nom)
    {
        try
        {
            var fichiers = await Task.Run(() => RangementTelechargement.FichiersUtiles(sources, dossierTravail));
            if (fichiers.Count == 0)
                return Textes.T("Nav.AucunUtile", nom);

            var suivis = vm.ListerDossiersSuivis();
            if (suivis.Count == 0)
                return Textes.T("Nav.AucuneBibliotheque");

            // Un fichier qui est déjà dans une bibliothèque suivie fait déjà partie d'ArchiThèque : pas de copie.
            var dejaPresents = fichiers.Count(f => RangementTelechargement.BibliothequeContenant(Path.GetDirectoryName(f)!, suivis) is not null);
            fichiers = fichiers.Where(f => RangementTelechargement.BibliothequeContenant(Path.GetDirectoryName(f)!, suivis) is null).ToList();
            if (fichiers.Count == 0)
                return Textes.T("Import.DejaPresents", dejaPresents);

            var fenetre = new RangementWindow(fichiers, suivis) { Owner = proprietaire };
            if (fenetre.ShowDialog() != true || fenetre.Choix.Count == 0)
                return Textes.T("Nav.Annule");

            // Copie (sans jamais écraser un fichier existant), puis réindexation des bibliothèques concernées.
            var bibliotheques = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (source, destination) in fenetre.Choix)
            {
                RangementTelechargement.CopierSansEcraser(source, destination);
                if (RangementTelechargement.BibliothequeContenant(destination, suivis) is { } racine)
                    bibliotheques.Add(racine);
            }
            while (vm.IndexationEnCours)
                await Task.Delay(300); // une actualisation est déjà en cours : on attend qu'elle finisse
            foreach (var racine in bibliotheques)
                await vm.IndexerAsync(racine);

            return Textes.T("Nav.Range", fenetre.Choix.Count);
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return Textes.T("Nav.ErreurRangement", nom, erreur.Message);
        }
        finally
        {
            SupprimerDossierTravail(dossierTravail);
        }
    }

    /// <summary>Nouveau dossier de travail vide, dans le dossier temporaire d'ArchiThèque.</summary>
    public static string NouveauDossierTravail()
    {
        var dossier = Path.Combine(RangementTelechargement.DossierTemporaire, Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dossier);
        return dossier;
    }

    /// <summary>Supprime un dossier de travail (uniquement dans le dossier temporaire d'ArchiThèque).</summary>
    public static void SupprimerDossierTravail(string dossierTravail)
    {
        try
        {
            if (dossierTravail.StartsWith(RangementTelechargement.DossierTemporaire, StringComparison.OrdinalIgnoreCase)
                && Directory.Exists(dossierTravail))
                Directory.Delete(dossierTravail, recursive: true);
        }
        catch (IOException) { /* fichier encore ouvert : sera nettoyé plus tard */ }
        catch (UnauthorizedAccessException) { }
    }
}
