using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ArchiTheque.App.Services;

/// <summary>Résultat d'une demande envoyée à Illustrator.</summary>
public enum ResultatIllustrator
{
    Place,
    IllustratorAbsent,
    AucunDocument,
    Erreur,
}

/// <summary>
/// Pilote Illustrator (2019 et +) depuis ArchiThèque, par COM, comme pour AutoCAD (décision J7-A) :
/// rien n'est installé dans Illustrator. Le fichier d'origine est seulement lu (placé en lien, ou copié
/// dans le document s'il est incorporé).
/// </summary>
public static class ServiceIllustrator
{
    /// <summary>Types de fichiers qu'Illustrator sait placer dans un document.</summary>
    public static readonly IReadOnlySet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".tif", ".tiff", ".psd", ".ai", ".svg", ".bmp", ".gif" };

    [DllImport("ole32.dll", CharSet = CharSet.Unicode)]
    private static extern int CLSIDFromProgID(string progId, out Guid clsid);

    [DllImport("oleaut32.dll")]
    private static extern int GetActiveObject(ref Guid clsid, IntPtr reserve, [MarshalAs(UnmanagedType.IUnknown)] out object objet);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr fenetre);

    /// <summary>Place le fichier au centre de la vue du document ouvert.</summary>
    /// <param name="incorporer">Vrai : l'image est copiée dans le document ; faux : elle y est liée.</param>
    public static (ResultatIllustrator Resultat, string Detail) Placer(string chemin, bool incorporer)
    {
        if (CLSIDFromProgID("Illustrator.Application", out var clsid) != 0
            || GetActiveObject(ref clsid, IntPtr.Zero, out var objet) != 0)
            return (ResultatIllustrator.IllustratorAbsent, "");

        try
        {
            dynamic illustrator = objet;
            if ((int)illustrator.Documents.Count == 0)
                return (ResultatIllustrator.AucunDocument, "");

            dynamic document = illustrator.ActiveDocument;
            dynamic image = document.PlacedItems.Add();
            image.File = chemin;

            // Centre de la vue : Illustrator mesure en points, l'axe vertical montant vers le haut.
            try
            {
                object[] centre = document.ActiveView.CenterPoint;
                double largeur = image.Width, hauteur = image.Height;
                image.Position = new object[] { (double)centre[0] - largeur / 2, (double)centre[1] + hauteur / 2 };
            }
            catch (Exception) { /* sans gravité : l'image reste à sa position par défaut */ }

            if (incorporer)
                image.Embed();

            AmenerAuPremierPlan();
            return (ResultatIllustrator.Place, "");
        }
        catch (Exception erreur) when (erreur is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or InvalidCastException)
        {
            // Ex. : boîte de dialogue ouverte dans Illustrator, ou calque verrouillé.
            return (ResultatIllustrator.Erreur, erreur.Message);
        }
        finally
        {
            Marshal.ReleaseComObject(objet);
        }
    }

    private static void AmenerAuPremierPlan()
    {
        var fenetre = Process.GetProcessesByName("Illustrator").FirstOrDefault()?.MainWindowHandle ?? IntPtr.Zero;
        if (fenetre != IntPtr.Zero)
            SetForegroundWindow(fenetre);
    }
}
