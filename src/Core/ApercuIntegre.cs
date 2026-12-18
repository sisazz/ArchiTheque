namespace ArchiTheque.Core;

/// <summary>
/// Extrait la miniature que Revit et AutoCAD enregistrent eux-mêmes à l'intérieur de leurs fichiers.
/// Aucun de ces logiciels n'a besoin d'être ouvert ; les fichiers sont seulement lus.
/// Le résultat est une image complète (PNG ou BMP) prête à être décodée, ou <c>null</c>.
/// </summary>
public static class ApercuIntegre
{
    private static readonly HashSet<string> ExtensionsRevit = new(StringComparer.OrdinalIgnoreCase)
        { ".rfa", ".rvt", ".rte", ".rft" };

    private static readonly byte[] SignaturePng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Indique si ce type de fichier contient une miniature intégrée que l'on sait lire.</summary>
    public static bool EstPrisEnCharge(string chemin)
    {
        var extension = Path.GetExtension(chemin);
        return ExtensionsRevit.Contains(extension) || extension.Equals(".dwg", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Renvoie l'image intégrée (octets PNG ou BMP), ou <c>null</c> si elle est absente.</summary>
    public static byte[]? Extraire(string chemin)
    {
        var extension = Path.GetExtension(chemin);
        if (ExtensionsRevit.Contains(extension))
            return ExtraireRevit(chemin);
        if (extension.Equals(".dwg", StringComparison.OrdinalIgnoreCase))
            return ExtraireDwg(chemin);
        return null;
    }

    /// <summary>
    /// Revit : le flux « RevitPreview4.0 » contient un petit en-tête suivi d'une image PNG.
    /// On repère le début du PNG grâce à sa signature.
    /// </summary>
    private static byte[]? ExtraireRevit(string chemin)
    {
        var flux = FichierCompose.LireFlux(chemin, "RevitPreview4.0");
        if (flux is null) return null;
        var debut = flux.AsSpan().IndexOf(SignaturePng);
        return debut < 0 ? null : flux[debut..];
    }

    /// <summary>
    /// AutoCAD : l'adresse du bloc d'images est écrite à l'octet 0x0D de l'en-tête.
    /// Ce bloc liste les images disponibles : PNG (code 6, AutoCAD 2013 et +) ou BMP (code 2).
    /// </summary>
    private static byte[]? ExtraireDwg(string chemin)
    {
        try
        {
            using var fichier = new FileStream(chemin, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var lecteur = new BinaryReader(fichier);

            var version = System.Text.Encoding.ASCII.GetString(lecteur.ReadBytes(6));
            if (!version.StartsWith("AC10", StringComparison.Ordinal)) return null;

            fichier.Position = 0x0D;
            long adresse = lecteur.ReadInt32();
            if (adresse <= 0 || adresse + 21 > fichier.Length) return null;

            fichier.Position = adresse + 16;   // on saute la « sentinelle » de 16 octets
            lecteur.ReadInt32();               // taille totale du bloc
            int nombre = lecteur.ReadByte();

            (long Debut, int Taille)? png = null, bmp = null;
            for (int i = 0; i < nombre; i++)
            {
                byte code = lecteur.ReadByte();
                long debut = lecteur.ReadInt32();
                int taille = lecteur.ReadInt32();
                if (debut <= 0 || taille <= 0 || debut + taille > fichier.Length) continue;
                if (code == 6) png = (debut, taille);
                else if (code == 2) bmp = (debut, taille);
            }

            if (png is { } p)
            {
                fichier.Position = p.Debut;
                return lecteur.ReadBytes(p.Taille);
            }
            if (bmp is { } b)
            {
                fichier.Position = b.Debut;
                return AjouterEnTeteBmp(lecteur.ReadBytes(b.Taille));
            }
            return null;
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException or EndOfStreamException)
        {
            return null;
        }
    }

    /// <summary>
    /// Le BMP stocké dans un DWG n'a pas d'en-tête de fichier (14 octets « BM… ») :
    /// on l'ajoute pour obtenir un fichier image que Windows sait décoder.
    /// </summary>
    private static byte[]? AjouterEnTeteBmp(byte[] dib)
    {
        if (dib.Length < 40) return null;
        int tailleEnTeteDib = BitConverter.ToInt32(dib, 0);
        int bitsParPixel = BitConverter.ToUInt16(dib, 14);
        int couleursUtilisees = BitConverter.ToInt32(dib, 32);
        int couleursPalette = couleursUtilisees != 0 ? couleursUtilisees : (bitsParPixel <= 8 ? 1 << bitsParPixel : 0);
        int debutPixels = 14 + tailleEnTeteDib + couleursPalette * 4;

        var resultat = new byte[14 + dib.Length];
        resultat[0] = (byte)'B';
        resultat[1] = (byte)'M';
        BitConverter.GetBytes(resultat.Length).CopyTo(resultat, 2);
        BitConverter.GetBytes(debutPixels).CopyTo(resultat, 10);
        dib.CopyTo(resultat, 14);
        return resultat;
    }
}
