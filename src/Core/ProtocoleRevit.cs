using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace ArchiTheque.Core;

/// <summary>Demande envoyée par ArchiThèque à l'add-in Revit.</summary>
/// <param name="Action">Pour l'instant, toujours « charger ».</param>
/// <param name="Chemin">Chemin complet de la famille (.rfa).</param>
/// <param name="Langue">« fr » ou « en » : langue des messages affichés dans Revit.</param>
public sealed record DemandeRevit(string Action, string Chemin, string Langue);

/// <summary>Réponse de l'add-in Revit.</summary>
public sealed record ReponseRevit(bool Ok, string Message);

/// <summary>
/// Dialogue entre ArchiThèque et l'add-in Revit (jalon J5), par un « canal nommé » Windows :
/// une communication locale entre deux programmes du même ordinateur, sans réseau.
/// Ce fichier est partagé : il est compilé à la fois dans ArchiThèque et dans l'add-in.
/// Une demande = une ligne de texte JSON ; une réponse = une ligne de texte JSON.
/// </summary>
public static class ProtocoleRevit
{
    /// <summary>Nom du canal ouvert par l'add-in dans Revit.</summary>
    public const string NomCanal = "ArchiTheque.Revit";

    public const string ActionCharger = "charger";

    /// <summary>Vrai si le chemin peut être confié à Revit : une famille (.rfa), avec un chemin complet.</summary>
    public static bool CheminAccepte(string? chemin) =>
        Path.IsPathFullyQualified(chemin ?? "")
        && string.Equals(Path.GetExtension(chemin), ".rfa", StringComparison.OrdinalIgnoreCase);

    public static string Ecrire<T>(T message) => JsonSerializer.Serialize(message);

    public static T? Lire<T>(string? ligne) where T : class
    {
        if (string.IsNullOrWhiteSpace(ligne)) return null;
        try { return JsonSerializer.Deserialize<T>(ligne); }
        catch (JsonException) { return null; }
    }

    /// <summary>
    /// Côté ArchiThèque : envoie une demande à Revit. Renvoie <c>null</c> si Revit ne répond pas
    /// (Revit fermé, ou add-in non installé).
    /// </summary>
    public static async Task<ReponseRevit?> EnvoyerAsync(DemandeRevit demande, string nomCanal = NomCanal,
        int delaiMs = 1500, CancellationToken annulation = default)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", nomCanal, PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly); // refuse un canal ouvert par un autre utilisateur du PC
            await client.ConnectAsync(delaiMs, annulation);

            using var ecrivain = new StreamWriter(client, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            using var lecteur = new StreamReader(client, Encoding.UTF8, leaveOpen: true);
            await ecrivain.WriteLineAsync(Ecrire(demande));

            using var limite = CancellationTokenSource.CreateLinkedTokenSource(annulation);
            limite.CancelAfter(delaiMs * 2);
            var ligne = await lecteur.ReadLineAsync(limite.Token);
            return Lire<ReponseRevit>(ligne) ?? new ReponseRevit(false, "?");
        }
        catch (Exception erreur) when (erreur is TimeoutException or IOException or OperationCanceledException
                                       or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
