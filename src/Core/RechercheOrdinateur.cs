using System.Diagnostics;

namespace ArchiTheque.Core;

/// <summary>Un fichier Revit ou AutoCAD trouvé sur l'ordinateur.</summary>
/// <param name="EnDouble">Même nom et même taille qu'un fichier trouvé plus haut dans la liste.</param>
public sealed record FichierTrouve(string Chemin, long Taille, Section Section, bool EnDouble);

/// <summary>Un fichier déjà enregistré dans ArchiThèque (l'empreinte peut être vide si elle n'est pas connue).</summary>
public sealed record FichierConnu(string Nom, long Taille, string Empreinte);

/// <summary>Résultat d'une recherche. <paramref name="Masques"/> : fichiers déjà enregistrés ou fournis par Autodesk.</summary>
public sealed record ResultatRecherche(IReadOnlyList<FichierTrouve> Fichiers, int Masques);

/// <summary>
/// Recherche sur l'ordinateur (disques ou dossiers choisis) des fichiers Revit et AutoCAD que la bibliothèque
/// pourrait accueillir. La recherche est en lecture seule : les originaux ne sont jamais déplacés ni modifiés.
/// </summary>
public static class RechercheOrdinateur
{
    // Dossiers sans intérêt, ignorés quand on les rencontre directement sous la racine d'un lecteur.
    private static readonly string[] NomsSousRacineIgnores =
    [
        "Windows", "Windows.old", "Program Files", "Program Files (x86)", "ProgramData",
        "$Recycle.Bin", "System Volume Information", "Recovery", "PerfLogs", "MSOCache",
        "Autodesk", // dossier d'installation des logiciels Autodesk (C:\Autodesk)
    ];

