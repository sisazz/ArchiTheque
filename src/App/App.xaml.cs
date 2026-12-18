using System.Windows;
using ArchiTheque.Core;

namespace ArchiTheque.App;

/// <summary>
/// Point d'entrée de l'application. Les paramètres sont lus ici, avant l'ouverture de la première
/// fenêtre, pour que la langue choisie s'applique à tous les textes.
/// </summary>
public partial class App : Application
{
    /// <summary>Réglages de l'utilisateur, partagés par toutes les fenêtres.</summary>
    public static Parametres Parametres { get; private set; } = new();

    /// <summary>Date de la précédente ouverture : ce qui a été ajouté depuis apparaît dans « Nouveautés ».</summary>
    public static DateTime DebutNouveautes { get; private set; } = DateTime.UtcNow;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Redémarrage après « Restaurer… » : on attend que l'ancienne fenêtre soit bien fermée,
        // puis la sauvegarde choisie remplace la base et les réglages (l'état actuel est gardé à part).
        if (e.Args is ["--attendre", var pid] && int.TryParse(pid, out var id))
        {
            try { System.Diagnostics.Process.GetProcessById(id).WaitForExit(15000); }
            catch (Exception erreur) when (erreur is ArgumentException or InvalidOperationException
                                           or System.ComponentModel.Win32Exception) { /* déjà fermé, ou inaccessible */ }
        }
        string? echec = null;
        try
        {
            Sauvegarde.AppliquerRestaurationEnAttente(InfosApplication.DossierDonnees);
        }
        catch (Exception erreur) when (erreur is System.IO.IOException or System.IO.InvalidDataException
                                       or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            echec = erreur.Message; // affiché plus bas, une fois la langue connue ; ArchiThèque s'ouvre quand même
        }

        Parametres = Parametres.Charger();
        Textes.Langue = Parametres.Langue;
        if (echec is not null)
            MessageBox.Show(Textes.T("Sauvegarde.NonRestauree", echec), "ArchiThèque", MessageBoxButton.OK, MessageBoxImage.Warning);

        DebutNouveautes = Parametres.DerniereOuverture ?? DateTime.UtcNow;
        Parametres.DerniereOuverture = DateTime.UtcNow;
        Parametres.Enregistrer();

        base.OnStartup(e);
    }
}
