using System.IO;
using ArchiTheque.Core;
using Microsoft.Web.WebView2.Core;

namespace ArchiTheque.App.Services;

/// <summary>
/// Bloqueur de publicités du navigateur intégré (ex. uBlock Origin Lite) : une extension Edge que
/// l'utilisateur télécharge lui-même (.zip) et choisit dans les Paramètres. ArchiThèque la décompresse
/// dans son propre dossier de données, puis la charge dans le navigateur à l'ouverture d'un site.
/// </summary>
public static class ServiceExtensions
{
    /// <summary>Dossier des extensions, dans les données d'ArchiThèque.</summary>
    public static string Dossier => Path.Combine(InfosApplication.DossierDonnees, "extensions");

    // Extension actuellement chargée dans le navigateur : « identifiant|dossier ».
    private static string FichierMemo => Path.Combine(Dossier, "chargee.txt");

    private static readonly SemaphoreSlim Verrou = new(1, 1);

    /// <summary>
    /// Décompresse le .zip choisi et le garde comme bloqueur (il remplace le précédent).
    /// Renvoie <c>null</c> si tout va bien, sinon le message d'erreur.
    /// </summary>
    public static string? InstallerDepuisZip(string zip)
    {
        var cible = Path.Combine(Dossier, Path.GetFileNameWithoutExtension(zip));
        var temporaire = cible + ".tmp";
        try
        {
            Directory.CreateDirectory(Dossier);
            if (Directory.Exists(temporaire)) Directory.Delete(temporaire, recursive: true);
            // Une extension pèse quelques Mo : limites serrées.
            ExtractionZip.Extraire(zip, temporaire, tailleMax: 500L * 1024 * 1024, nombreMax: 10_000);
            if (TrouverManifeste(temporaire) is null)
            {
                Directory.Delete(temporaire, recursive: true);
                return Textes.T("Pub.PasUneExtension");
            }
            // Un seul bloqueur à la fois : les anciens dossiers d'extension sont retirés.
            foreach (var ancien in Directory.EnumerateDirectories(Dossier).Where(d => d != temporaire))
                Directory.Delete(ancien, recursive: true);
            Directory.Move(temporaire, cible);
            return null;
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return erreur.Message;
        }
    }

    /// <summary>Retire le bloqueur (il sera déchargé du navigateur à la prochaine ouverture d'un site).</summary>
    public static void Retirer()
    {
        foreach (var dossier in Directory.Exists(Dossier) ? Directory.EnumerateDirectories(Dossier) : [])
            Directory.Delete(dossier, recursive: true);
    }

    /// <summary>Nom du bloqueur installé (nom de son fichier .zip), ou <c>null</c> s'il n'y en a pas.</summary>
    public static string? NomInstalle() =>
        DossierExtension() is { } dossier
            ? Path.GetFileName(Directory.EnumerateDirectories(Dossier).First(d => dossier.StartsWith(d, StringComparison.OrdinalIgnoreCase)))
            : null;

    /// <summary>
    /// Met le navigateur en accord avec les Paramètres : charge le bloqueur installé, retire celui qui a été
    /// enlevé ou remplacé. Les extensions chargées restent dans le profil du navigateur d'une fois sur l'autre.
    /// </summary>
    public static async Task SynchroniserAsync(CoreWebView2Profile profil)
    {
        await Verrou.WaitAsync();
        try
        {
            var voulu = DossierExtension();
            var memo = File.Exists(FichierMemo) ? File.ReadAllText(FichierMemo).Split('|', 2) : null;
            var chargees = await profil.GetBrowserExtensionsAsync();
            var actuelle = memo is null ? null : chargees.FirstOrDefault(e => e.Id == memo[0]);

            if (actuelle is not null && memo![1] == voulu)
                return; // déjà en place

            if (actuelle is not null)
                await actuelle.RemoveAsync();
            if (File.Exists(FichierMemo))
                File.Delete(FichierMemo);

            if (voulu is not null)
            {
                var extension = await profil.AddBrowserExtensionAsync(voulu);
                File.WriteAllText(FichierMemo, extension.Id + "|" + voulu);
            }
        }
        finally
        {
            Verrou.Release();
        }
    }

    /// <summary>Dossier de l'extension installée (celui qui contient manifest.json), ou <c>null</c>.</summary>
    private static string? DossierExtension()
    {
        if (!Directory.Exists(Dossier)) return null;
        return Directory.EnumerateDirectories(Dossier)
            .Where(d => !d.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
            .Select(TrouverManifeste)
            .FirstOrDefault(d => d is not null);
    }

    /// <summary>Dossier contenant manifest.json : la racine du .zip, ou un sous-dossier unique.</summary>
    private static string? TrouverManifeste(string racine)
    {
        if (File.Exists(Path.Combine(racine, "manifest.json"))) return racine;
        return Directory.EnumerateDirectories(racine)
            .FirstOrDefault(d => File.Exists(Path.Combine(d, "manifest.json")));
    }
}
