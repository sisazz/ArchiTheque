using System.Security.Cryptography;

namespace ArchiTheque.Core;

/// <summary>
/// Calcule l'« empreinte » d'un fichier (SHA-256) : deux fichiers ont la même empreinte
/// si et seulement si leur contenu est identique octet par octet. Sert à repérer les doublons.
/// </summary>
public static class Empreinte
{
    /// <summary>Lit le fichier (sans jamais le modifier) et renvoie son empreinte en hexadécimal.</summary>
    public static string Calculer(string chemin)
    {
        // Lecture seule, et partage autorisé : un fichier ouvert dans Revit ou AutoCAD reste lisible.
        using var flux = new FileStream(
            chemin, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 1 << 16, FileOptions.SequentialScan);
        return Convert.ToHexString(SHA256.HashData(flux));
    }
}