    private static readonly EnumerationOptions OptionsEnumeration = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        RecurseSubdirectories = false,
    };

    /// <summary>Clé « nom + taille » (nom en minuscules) qui sert à reconnaître un fichier déjà connu.</summary>
    public static string Cle(string nomFichier, long taille) =>
        nomFichier.ToLowerInvariant() + "|" + taille;

    /// <summary>
    /// Clés « nom + taille » des fichiers fournis avec Revit et AutoCAD (familles, matériaux, exemples…), lues dans
    /// les dossiers d'installation d'Autodesk. Elles servent à reconnaître leurs copies ailleurs sur l'ordinateur.
    /// </summary>
    /// <param name="dossiers">Dossiers à lire ; ceux de l'installation habituelle si absent.</param>
    public static IReadOnlySet<string> FichiersAutodesk(IEnumerable<string>? dossiers = null)
    {
        string Dossier(Environment.SpecialFolder parent, string nom) => Path.Combine(Environment.GetFolderPath(parent), nom);
        dossiers ??=
        [
            Dossier(Environment.SpecialFolder.CommonApplicationData, "Autodesk"),
            Dossier(Environment.SpecialFolder.ProgramFiles, "Autodesk"),
            Dossier(Environment.SpecialFolder.CommonProgramFiles, "Autodesk Shared"),
            Dossier(Environment.SpecialFolder.CommonProgramFilesX86, "Autodesk Shared"),
        ];
        var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var cles = new HashSet<string>();
        foreach (var dossier in dossiers.Where(Directory.Exists))
        {
            try
            {
                foreach (var fichier in new DirectoryInfo(dossier).EnumerateFiles("*", options))
                    if (RangementTelechargement.SectionSelonExtension(fichier.Name) is Section.Revit or Section.AutoCAD)
                        cles.Add(Cle(fichier.Name, fichier.Length));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Dossier illisible : on fait sans.
            }
        }
        return cles;
    }

    /// <summary>
    /// Vrai si le fichier est déjà dans la bibliothèque, même sous un autre nom : parmi les fichiers de même taille,
    /// on compare le contenu (empreinte). Si le contenu ne peut pas être lu, le même nom suffit.
    /// </summary>
    private static bool EstConnu(FileInfo fichier, ILookup<long, FichierConnu> connus)
    {
        var candidats = connus[fichier.Length].ToList();
        if (candidats.Count == 0) return false;
        var memeNom = candidats.Where(c => c.Nom.Equals(fichier.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        // Fichier OneDrive « en ligne seulement » : le lire le téléchargerait, on s'en tient au nom.
        const FileAttributes enLigne = (FileAttributes)0x400000 | FileAttributes.Offline;
        if ((fichier.Attributes & enLigne) != 0) return memeNom.Count > 0;
        if (memeNom.Any(c => c.Empreinte.Length == 0)) return true;
        try
        {
            var empreinte = Empreinte.Calculer(fichier.FullName);
            return candidats.Any(c => c.Empreinte.Equals(empreinte, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return memeNom.Count > 0;
        }
    }

    /// <summary>
    /// Parcourt les racines (disques ou dossiers) et renvoie les fichiers Revit et AutoCAD utiles, triés par
    /// dossier puis par nom. Un dossier illisible est sauté ; en cas d'annulation, on renvoie ce qui est déjà trouvé.
    /// Les fichiers déjà enregistrés et ceux fournis par Autodesk ne sont pas dans la liste, seulement comptés.
    /// </summary>
    public static ResultatRecherche Chercher(
        IEnumerable<string> racines,
        IReadOnlyList<string> dossiersSuivis,
        IEnumerable<FichierConnu> dejaConnus,
        IReadOnlySet<string> clesAutodesk,
        Action<string, int>? progression = null,
        CancellationToken annulation = default)
    {
        var exclus = DossiersExclus();
        var connus = dejaConnus.ToLookup(c => c.Taille);
        var masques = 0;
        var trouves = new List<(string Chemin, long Taille, Section Section)>();
        var cheminsVus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var dossiersVus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var chrono = Stopwatch.StartNew();
        long dernierRapport = -1000;

        foreach (var racine in racines)
        {
            if (annulation.IsCancellationRequested) break;
            string racineComplete;
            try { racineComplete = Path.TrimEndingDirectorySeparator(Path.GetFullPath(racine)); }
            catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { continue; }

            // Une racine située dans une bibliothèque suivie ne donne rien : ces fichiers y sont déjà.
            if (RangementTelechargement.BibliothequeContenant(racineComplete, dossiersSuivis) is not null) continue;
            if (!Directory.Exists(racineComplete)) continue;

            var pile = new Stack<string>();
            pile.Push(racineComplete);
            while (pile.Count > 0)
            {
                if (annulation.IsCancellationRequested) break;
                var dossier = pile.Pop();
                if (!dossiersVus.Add(dossier)) continue;

                if (progression is not null && chrono.ElapsedMilliseconds - dernierRapport >= 100)
                {
                    dernierRapport = chrono.ElapsedMilliseconds;
                    progression(dossier, trouves.Count);
                }

                try
                {
                    foreach (var entree in new DirectoryInfo(dossier).EnumerateFileSystemInfos("*", OptionsEnumeration))
                    {
                        if (annulation.IsCancellationRequested) break;
                        if (entree is DirectoryInfo sousDossier)
                        {
                            if (DoitEtreSaute(sousDossier, exclus, dossiersSuivis)) continue;
                            pile.Push(sousDossier.FullName);
                        }
                        else if (entree is FileInfo fichier)
                        {
                            // L'extension d'abord : c'est le test le plus rapide.
                            var section = RangementTelechargement.SectionSelonExtension(fichier.Name);
                            if (section is not (Section.Revit or Section.AutoCAD)) continue;
                            if (fichier.Name.StartsWith("._", StringComparison.Ordinal)) continue;
                            if (!RangementTelechargement.EstUtile(fichier.FullName)) continue;
                            if (!cheminsVus.Add(fichier.FullName)) continue;
                            if (clesAutodesk.Contains(Cle(fichier.Name, fichier.Length)) || EstConnu(fichier, connus))
                            {
                                masques++;
                                continue;
                            }
                            trouves.Add((fichier.FullName, fichier.Length, section.Value));
                        }
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // Dossier illisible : on passe au suivant.
                }
            }
        }

        // Tri par dossier puis par nom ; les doubles sont repérés après ce tri : le premier n'en est pas un.
        var comparateur = StringComparer.CurrentCultureIgnoreCase;
        var tries = trouves
            .OrderBy(t => Path.GetDirectoryName(t.Chemin) ?? "", comparateur)
            .ThenBy(t => Path.GetFileName(t.Chemin), comparateur)
            .ToList();

        var dejaRencontres = new HashSet<string>();
        var resultat = new List<FichierTrouve>(tries.Count);
        foreach (var (chemin, taille, section) in tries)
        {
            var enDouble = !dejaRencontres.Add(Cle(Path.GetFileName(chemin), taille));
            resultat.Add(new FichierTrouve(chemin, taille, section, enDouble));
        }
        return new ResultatRecherche(resultat, masques);
    }

    /// <summary>
    /// Copie le fichier sans écraser, puis vérifie que la copie est identique (empreinte SHA-256).
    /// Si ce n'est pas le cas, la copie qu'on vient de créer est supprimée. L'original n'est jamais touché.
    /// </summary>
    public static string CopierEtVerifier(string source, string dossierDestination)
    {
        var copie = RangementTelechargement.CopierSansEcraser(source, dossierDestination);
        bool identique;
        try { identique = Empreinte.Calculer(source) == Empreinte.Calculer(copie); }
        catch
        {
            SupprimerCopie(copie);
            throw;
        }
        if (!identique)
        {
            SupprimerCopie(copie);
            throw new IOException($"La copie de « {Path.GetFileName(source)} » est différente de l'original ; elle a été supprimée.");
        }
        return copie;
    }

    private static void SupprimerCopie(string copie)
    {
        try { File.Delete(copie); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>Dossiers système ou propres à ArchiThèque, qu'on ne parcourt jamais quand on les rencontre.</summary>
    private static List<string> DossiersExclus()
    {
        var liste = new List<string>();
        void Ajouter(string? chemin)
        {
            if (string.IsNullOrWhiteSpace(chemin)) return;
            try { liste.Add(Path.TrimEndingDirectorySeparator(Path.GetFullPath(chemin))); }
            catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { }
        }

        Ajouter(InfosApplication.DossierDonnees);
        Ajouter(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        Ajouter(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        Ajouter(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
        Ajouter(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
        Ajouter(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)); // AppData\Roaming
        Ajouter(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)); // AppData\Local
        var profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(profil)) Ajouter(Path.Combine(profil, "AppData"));
        return liste;
    }

    private static bool DoitEtreSaute(DirectoryInfo dossier, List<string> exclus, IReadOnlyList<string> dossiersSuivis)
    {
        // Les raccourcis (jonctions, liens symboliques) ne sont jamais suivis. Les dossiers OneDrive
        // portent l'attribut « ReparsePoint » sans cible : ils sont parcourus normalement.
        if (dossier.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            try { if (dossier.LinkTarget is not null) return true; }
            catch (IOException) { return true; }
        }

        var complet = Path.TrimEndingDirectorySeparator(dossier.FullName);
        if (exclus.Any(e => string.Equals(e, complet, StringComparison.OrdinalIgnoreCase))) return true;
        if (RangementTelechargement.BibliothequeContenant(complet, dossiersSuivis) is not null) return true;

        // Dossiers système placés directement sous la racine d'un lecteur.
        var parent = Path.GetDirectoryName(complet);
        if (parent is not null && Path.GetPathRoot(complet) is { } racineLecteur
            && string.Equals(Path.TrimEndingDirectorySeparator(parent), Path.TrimEndingDirectorySeparator(racineLecteur), StringComparison.OrdinalIgnoreCase)
            && NomsSousRacineIgnores.Contains(dossier.Name, StringComparer.OrdinalIgnoreCase))
            return true;
        return false;
    }
}
