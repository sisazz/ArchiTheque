using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace ArchiTheque.App.Services;

/// <summary>
/// Demande à Windows la miniature qu'il affiche dans l'Explorateur (fournie par Adobe pour les
/// .psd / .ai, par Autodesk pour certains formats, etc.). Utilisé quand aucune autre méthode ne marche.
/// </summary>
internal static class MiniatureWindows
{
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(Taille taille, int options, out IntPtr bitmap);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Taille
    {
        public int Largeur;
        public int Hauteur;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(
        string chemin, IntPtr contexte, [MarshalAs(UnmanagedType.LPStruct)] Guid interfaceVoulue,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory element);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr objet);

    private const int TailleAcceptablePlusGrande = 0x1; // SIIGBF_BIGGERSIZEOK
    private const int MiniatureSeulement = 0x8;          // SIIGBF_THUMBNAILONLY (pas d'icône générique)

    /// <summary>Renvoie la miniature Windows, ou <c>null</c> si Windows n'en a pas pour ce fichier.</summary>
    public static BitmapSource? Obtenir(string chemin, int taillePixels)
    {
        IntPtr bitmap = IntPtr.Zero;
        try
        {
            SHCreateItemFromParsingName(chemin, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out var fabrique);
            var taille = new Taille { Largeur = taillePixels, Hauteur = taillePixels };
            if (fabrique.GetImage(taille, TailleAcceptablePlusGrande | MiniatureSeulement, out bitmap) != 0 || bitmap == IntPtr.Zero)
                return null;

            var image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        catch (Exception erreur) when (erreur is COMException or ArgumentException or FileNotFoundException)
        {
            return null;
        }
        finally
        {
            if (bitmap != IntPtr.Zero)
                DeleteObject(bitmap);
        }
    }
}
