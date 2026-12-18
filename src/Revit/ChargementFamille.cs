using System.Collections.Concurrent;
using ArchiTheque.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace ArchiTheque.Revit;

/// <summary>
/// Exécuté par Revit, dans son propre fil, quand une demande d'ArchiThèque est en attente :
/// charge la famille dans le projet ouvert, puis lance son placement (comme la commande « Composant »).
/// Le fichier .rfa d'origine est seulement lu.
/// </summary>
public sealed class ChargementFamille(ConcurrentQueue<DemandeRevit> demandes) : IExternalEventHandler
{
    public string GetName() => "ArchiThèque – chargement de famille";

    public void Execute(UIApplication application)
    {
        // Si plusieurs demandes sont arrivées, on charge toutes les familles et l'on place la dernière.
        FamilySymbol? aPlacer = null;
        UIDocument? document = null;
        while (demandes.TryDequeue(out var demande))
        {
            var anglais = demande.Langue == "en";
            document = application.ActiveUIDocument;
            if (document is null)
            {
                TaskDialog.Show("ArchiThèque", anglais
                    ? "Open a Revit project first, then try again."
                    : "Ouvrez d'abord un projet Revit, puis recommencez.");
                return;
            }

            try
            {
                aPlacer = Charger(document.Document, demande.Chemin) ?? aPlacer;
            }
            catch (Exception erreur)
            {
                TaskDialog.Show("ArchiThèque", (anglais ? "The family could not be loaded:\n" : "La famille n'a pas pu être chargée :\n") + erreur.Message);
            }
        }

        // Placement : Revit lance sa commande de placement dès la fin de ce traitement.
        if (document is not null && aPlacer is not null)
        {
            try { document.PostRequestForElementTypePlacement(aPlacer); }
            catch (Exception) { /* famille non plaçable dans la vue active : elle reste chargée dans le projet */ }
        }
    }

    /// <summary>
    /// Charge la famille, ou réutilise celle déjà présente dans le projet (même nom) sans l'écraser.
    /// Renvoie son premier type, à placer.
    /// </summary>
    private static FamilySymbol? Charger(Document document, string chemin)
    {
        var nom = Path.GetFileNameWithoutExtension(chemin);
        var famille = TrouverFamille(document, nom);

        if (famille is null)
        {
            using var transaction = new Transaction(document, "ArchiThèque : charger une famille");
            transaction.Start();
            document.LoadFamily(chemin, new OptionsChargement(), out famille);
            transaction.Commit();
            famille ??= TrouverFamille(document, nom);
        }

        var premierType = famille?.GetFamilySymbolIds().FirstOrDefault();
        return premierType is null ? null : document.GetElement(premierType) as FamilySymbol;
    }

    private static Family? TrouverFamille(Document document, string nom) =>
        new FilteredElementCollector(document).OfClass(typeof(Family)).Cast<Family>()
            .FirstOrDefault(f => string.Equals(f.Name, nom, StringComparison.OrdinalIgnoreCase));

    /// <summary>Si une famille du même nom existe déjà, on garde celle du projet (pas d'écrasement).</summary>
    private sealed class OptionsChargement : IFamilyLoadOptions
    {
        public bool OnFamilyFound(bool familleUtilisee, out bool ecraserParametres)
        {
            ecraserParametres = false;
            return false;
        }

        public bool OnSharedFamilyFound(Family famille, bool familleUtilisee, out FamilySource source, out bool ecraserParametres)
        {
            source = FamilySource.Project;
            ecraserParametres = false;
            return false;
        }
    }
}
