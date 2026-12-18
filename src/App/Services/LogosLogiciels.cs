using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ArchiTheque.Core;

namespace ArchiTheque.App.Services;

/// <summary>
/// Petits logos de Revit, AutoCAD et Illustrator (menu des sites, Paramètres).
/// L'icône officielle est lue directement dans le logiciel installé sur ce PC (aucune image n'est ajoutée
/// au projet). Si le logiciel n'est pas installé, un petit badge coloré avec ses initiales le remplace.
/// </summary>
public static class LogosLogiciels
{
    /// <summary>Logiciels qu'un site de ressources peut alimenter.</summary>
    public static IReadOnlyList<Section> Logiciels { get; } = [Section.Revit, Section.AutoCAD, Section.Illustrator];

    private static readonly Dictionary<Section, ImageSource?> Cache = [];

    /// <summary>Logo du logiciel à la taille demandée (icône du logiciel installé, sinon badge).</summary>
    public static FrameworkElement Logo(Section logiciel, double taille = 16)
    {
        var element = Icone(logiciel) is { } image
            ? (FrameworkElement)new Image { Source = image, Width = taille, Height = taille }
            : Badge(logiciel, taille);
        element.ToolTip = logiciel.Libelle();
        RenderOptions.SetBitmapScalingMode(element, BitmapScalingMode.HighQuality);
        return element;
    }

    /// <summary>Icône lue dans le programme du logiciel (mise en mémoire après la première lecture).</summary>
    private static ImageSource? Icone(Section logiciel)
    {
        if (Cache.TryGetValue(logiciel, out var connue)) return connue;
        ImageSource? image = null;
        if (Programme(logiciel) is { } exe && ExtractIconEx(exe, 0, out var grande, out var petite, 1) > 0)
        {
            try
            {
                if (grande != IntPtr.Zero)
                {
                    var source = Imaging.CreateBitmapSourceFromHIcon(grande, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    source.Freeze();
                    image = source;
                }
            }
            finally
            {
                if (grande != IntPtr.Zero) DestroyIcon(grande);
                if (petite != IntPtr.Zero) DestroyIcon(petite);
            }
        }
        Cache[logiciel] = image;
        return image;
    }

    /// <summary>Programme du logiciel dans « Program Files » (la version la plus récente trouvée), ou null.</summary>
    public static string? Programme(Section logiciel) => logiciel switch
    {
        Section.Revit => PlusRecent("Autodesk", "Revit *", "Revit.exe"),
        Section.AutoCAD => PlusRecent("Autodesk", "AutoCAD *", "acad.exe"),
        Section.Illustrator => PlusRecent("Adobe", "Adobe Illustrator*", @"Support Files\Contents\Windows\Illustrator.exe"),
        _ => null,
    };

    private static string? PlusRecent(string editeur, string motif, string programme)
    {
        var dossier = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), editeur);
        try
        {
            return Directory.Exists(dossier)
                ? Directory.GetDirectories(dossier, motif)
                    .Select(d => Path.Combine(d, programme))
                    .Where(File.Exists)
                    .OrderByDescending(chemin => chemin, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault()
                : null;
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Badge de remplacement : initiales sur la couleur habituelle du logiciel.</summary>
    private static FrameworkElement Badge(Section logiciel, double taille)
    {
        var (texte, couleur) = logiciel switch
        {
            Section.Revit => ("R", Color.FromRgb(0x18, 0x6B, 0xC4)),
            Section.AutoCAD => ("A", Color.FromRgb(0xC4, 0x2B, 0x1C)),
            _ => ("Ai", Color.FromRgb(0xE8, 0x7A, 0x00)),
        };
        return new Border
        {
            Width = taille,
            Height = taille,
            CornerRadius = new CornerRadius(3),
            Background = new SolidColorBrush(couleur),
            Child = new TextBlock
            {
                Text = texte,
                Foreground = Brushes.White,
                FontSize = taille * 0.55,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string fichier, int index, out IntPtr grande, out IntPtr petite, uint nombre);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icone);
}
