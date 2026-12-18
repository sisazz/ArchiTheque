using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace ArchiTheque.Core;

/// <summary>Résultat d'une indexation, présenté à l'utilisateur sous forme de rapport.</summary>
public sealed class RapportIndexation
{
    public required string Racine { get; init; }
    public int FichiersAnalyses { get; set; }
    public int Nouveaux { get; set; }
    public int MisAJour { get; set; }
    public int Inchanges { get; set; }

    /// <summary>Fichiers déjà connus, rattachés à cette racine plus large et reclassés.</summary>
    public int Reclasses { get; set; }

    /// <summary>Nombre de matériaux PBR reconnus dans le dossier.</summary>
    public int Materiaux { get; set; }

    /// <summary>Vrai si des versions Revit ont été lues ou des matériaux PBR regroupés autrement.</summary>
    public bool MetadonneesModifiees { get; set; }

    /// <summary>Vrai si l'indexation a changé quelque chose (pour éviter un rechargement inutile).</summary>
    public bool AChange => Nouveaux + MisAJour + Reclasses + Introuvables.Count > 0 || MetadonneesModifiees;
    public List<(string Chemin, MotifExclusion Motif)> Ignores { get; } = [];
    public List<string> Erreurs { get; } = [];
    public IReadOnlyList<string> Introuvables { get; set; } = [];
    public IReadOnlyDictionary<Section, int> ParSection { get; set; } = new Dictionary<Section, int>();
    public IReadOnlyList<GroupeDoublons> Doublons { get; set; } = [];
    public TimeSpan Duree { get; set; }

    /// <summary>Nombre de fichiers indexés lors de ce scan (nouveaux + modifiés + inchangés).</summary>
    public int Indexes => Nouveaux + MisAJour + Inchanges;

    /// <summary>Met le rapport en forme, en texte lisible, dans la langue choisie.</summary>
    public string EnTexte()
    {
        var t = new StringBuilder();
        t.AppendLine(Textes.T("Rapport.Titre", DateTime.Now.ToString("g", Textes.Culture)));
        t.AppendLine(Textes.T("Rapport.Dossier", Racine));
        t.AppendLine(Textes.T("Rapport.Duree", Duree.TotalSeconds));
        t.AppendLine();

        t.AppendLine(Textes.T("Rapport.Analyses", FichiersAnalyses));
        t.AppendLine(Textes.T("Rapport.Indexes", Indexes, Nouveaux, MisAJour, Inchanges));
        t.AppendLine(Textes.T("Rapport.Ignores", Ignores.Count));
        if (Reclasses > 0)
            t.AppendLine(Textes.T("Rapport.Reclasses", Reclasses));
        if (Erreurs.Count > 0)
            t.AppendLine(Textes.T("Rapport.Illisibles", Erreurs.Count));
        if (Materiaux > 0)
            t.AppendLine(Textes.T("Rapport.Materiaux", Materiaux));
        t.AppendLine();

        t.AppendLine(Textes.T("Rapport.Repartition"));
        t.AppendLine(Textes.T("Rapport.NoteDwg"));
        foreach (var section in Enum.GetValues<Section>())
            t.AppendLine($"  {section.Libelle(),-12} {ParSection.GetValueOrDefault(section),5}");
        t.AppendLine();

        t.AppendLine(Textes.T("Rapport.Doublons", Doublons.Count));
        foreach (var groupe in Doublons)
        {
            t.AppendLine(Textes.T("Rapport.GroupeDoublons", groupe.Chemins.Count, Textes.Taille(groupe.Taille)));
            foreach (var chemin in groupe.Chemins)
                t.AppendLine($"      {CheminLisible(chemin)}");
        }
        t.AppendLine();

        t.AppendLine(Textes.T("Rapport.Introuvables", Introuvables.Count));
        foreach (var chemin in Introuvables)
            t.AppendLine($"  {chemin}");
        t.AppendLine();

        t.AppendLine(Textes.T("Rapport.IgnoresTitre", Ignores.Count));
        foreach (var groupe in Ignores.GroupBy(i => i.Motif).OrderBy(g => g.Key))
        {
            t.AppendLine($"  {LibelleMotif(groupe.Key)} : {groupe.Count()}");
            foreach (var (chemin, _) in groupe.OrderBy(i => i.Chemin, StringComparer.CurrentCultureIgnoreCase))
                t.AppendLine($"      {chemin}");
        }

        if (Erreurs.Count > 0)
        {
            t.AppendLine();
            t.AppendLine(Textes.T("Rapport.FichiersIllisibles", Erreurs.Count));
            foreach (var erreur in Erreurs)
                t.AppendLine($"  {erreur}");
        }
        return t.ToString();
    }

