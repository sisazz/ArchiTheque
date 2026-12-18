namespace ArchiTheque.Core;

/// <summary>
/// Informations générales sur le logiciel (nom, version).
/// Centralisées ici pour être partagées par l'application et, plus tard, par les add-ins.
/// </summary>
public static class InfosApplication
{
    /// <summary>Nom affiché du logiciel.</summary>
    public const string Nom = "ArchiThèque";

    /// <summary>Version actuelle. 1.0 = tous les jalons du cadrage (J0 à J7) ; 1.0.1 = améliorations de vitesse.</summary>
    public const string Version = "1.0.1";

    /// <summary>Titre complet, utilisé pour la fenêtre principale.</summary>
    public static string Titre => $"{Nom} {Version}";

    /// <summary>
    /// Dossier des données du logiciel (base, paramètres, cache des vignettes) :
    /// C:\Users\…\AppData\Local\ArchiThèque. Rien n'est jamais écrit dans la bibliothèque.
    /// </summary>
    public static string DossierDonnees => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Nom);
}
