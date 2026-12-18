namespace ArchiTheque.Core;

/// <summary>
/// Construit la commande envoyée à AutoCAD pour insérer un bloc (jalon J6).
/// On passe par une petite expression AutoLISP, plus sûre qu'une ligne de commande brute :
/// les chemins contenant des espaces y sont correctement protégés.
/// L'insertion se fait à l'échelle 1, sans rotation ; l'utilisateur clique le point d'insertion.
/// </summary>
public static class CommandeAutoCAD
{
    /// <summary>Nom du bloc tel qu'AutoCAD le crée à partir d'un fichier : son nom sans extension.</summary>
    public static string NomBloc(string chemin) => Path.GetFileNameWithoutExtension(chemin);

    /// <param name="chemin">Fichier .dwg à insérer.</param>
    /// <param name="blocExiste">
    /// Vrai si un bloc du même nom existe déjà dans le dessin : on insère alors ce bloc par son nom,
    /// sans le redéfinir (le dessin ouvert n'est jamais modifié sans qu'on le demande).
    /// </param>
    public static string Insertion(string chemin, bool blocExiste)
    {
        var source = blocExiste ? NomBloc(chemin) : chemin.Replace('\\', '/');
        // « pause » laisse l'utilisateur cliquer le point d'insertion ; l'espace final valide la ligne.
        return $"(command \"_.-INSERT\" \"{Proteger(source)}\" \"_S\" 1 \"_R\" 0 pause) ";
    }

    /// <summary>Protège les caractères spéciaux d'une chaîne AutoLISP (guillemets et barres obliques inverses).</summary>
    private static string Proteger(string texte) => texte.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