    // Les doublons peuvent venir d'une autre racine : on raccourcit le chemin quand il est sous la racine actuelle.
    private string CheminLisible(string chemin) =>
        chemin.StartsWith(Racine + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? chemin[(Racine.Length + 1)..]
            : chemin;

    private static string LibelleMotif(MotifExclusion motif) => Textes.T(motif switch
    {
        MotifExclusion.TypeIgnore => "Motif.TypeIgnore",
        MotifExclusion.CopieSauvegardeRevit => "Motif.Sauvegarde",
        _ => "Motif.NonPrisEnCharge",
    });
}

/// <summary>
/// Parcourt un dossier, classe chaque fichier et enregistre ses métadonnées en base.
/// L'indexeur LIT les fichiers ; il ne les déplace, ne les renomme et ne les modifie jamais.
/// Relancer l'indexation est sans risque : les fichiers déjà connus ne sont pas recréés.
/// </summary>
public sealed class Indexeur
{
    private readonly BaseDeDonnees _base;
    private readonly RegleClassement _regles;

    public Indexeur(BaseDeDonnees baseDeDonnees, RegleClassement? regles = null)
    {
        _base = baseDeDonnees;
        _regles = regles ?? new RegleClassement();
    }

    /// <summary>Indexe tout le contenu de <paramref name="dossier"/> (sous-dossiers compris).</summary>
    public RapportIndexation Indexer(string dossier)
    {
        var chrono = Stopwatch.StartNew();
        var racine = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dossier));
        if (!Directory.Exists(racine))
            throw new DirectoryNotFoundException(Textes.T("Erreur.DossierInexistant", racine));

        var rapport = new RapportIndexation { Racine = racine };
        var maintenant = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        var connues = _base.ChargerRessources(racine);

        // Fichiers cachés et fichiers système (Thumbs.db, desktop.ini…) sautés ; dossiers inaccessibles ignorés.
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        };

        _base.EnTransaction(() =>
        {
            foreach (var chemin in Directory.EnumerateFiles(racine, "*", options))
            {
                rapport.FichiersAnalyses++;
                var relatif = Path.GetRelativePath(racine, chemin);

                var exclusion = _regles.Exclusion(chemin);
                if (exclusion is not null)
                {
                    rapport.Ignores.Add((relatif, exclusion.Value));
                    continue;
                }

                try
                {
                    var info = new FileInfo(chemin);
                    var dateTicks = info.LastWriteTimeUtc.Ticks;

                    if (connues.TryGetValue(chemin, out var connue))
                    {
                        // Le fichier avait été indexé depuis un sous-dossier (ex. « ressources\illustrator ») :
                        // on le rattache à la racine plus large, et son classement est recalculé.
                        // Dans le cas inverse (racine connue plus large), on garde la racine existante.
                        if (EstDans(connue.Racine, racine))
                        {
                            _base.ChangerRacine(connue.Id, racine, relatif, _regles.Sections(relatif));
                            rapport.Reclasses++;
                        }

                        // Même taille et même date : inutile de recalculer l'empreinte.
                        if (connue.Taille == info.Length && connue.DateModificationTicks == dateTicks)
                        {
                            _base.MarquerVue(connue.Id, maintenant);
                            rapport.Inchanges++;
                            // Fichier indexé avant le jalon J3 : on cherche sa version Revit une fois.
                            if (!connue.VersionLue && InfosRevit.EstPrisEnCharge(chemin))
                            {
                                _base.DefinirVersionRevit(connue.Id, InfosRevit.LireVersion(chemin));
                                rapport.MetadonneesModifiees = true;
                            }
                        }
                        else
                        {
                            _base.MettreAJour(connue.Id, info.Length, dateTicks, Empreinte.Calculer(chemin), maintenant);
                            rapport.MisAJour++;
                            if (InfosRevit.EstPrisEnCharge(chemin))
                                _base.DefinirVersionRevit(connue.Id, InfosRevit.LireVersion(chemin));
                        }
                    }
                    else
                    {
                        var id = _base.Inserer(racine, chemin, relatif, info.Length, dateTicks,
                            Empreinte.Calculer(chemin), _regles.Sections(relatif), maintenant);
                        rapport.Nouveaux++;
                        if (InfosRevit.EstPrisEnCharge(chemin))
                            _base.DefinirVersionRevit(id, InfosRevit.LireVersion(chemin));
                    }
                }
                catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
                {
                    rapport.Erreurs.Add($"{relatif} : {erreur.Message}");
                }
            }

            rapport.Introuvables = _base.MarquerIntrouvables(racine, maintenant);

            // Le dossier sera revérifié à chaque ouverture (décision 2d) ; on regroupe les matériaux PBR.
            _base.AjouterDossierSuivi(racine);
            rapport.Materiaux = _base.MettreAJourGroupesPbr(racine, out var groupesModifies);
            rapport.MetadonneesModifiees |= groupesModifies;
        });

        rapport.ParSection = _base.CompterParSection(racine);
        rapport.Doublons = _base.Doublons();
        rapport.Duree = chrono.Elapsed;
        return rapport;
    }

    /// <summary>Vrai si <paramref name="chemin"/> est situé à l'intérieur de <paramref name="dossier"/> (strictement).</summary>
    private static bool EstDans(string chemin, string dossier) =>
        chemin.StartsWith(dossier + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
