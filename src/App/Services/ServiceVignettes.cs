using System.Collections.Concurrent;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ArchiTheque.Core;

namespace ArchiTheque.App.Services;

/// <summary>
/// Fabrique les vignettes de la galerie, en arrière-plan, et les garde en cache sous forme de PNG
/// dans AppData\Local\ArchiThèque\vignettes (décision J2-5). Ordre de priorité :
///   1. vignette déjà en cache ;
///   2. miniature intégrée au fichier (.rfa, .rvt, .dwg) ;
///   3. décodage direct des images (.jpg, .png, .tif…) ;
///   4. miniature fournie par Windows (.psd, .ai, .ifc, .skp…) ;
///   5. rien : la galerie affiche alors une icône générique avec l'extension.
/// Les fichiers d'origine sont seulement lus.
/// </summary>
public sealed class ServiceVignettes : IDisposable
{
    /// <summary>Taille des vignettes en cache : suffisante pour le plus grand réglage de la galerie.</summary>
    public const int TaillePixels = 256;

    private static readonly HashSet<string> ImagesDecodables = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".tif", ".tiff", ".bmp", ".gif" };

    // Dernières demandées, premières servies : en défilant vite, les vignettes à l'écran passent avant celles déjà dépassées.
    private readonly BlockingCollection<(RessourceResume Ressource, Action<ImageSource?> Rappel)> _file =
        new(new ConcurrentStack<(RessourceResume Ressource, Action<ImageSource?> Rappel)>());
    private readonly Thread _travailleur;

    public static string DossierCache => Path.Combine(InfosApplication.DossierDonnees, "vignettes");

    public ServiceVignettes()
    {
        // Un seul fil de travail « STA » : c'est ce que demandent les composants Windows de miniatures.
        _travailleur = new Thread(Travailler) { IsBackground = true, Name = "Vignettes" };
        _travailleur.SetApartmentState(ApartmentState.STA);
        _travailleur.Start();
    }

    /// <summary>
    /// Demande la vignette d'une ressource. Le rappel est appelé plus tard, depuis le fil de travail,
    /// avec une image figée (utilisable par l'interface) ou <c>null</c>.
    /// </summary>
    public void Demander(RessourceResume ressource, Action<ImageSource?> rappel)
    {
        if (!_file.IsAddingCompleted)
            _file.Add((ressource, rappel));
    }

    /// <summary>Supprime toutes les vignettes en cache ; elles seront recréées à la demande.</summary>
    public static void ViderCache()
    {
        if (!Directory.Exists(DossierCache)) return;
        foreach (var fichier in Directory.EnumerateFiles(DossierCache))
        {
            try { File.Delete(fichier); }
            catch (IOException) { /* fichier en cours d'utilisation : il sera remplacé plus tard */ }
        }
    }

    private void Travailler()
    {
        Directory.CreateDirectory(DossierCache);
        foreach (var (ressource, rappel) in _file.GetConsumingEnumerable())
        {
            ImageSource? image = null;
            try { image = Obtenir(ressource); }
            catch (Exception) { /* une vignette ratée ne doit jamais bloquer la galerie */ }
            rappel(image);
        }
    }

    private static ImageSource? Obtenir(RessourceResume ressource)
    {
        var cache = Path.Combine(DossierCache, ressource.Empreinte + ".png");
        var sansVignette = Path.Combine(DossierCache, ressource.Empreinte + ".aucune");

        if (File.Exists(cache))
            return Decoder(File.ReadAllBytes(cache));
        if (File.Exists(sansVignette) || !File.Exists(ressource.Chemin))
            return null;

        BitmapSource? image = null;
        if (ApercuIntegre.EstPrisEnCharge(ressource.Chemin) && ApercuIntegre.Extraire(ressource.Chemin) is { } octets)
            image = Decoder(octets);
        if (image is null && ImagesDecodables.Contains(ressource.Extension))
            image = DecoderFichier(ressource.Chemin);
        image ??= MiniatureWindows.Obtenir(ressource.Chemin, TaillePixels);

        if (image is null)
        {
            // On note l'absence de vignette pour ne pas réessayer à chaque ouverture.
            File.WriteAllBytes(sansVignette, []);
            return null;
        }

        var encodeur = new PngBitmapEncoder();
        encodeur.Frames.Add(BitmapFrame.Create(image));
        using (var flux = File.Create(cache))
            encodeur.Save(flux);
        return image;
    }

    /// <summary>Décode une image en mémoire en la réduisant à <see cref="TaillePixels"/> au maximum.</summary>
    private static BitmapSource? Decoder(byte[] octets)
    {
        try
        {
            using var flux = new MemoryStream(octets);
            return Reduire(flux);
        }
        catch (Exception erreur) when (erreur is NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    private static BitmapSource? DecoderFichier(string chemin)
    {
        try
        {
            using var flux = new FileStream(chemin, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Reduire(flux);
        }
        catch (Exception erreur) when (erreur is NotSupportedException or FileFormatException or IOException
                                           or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    private static BitmapSource Reduire(Stream flux)
    {
        // Lecture des dimensions sans décoder toute l'image.
        var apercu = BitmapFrame.Create(flux, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
        int largeur = apercu.PixelWidth, hauteur = apercu.PixelHeight;
        flux.Position = 0;

        var image = new BitmapImage();
        image.BeginInit();
        image.StreamSource = flux;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        if (largeur > TaillePixels || hauteur > TaillePixels)
        {
            // On réduit selon le plus grand côté, en gardant les proportions.
            if (largeur >= hauteur) image.DecodePixelWidth = TaillePixels;
            else image.DecodePixelHeight = TaillePixels;
        }
        image.EndInit();
        image.Freeze();
        return image;
    }

    public void Dispose() => _file.CompleteAdding();
}
