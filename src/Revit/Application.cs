using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text;
using ArchiTheque.Core;
using Autodesk.Revit.UI;

namespace ArchiTheque.Revit;

/// <summary>
/// Point d'entrée de l'add-in, chargé par Revit à son démarrage (voir le fichier « ArchiTheque.addin »).
/// Il ouvre un canal nommé et attend les demandes d'ArchiThèque. Revit n'acceptant les modifications
/// que depuis son propre fil d'exécution, chaque demande est confiée à un « ExternalEvent » que Revit
/// traite dès qu'il est disponible (aucune commande en cours).
/// </summary>
public sealed class Application : IExternalApplication
{
    private readonly ConcurrentQueue<DemandeRevit> _demandes = new();
    private ExternalEvent? _evenement;
    private CancellationTokenSource? _arret;

    public Result OnStartup(UIControlledApplication application)
    {
        _evenement = ExternalEvent.Create(new ChargementFamille(_demandes));
        _arret = new CancellationTokenSource();
        _ = Task.Run(() => EcouterAsync(_arret.Token));
        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication application)
    {
        _arret?.Cancel();
        _evenement?.Dispose();
        return Result.Succeeded;
    }

    /// <summary>Boucle d'écoute : une connexion = une demande = une réponse.</summary>
    private async Task EcouterAsync(CancellationToken arret)
    {
        while (!arret.IsCancellationRequested)
        {
            try
            {
                // Un seul Revit à la fois reçoit les demandes : si un autre Revit a déjà ouvert le canal,
                // celui-ci réessaie plus tard (utile si le premier est fermé).
                using var serveur = new NamedPipeServerStream(ProtocoleRevit.NomCanal, PipeDirection.InOut, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await serveur.WaitForConnectionAsync(arret);

                using var lecteur = new StreamReader(serveur, Encoding.UTF8, leaveOpen: true);
                using var ecrivain = new StreamWriter(serveur, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
                // 5 secondes au plus pour recevoir la demande : un programme muet ne peut pas bloquer le canal.
                using var limite = CancellationTokenSource.CreateLinkedTokenSource(arret);
                limite.CancelAfter(5000);
                var demande = ProtocoleRevit.Lire<DemandeRevit>(await lecteur.ReadLineAsync(limite.Token));
                await ecrivain.WriteLineAsync(ProtocoleRevit.Ecrire(Traiter(demande)));
            }
            catch (OperationCanceledException)
            {
                if (arret.IsCancellationRequested) break; // Revit se ferme ; sinon, délai dépassé : on réécoute
            }
            catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(2000, arret).ContinueWith(_ => { }, TaskScheduler.Default);
            }
        }
    }

    private ReponseRevit Traiter(DemandeRevit? demande)
    {
        var anglais = demande?.Langue == "en";
        if (demande is null || demande.Action != ProtocoleRevit.ActionCharger)
            return new ReponseRevit(false, anglais ? "Unknown request." : "Demande inconnue.");
        if (!ProtocoleRevit.CheminAccepte(demande.Chemin))
            return new ReponseRevit(false, anglais ? "Only .rfa families can be loaded." : "Seules les familles .rfa peuvent être chargées.");
        if (!File.Exists(demande.Chemin))
            return new ReponseRevit(false, anglais ? "File not found." : "Fichier introuvable.");

        _demandes.Enqueue(demande);
        _evenement?.Raise();
        return new ReponseRevit(true, anglais ? "Sent to Revit." : "Transmis à Revit.");
    }
}
