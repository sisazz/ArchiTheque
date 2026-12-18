using System.IO.Compression;

namespace ArchiTheque.Core;

/// <summary>
/// Extraction prudente des .zip venus d'Internet : un petit .zip piégé peut annoncer des centaines de Go
/// (« bombe zip ») et remplir le disque. On vérifie donc le contenu annoncé AVANT d'extraire quoi que ce soit.
/// </summary>
public static class ExtractionZip
{
    private const long Go = 1024L * 1024 * 1024;

    /// <summary>Limites habituelles : très au-dessus d'un vrai téléchargement de blocs, familles ou textures.</summary>
    public const long TailleMax = 10 * Go;
    public const int NombreMax = 20_000;

    /// <summary>
    /// Extrait le .zip dans le dossier. Lève <see cref="InvalidDataException"/> (message lisible) s'il dépasse
    /// les limites ou la place libre du disque ; dans ce cas, rien n'est écrit.
    /// </summary>
    public static void Extraire(string zip, string dossier, long tailleMax = TailleMax, int nombreMax = NombreMax)
    {
        using var archive = ZipFile.OpenRead(zip);
        if (archive.Entries.Count > nombreMax)
            throw new InvalidDataException(Textes.T("Zip.TropDeFichiers", nombreMax));

        long total = 0;
        foreach (var entree in archive.Entries)
        {
            // Comparaison sans addition directe : des tailles truquées ne peuvent pas faire déborder le total.
            if (entree.Length < 0 || entree.Length > tailleMax - total)
                throw new InvalidDataException(Textes.T("Zip.TropGros"));
            total += entree.Length;
        }

        Directory.CreateDirectory(dossier);
        if (PlaceLibre(dossier) is { } libre && total > libre - Go / 2)
            throw new InvalidDataException(Textes.T("Zip.DisquePlein"));

        // ExtractToDirectory refuse les chemins qui sortiraient du dossier, et n'écrit jamais plus que la
        // taille annoncée pour chaque fichier (donc vérifiée ci-dessus).
        archive.ExtractToDirectory(dossier, overwriteFiles: true);
    }

    private static long? PlaceLibre(string dossier)
    {
        try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dossier))!).AvailableFreeSpace; }
        catch (Exception erreur) when (erreur is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return null; // dossier réseau : place inconnue
        }
    }
}
