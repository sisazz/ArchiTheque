namespace ArchiTheque.Core;

/// <summary>
/// Préparation des fichiers téléchargés depuis un site (BiblioCAD) avant de les ranger dans la bibliothèque :
/// extraction des .zip, tri des fichiers utiles, suggestion d'un dossier de destination, copie sans écraser.
/// Les fichiers déjà présents dans la bibliothèque ne sont jamais modifiés.
/// </summary>
public static class RangementTelechargement
{
    private static readonly HashSet<string> ExtensionsRevit = new(StringComparer.OrdinalIgnoreCase) { ".rfa", ".rvt", ".adsklib" };
    private static readonly HashSet<string> ExtensionsImages = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".tif", ".tiff", ".psd", ".ai", ".svg" };

    /// <summary>Dossier de travail où arrivent les téléchargements, avant rangement.</summary>
    public static string DossierTemporaire => Path.Combine(InfosApplication.DossierDonnees, "telechargements");

    /// <summary>
    /// Renvoie les fichiers que la bibliothèque sait afficher. Un .zip est d'abord extrait dans
    /// <paramref name="dossierExtraction"/> ; les autres types de fichiers sont laissés de côté.
    /// </summary>
    public static IReadOnlyList<string> FichiersUtiles(string fichierTelecharge, string dossierExtraction)
    {
        if (string.Equals(Path.GetExtension(fichierTelecharge), ".zip", StringComparison.OrdinalIgnoreCase))
        {
            ExtractionZip.Extraire(fichierTelecharge, dossierExtraction);
            return Directory.EnumerateFiles(dossierExtraction, "*", SearchOption.AllDirectories)
                .Where(f => EstUtile(f) && !EstFichierMac(f))
                .Order(StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }
        return EstUtile(fichierTelecharge) ? [fichierTelecharge] : [];
    }

    /// <summary>
    /// Fichiers utiles parmi des éléments glissés depuis l'Explorateur : fichiers, .zip (chacun extrait dans son
    /// propre sous-dossier de <paramref name="dossierTravail"/>) et dossiers (tout leur contenu). Sans doublon.
    /// </summary>
    public static IReadOnlyList<string> FichiersUtiles(IEnumerable<string> elementsDeposes, string dossierTravail)
    {
        var resultat = new List<string>();
        var numero = 0;
        foreach (var element in elementsDeposes)
        {
            if (Directory.Exists(element))
            {
                foreach (var fichier in Directory.EnumerateFiles(element, "*", SearchOption.AllDirectories)
                             .Order(StringComparer.CurrentCultureIgnoreCase))
                    resultat.AddRange(FichiersUtiles(fichier, Path.Combine(dossierTravail, $"extrait-{++numero}")));
            }
            else if (File.Exists(element))
                resultat.AddRange(FichiersUtiles(element, Path.Combine(dossierTravail, $"extrait-{++numero}")));
        }
        return resultat.Where(f => !EstFichierMac(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Fichiers parasites ajoutés par un Mac dans les .zip (« __MACOSX/… », « ._nom.jpg ») : jamais gardés.</summary>
    private static bool EstFichierMac(string fichier) =>
        Path.GetFileName(fichier).StartsWith("._", StringComparison.Ordinal)
        || fichier.Replace('\\', '/').Contains("/__MACOSX/", StringComparison.OrdinalIgnoreCase);

    /// <summary>Vrai si ArchiThèque indexe ce type de fichier (et si ce n'est pas une copie de sauvegarde).</summary>
    public static bool EstUtile(string fichier) => new RegleClassement().Exclusion(fichier) is null;

    /// <summary>Section visée d'après l'extension, ou <c>null</c> si aucune ne convient (« À classer »).</summary>
    public static Section? SectionSelonExtension(string fichier)
    {
        var extension = Path.GetExtension(fichier);
        if (ExtensionsRevit.Contains(extension)) return Section.Revit;
        if (string.Equals(extension, ".dwg", StringComparison.OrdinalIgnoreCase)) return Section.AutoCAD;
        if (ExtensionsImages.Contains(extension)) return Section.Illustrator;
        return null;
    }

    /// <summary>
    /// Suggère un dossier de destination : le dossier principal d'une bibliothèque suivie qui correspond à la
    /// section du fichier (ex. « revit » pour un .rfa, « bibliothèques autocad » pour un .dwg).
    /// À défaut, la racine de la première bibliothèque suivie. <c>null</c> s'il n'y en a aucune.
    /// </summary>
    public static string? SuggererDossier(string fichier, IReadOnlyList<string> dossiersSuivis, RegleClassement? regles = null)
    {
        regles ??= new RegleClassement();
        var section = SectionSelonExtension(fichier);
        var extension = Path.GetExtension(fichier);

        if (section is not null)
        {
            foreach (var racine in dossiersSuivis.Where(Directory.Exists))
            {
                foreach (var sousDossier in Directory.EnumerateDirectories(racine).Order(StringComparer.CurrentCultureIgnoreCase))
                {
                    // On demande aux règles habituelles dans quelle section irait un fichier rangé là.
                    var relatif = Path.Combine(Path.GetFileName(sousDossier), "x" + extension);
                    if (regles.Sections(relatif)[0] == section)
                        return sousDossier;
                }
            }
        }
        return dossiersSuivis.FirstOrDefault(Directory.Exists);
    }

    /// <summary>Bibliothèque suivie qui contient ce dossier, ou <c>null</c> s'il est en dehors.</summary>
    public static string? BibliothequeContenant(string dossier, IReadOnlyList<string> dossiersSuivis)
    {
        var complet = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dossier));
        return dossiersSuivis.FirstOrDefault(racine =>
        {
            var r = Path.TrimEndingDirectorySeparator(Path.GetFullPath(racine));
            return string.Equals(complet, r, StringComparison.OrdinalIgnoreCase)
                || complet.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        });
    }

    /// <summary>
    /// Copie le fichier dans le dossier choisi sans jamais écraser : si le nom existe déjà,
    /// « nom (2).ext », « nom (3).ext »… Renvoie le chemin du fichier créé.
    /// </summary>
    public static string CopierSansEcraser(string source, string dossierDestination)
    {
        Directory.CreateDirectory(dossierDestination);
        var nom = Path.GetFileNameWithoutExtension(source);
        var extension = Path.GetExtension(source);
        var cible = Path.Combine(dossierDestination, nom + extension);
        for (int n = 2; File.Exists(cible); n++)
            cible = Path.Combine(dossierDestination, $"{nom} ({n}){extension}");
        File.Copy(source, cible, overwrite: false);
        return cible;
    }
}
