using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using ArchiTheque.App.Services;
using ArchiTheque.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ArchiTheque.App.ViewModels;

/// <summary>Une entrée du filtre « Type » : une extension, ou « Tous les types » (Extension vide).</summary>
public sealed record FiltreType(string Extension, string Libelle)
{
    public override string ToString() => Libelle;
}

/// <summary>
/// Logique de la fenêtre principale : arbre (Favoris, Nouveautés, sections, dossiers virtuels), recherche,
/// filtre par type, sélection, fiche modifiable, rangement et actualisation.
/// Les fichiers ne sont jamais modifiés : seules les informations en base changent.
/// </summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly FiltreType _tousLesTypes = new("", Textes.T("App.TousLesTypes"));
    private readonly ServiceVignettes _vignettes = new();
    private List<ElementViewModel> _tous = [];
    private Dictionary<long, Dossier> _dossiers = [];

    /// <summary>Tous les éléments affichables (pour la fenêtre « Partager des éléments »).</summary>
    public IReadOnlyList<ElementViewModel> TousLesElements => _tous;

    /// <summary>Dossiers virtuels, par identifiant (pour la fenêtre « Partager des éléments »).</summary>
    public IReadOnlyDictionary<long, Dossier> DossiersVirtuels => _dossiers;

    /// <summary>Clés des nœuds qui n'affichent pas le contenu de leurs sous-dossiers (réglage enregistré).</summary>
    private IReadOnlySet<string> _sousDossiersMasques = new HashSet<string>();

    public MainViewModel(Parametres parametres)
    {
        Parametres = parametres;
        _tailleVignettes = parametres.TailleVignettes;
        _attenteRecherche = Minuterie(200, Filtrer);
        _attenteTaille = Minuterie(500, () => parametres.Enregistrer());
    }

    /// <summary>Attend une courte pause dans la frappe avant de chercher, plutôt que de chercher à chaque lettre.</summary>
    private readonly DispatcherTimer _attenteRecherche;

    /// <summary>Enregistre la taille des vignettes une fois le curseur arrêté, et non à chaque cran.</summary>
    private readonly DispatcherTimer _attenteTaille;

    /// <summary>Minuterie qui n'agit qu'une fois, après le délai.</summary>
    private static DispatcherTimer Minuterie(int millisecondes, Action action)
    {
        var minuterie = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(millisecondes) };
        minuterie.Tick += (_, _) => { minuterie.Stop(); action(); };
        return minuterie;
    }

    private static void Relancer(DispatcherTimer minuterie)
    {
        minuterie.Stop();
        minuterie.Start();
    }

    public Parametres Parametres { get; }

    /// <summary>Clé du nœud à sélectionner au premier chargement (après un changement de langue).</summary>
    public string? CleInitiale { get; init; }

    /// <summary>Les fichiers ajoutés après cette date apparaissent dans « Nouveautés ».</summary>
    public DateTime DebutNouveautes { get; init; } = DateTime.UtcNow;

    public ObservableCollection<NoeudViewModel> Racines { get; } = [];
    public ObservableCollection<FiltreType> Types { get; } = [];
    public ListeAffichee<ElementViewModel> ElementsAffiches { get; } = [];

    [ObservableProperty]
    private NoeudViewModel? _noeudSelectionne;

    [ObservableProperty]
    private string _texteRecherche = "";

    [ObservableProperty]
    private FiltreType? _typeSelectionne;

    /// <summary>Élément dont la fiche est affichée (le dernier cliqué).</summary>
    [ObservableProperty]
    private ElementViewModel? _elementSelectionne;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TailleCase))]
    private double _tailleVignettes;

    /// <summary>Place d'un élément dans la galerie : la vignette, ses marges et deux lignes de nom.</summary>
    public Size TailleCase => new(TailleVignettes + 20, TailleVignettes + 60);

    [ObservableProperty]
    private string _texteCompte = "";

    /// <summary>État de l'actualisation, affiché sous l'arbre (« Bibliothèque à jour »…).</summary>
    [ObservableProperty]
    private string _texteEtat = "";

    [ObservableProperty]
    private bool _baseVide = true;

    [ObservableProperty]
    private bool _indexationEnCours;

    private bool _miseAJourFiltres;

    partial void OnNoeudSelectionneChanged(NoeudViewModel? oldValue, NoeudViewModel? newValue)
    {
        // Changer de « portée » (autre section, Favoris…) remet le filtre « Type » à zéro.
        if (Portee(oldValue) != Portee(newValue)) ReconstruireTypes();
        else Filtrer();
        MettreAJourRetrait();
    }

    private static string? Portee(NoeudViewModel? noeud) => noeud is null ? null : noeud.EstSpecial ? noeud.Cle : noeud.Section.ToString();

    partial void OnTexteRechercheChanged(string value) => Relancer(_attenteRecherche);
    partial void OnTypeSelectionneChanged(FiltreType? value) { if (!_miseAJourFiltres) Filtrer(); }

    partial void OnTailleVignettesChanged(double value)
    {
        Parametres.TailleVignettes = value;
        Relancer(_attenteTaille);
    }

    // =============================================================================================
    //  Chargement
    // =============================================================================================

    /// <summary>Tout ce que la fenêtre principale affiche, tel que lu dans la base.</summary>
    private sealed record Contenu(IReadOnlyList<RessourceResume> Ressources, IReadOnlyList<Dossier> Dossiers,
        IReadOnlyList<string> Tags, IReadOnlySet<string> Masques);

    private static Contenu LireContenu(BaseDeDonnees baseDeDonnees) => new(
        baseDeDonnees.ListerRessources(), baseDeDonnees.ListerDossiers(),
        baseDeDonnees.ListerTags(), baseDeDonnees.ListerSousDossiersMasques());

    /// <summary>Lit la base (ressources, dossiers, tags), met à jour l'arbre et la galerie.</summary>
    public void Charger()
    {
        Contenu contenu;
        using (var baseDeDonnees = OuvrirBase())
            contenu = LireContenu(baseDeDonnees);
        Afficher(contenu);
    }

    /// <summary>
    /// Comme <see cref="Charger"/>, mais la lecture se fait en arrière-plan : la fenêtre reste utilisable.
    /// Si l'utilisateur modifie quelque chose pendant la lecture, on relit, pour ne pas afficher un état dépassé.
    /// </summary>
    private async Task ChargerAsync()
    {
        Contenu contenu;
        int avant;
        do
        {
            avant = _ouverturesBase;
            contenu = await Task.Run(() =>
            {
                using var baseDeDonnees = OuvrirBaseEnArrierePlan();
                return LireContenu(baseDeDonnees);
            });
        } while (avant != _ouverturesBase);
        Afficher(contenu);
    }

    private void Afficher(Contenu contenu)
    {
        // Ne sont affichés ni les fichiers introuvables, ni les maps secondaires d'un matériau PBR.
        _dossiers = contenu.Dossiers.ToDictionary(d => d.Id);
        _sousDossiersMasques = contenu.Masques;
        var anciens = _tous.ToDictionary(e => e.Donnees.Id);
        _tous = contenu.Ressources.Where(r => !r.Introuvable && !r.EstMapSecondaire)
            .Select(r => new ElementViewModel(r, Parametres.VersionRevitInstallee, DemanderVignette)).ToList();
        foreach (var element in _tous)
        {
            element.ClassementTexte = DecrireClassement(element.Donnees);
            if (anciens.TryGetValue(element.Donnees.Id, out var ancien))
                element.ReprendreVignette(ancien);
        }
        BaseVide = _tous.Count == 0;
        RemplacerTousLesTags(contenu.Tags);

        ReconstruireArbre();
    }

    private void ReconstruireArbre()
    {
        var anciens = Racines.SelectMany(r => r.AvecDescendants()).ToList();
        var deplies = anciens.Where(n => n.EstDeplie).Select(n => n.Cle).ToHashSet();
        var cleSelection = NoeudSelectionne?.Cle ?? CleInitiale;

        var racines = new List<NoeudViewModel>
        {
            new(TypeNoeud.Favoris, default, null, Textes.T("Arbre.Favoris"), null),
            new(TypeNoeud.Recents, default, null, Textes.T("Arbre.Recents"), null),
            new(TypeNoeud.Nouveautes, default, null, Textes.T("Arbre.Nouveautes"), null),
        };
        var sousDossiers = _dossiers.Values.ToLookup(d => (d.Section, d.ParentId));
        // « À classer » vient juste sous « Nouveautés » (avant l'espace), puis les autres sections.
        foreach (var section in Enum.GetValues<Section>().OrderBy(s => s != Section.AClasser))
        {
            var racine = new NoeudViewModel(TypeNoeud.Section, section, null, section.Libelle(), null);
            AjouterEnfants(racine, sousDossiers);
            racines.Add(racine);
        }
        var tous = racines.SelectMany(r => r.AvecDescendants()).ToList();

        // Mêmes dossiers qu'avant (simple rangement, nouveau fichier…) : l'arbre affiché est gardé tel quel,
        // seuls les nombres changent. C'est beaucoup plus rapide que de le redessiner.
        if (NoeudSelectionne is { } actuel && anciens.Contains(actuel)
            && anciens.Select(Identite).SequenceEqual(tous.Select(Identite)))
        {
            Recompter(anciens);
            Filtrer();
            MettreAJourRetrait();
            return;
        }

        Recompter(tous);
        foreach (var noeud in tous)
            noeud.EstDeplie = deplies.Contains(noeud.Cle);
        Racines.Clear();
        foreach (var racine in racines)
            Racines.Add(racine);

        var selection = tous.FirstOrDefault(n => n.Cle == cleSelection) ?? tous.First(n => n.EstSection);
        for (var parent = selection.Parent; parent is not null; parent = parent.Parent)
            parent.EstDeplie = true;
        selection.EstSelectionne = true;
        NoeudSelectionne = selection;
    }

    private static (string, string, string?) Identite(NoeudViewModel noeud) => (noeud.Cle, noeud.Nom, noeud.Parent?.Cle);

    private static void AjouterEnfants(NoeudViewModel noeud, ILookup<(Section, long?), Dossier> sousDossiers)
    {
        foreach (var dossier in sousDossiers[(noeud.Section, noeud.DossierId)])
        {
            var enfant = new NoeudViewModel(TypeNoeud.Dossier, noeud.Section, dossier.Id, dossier.Nom, noeud);
            AjouterEnfants(enfant, sousDossiers);
            noeud.Enfants.Add(enfant);
        }
    }

    /// <summary>
    /// Met à jour le nombre et le réglage de chaque nœud. Les éléments ne sont parcourus qu'une fois : chacun
    /// compte pour sa section, son dossier et tous les dossiers qui contiennent celui-ci.
    /// </summary>
    private void Recompter(IReadOnlyList<NoeudViewModel> noeuds)
    {
        var sections = new Dictionary<Section, int>();
        var dossiers = new Dictionary<(Section, long), int>();
        foreach (var element in _tous)
            foreach (var (section, dossierId) in element.Donnees.Dossiers)
            {
                sections[section] = sections.GetValueOrDefault(section) + 1;
                for (var courant = dossierId; courant is not null && _dossiers.TryGetValue(courant.Value, out var d); courant = d.ParentId)
                    dossiers[(section, d.Id)] = dossiers.GetValueOrDefault((section, d.Id)) + 1;
            }

        foreach (var noeud in noeuds)
        {
            noeud.SousDossiersMasques = _sousDossiersMasques.Contains(noeud.Cle);
            noeud.Nombre = noeud.EstSpecial ? _tous.Count(e => EstDansNoeud(e, noeud, true))
                : noeud.DossierId is { } id ? dossiers.GetValueOrDefault((noeud.Section, id))
                : sections.GetValueOrDefault(noeud.Section);
        }
    }

    /// <summary>Vrai si l'élément se trouve dans ce nœud (et éventuellement dans ses sous-dossiers).</summary>
    private bool EstDansNoeud(ElementViewModel element, NoeudViewModel noeud, bool sousDossiersCompris)
    {
        switch (noeud.Type)
        {
            case TypeNoeud.Favoris: return element.Favori;
            case TypeNoeud.Recents: return Parametres.RecemmentUtilises.Contains(element.Donnees.Id);
            case TypeNoeud.Nouveautes: return element.Donnees.DateAjout > DebutNouveautes;
        }

        if (!element.Donnees.Dossiers.TryGetValue(noeud.Section, out var dossierId))
            return false;
        if (dossierId == noeud.DossierId)
            return true;
        if (!sousDossiersCompris || dossierId is null)
            return false;
        if (noeud.DossierId is null)
            return true;
        for (var courant = dossierId; courant is not null && _dossiers.TryGetValue(courant.Value, out var d); courant = d.ParentId)
            if (d.Id == noeud.DossierId)
                return true;
        return false;
    }

    /// <summary>Éléments concernés par la portée du nœud : toute sa section, ou tout Favoris / Nouveautés.</summary>
    private IEnumerable<ElementViewModel> ElementsDeLaPortee(NoeudViewModel noeud) =>
        noeud.EstSpecial
            ? _tous.Where(e => EstDansNoeud(e, noeud, true))
            : _tous.Where(e => e.Donnees.Dossiers.ContainsKey(noeud.Section));

    private string DecrireClassement(RessourceResume ressource) =>
        string.Join(", ", ressource.Sections.Select(section =>
        {
            var morceaux = new List<string>();
            for (var courant = ressource.Dossiers[section]; courant is not null && _dossiers.TryGetValue(courant.Value, out var d); courant = d.ParentId)
                morceaux.Insert(0, d.Nom);
            morceaux.Insert(0, section.Libelle());
            return string.Join(" › ", morceaux);
        }));

    private void RecompterSpeciaux()
    {
        foreach (var noeud in Racines.Where(n => n.EstSpecial))
            noeud.Nombre = _tous.Count(e => EstDansNoeud(e, noeud, true));
    }

    // =============================================================================================
    //  Filtres
    // =============================================================================================

    private void ReconstruireTypes()
    {
        _miseAJourFiltres = true;
        Types.Clear();
        Types.Add(_tousLesTypes);
        if (NoeudSelectionne is not null)
        {
            foreach (var groupe in ElementsDeLaPortee(NoeudSelectionne)
                         .GroupBy(e => e.Donnees.Extension)
                         .OrderByDescending(g => g.Count()).ThenBy(g => g.Key))
            {
                Types.Add(new FiltreType(groupe.Key, $"{groupe.Key} ({groupe.Count()})"));
            }
        }
        TypeSelectionne = _tousLesTypes;
        _miseAJourFiltres = false;
        Filtrer();
    }

    /// <summary>
    /// Sans recherche : le contenu du nœud, sous-dossiers compris (sauf si ce nœud les masque, réglage du clic droit). Avec une recherche : toute sa portée (décision J2b-1).
    /// La recherche porte sur le nom, l'emplacement, les tags et la description (décision J3-4).
    /// </summary>
    private void Filtrer()
    {
        _attenteRecherche.Stop();
        if (NoeudSelectionne is not { } noeud) return;

        var extension = TypeSelectionne?.Extension ?? "";
        var recherche = TexteRecherche.Trim();
        var comparaison = CultureInfo.CurrentCulture.CompareInfo;
        const CompareOptions options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        bool Contient(string texte) => comparaison.IndexOf(texte, recherche, options) >= 0;

        var candidats = recherche.Length == 0
            ? _tous.Where(e => EstDansNoeud(e, noeud, sousDossiersCompris: !noeud.SousDossiersMasques))
            : ElementsDeLaPortee(noeud);

        var resultat = candidats
            .Where(e => extension.Length == 0 || e.Donnees.Extension == extension)
            .Where(e => recherche.Length == 0 || Contient(e.Nom) || Contient(e.NomOrigine) || Contient(e.CheminRelatif)
                        || Contient(e.Description) || e.Tags.Any(Contient))
            .ToList();

        // « Récemment utilisés » : du plus récent au plus ancien.
        if (noeud.Type == TypeNoeud.Recents)
            resultat = resultat.OrderBy(e => Parametres.RecemmentUtilises.IndexOf(e.Donnees.Id)).ToList();

        var selectionPrecedente = ElementSelectionne;
        ElementsAffiches.Remplacer(resultat);

        TexteCompte = Textes.T(resultat.Count <= 1 ? "App.Element" : "App.Elements", resultat.Count);
        ElementSelectionne = selectionPrecedente is not null && resultat.Contains(selectionPrecedente) ? selectionPrecedente : null;
    }

    /// <summary>Appelé par un élément la première fois que sa vignette doit apparaître à l'écran.</summary>
    private void DemanderVignette(ElementViewModel element)
    {
        var interfaceUtilisateur = Application.Current.Dispatcher;
        _vignettes.Demander(element.Donnees, image =>
            interfaceUtilisateur.BeginInvoke(() => element.Vignette = image));
    }

    // =============================================================================================
    //  Sélection et fiche modifiable (jalon J3)
    // =============================================================================================

    private List<ElementViewModel> _selection = [];
    private bool _remplissageFiche;

    /// <summary>Tous les tags existants, proposés pendant la saisie.</summary>
    public ObservableCollection<string> TousLesTags { get; } = [];

    /// <summary>Tags des éléments sélectionnés (réunis s'il y en a plusieurs).</summary>
    public ObservableCollection<string> TagsSelection { get; } = [];

    [ObservableProperty]
    private bool _selectionUnique;

    [ObservableProperty]
    private bool _selectionMultiple;

    [ObservableProperty]
    private string _texteSelection = "";

    [ObservableProperty]
    private string _texteModifTous = "";

    /// <summary>
    /// Vrai quand la section « Paramètres » de la fiche est dépliée. L'état est gardé d'un élément à l'autre
    /// pendant la séance ; elle est repliée à chaque ouverture d'ArchiThèque.
    /// </summary>
    [ObservableProperty]
    private bool _parametresDeplies;

    [ObservableProperty]
    private string _descriptionEdition = "";

    [ObservableProperty]
    private string _sourceEdition = "";

    [ObservableProperty]
    private string _sourceAide = Textes.T("Fiche.SourceAide");

    [ObservableProperty]
    private string _nouveauTag = "";

    [ObservableProperty]
    private bool _favoriSelection;

    [ObservableProperty]
    private string _texteBoutonFavori = Textes.T("Fiche.Favori");

    /// <summary>Appelé par la fenêtre quand la sélection de la galerie change.</summary>
    public void DefinirSelection(IReadOnlyList<ElementViewModel> selection)
    {
        _selection = selection.ToList();
        RemplirFiche();
    }

    private void RemplirFiche()
    {
        _remplissageFiche = true;
        SelectionUnique = _selection.Count == 1;
        SelectionMultiple = _selection.Count > 1;
        TexteSelection = Textes.T("Fiche.Selection", _selection.Count);
        TexteModifTous = Textes.T("Fiche.ModifTous", _selection.Count);

        DescriptionEdition = SelectionUnique ? _selection[0].Description : "";
        var sources = _selection.Select(e => e.Source).Distinct().ToList();
        SourceEdition = sources.Count == 1 ? sources[0] : "";
        SourceAide = Textes.T(sources.Count > 1 ? "Fiche.ValeursDifferentes" : "Fiche.SourceAide");

        TagsSelection.Clear();
        foreach (var tag in _selection.SelectMany(e => e.Tags).Distinct(StringComparer.CurrentCultureIgnoreCase)
                     .Order(StringComparer.CurrentCultureIgnoreCase))
            TagsSelection.Add(tag);

        FavoriSelection = _selection.Count > 0 && _selection.All(e => e.Favori);
        TexteBoutonFavori = Textes.T(FavoriSelection ? "Fiche.RetirerFavori" : "Fiche.Favori");
        _remplissageFiche = false;
    }

    private IEnumerable<long> IdsSelection => _selection.Select(e => e.Donnees.Id);

    /// <summary>
    /// Donne un nouveau nom à l'élément, dans ArchiThèque seulement : le fichier sur le disque n'est pas renommé.
    /// Un nom vide, ou identique au nom d'origine, rétablit le nom du fichier.
    /// </summary>
    public void Renommer(ElementViewModel element, string nom)
    {
        var nouveau = nom.Trim();
        string? personnalise = nouveau.Length == 0 || nouveau == element.NomOrigine ? null : nouveau;
        if (personnalise != element.NomPersonnalise)
        {
            using (var baseDeDonnees = OuvrirBase())
                baseDeDonnees.DefinirNomPersonnalise(element.Donnees.Id, personnalise);
            element.NomPersonnalise = personnalise;
        }
    }

    /// <summary>Rétablit le nom du fichier comme nom affiché.</summary>
    [RelayCommand]
    private void RetablirNom(ElementViewModel? element)
    {
        if (element is not null)
            Renommer(element, "");
    }

    /// <summary>Description modifiée (enregistrée quand on quitte le champ).</summary>
    partial void OnDescriptionEditionChanged(string value)
    {
        if (_remplissageFiche || !SelectionUnique) return;
        var element = _selection[0];
        if (element.Description == value.Trim()) return;
        using (var baseDeDonnees = OuvrirBase())
            baseDeDonnees.DefinirDescription(element.Donnees.Id, value);
        element.Description = value.Trim();
    }

    /// <summary>Source / licence modifiée : appliquée à tous les éléments sélectionnés.</summary>
    partial void OnSourceEditionChanged(string value)
    {
        if (_remplissageFiche || _selection.Count == 0) return;
        if (_selection.All(e => e.Source == value.Trim())) return;
        using (var baseDeDonnees = OuvrirBase())
            baseDeDonnees.DefinirSource(IdsSelection, value);
        foreach (var element in _selection)
            element.Source = value.Trim();
        SourceAide = Textes.T("Fiche.SourceAide");
    }

    [RelayCommand]
    private void AjouterTag()
    {
        var nom = NouveauTag.Trim();
        if (nom.Length == 0 || _selection.Count == 0) return;
        using (var baseDeDonnees = OuvrirBase())
        {
            baseDeDonnees.AjouterTag(IdsSelection, nom);
            RemplacerTousLesTags(baseDeDonnees.ListerTags());
        }
        // On reprend l'écriture déjà connue du tag (« Bois » plutôt que « bois »).
        nom = TousLesTags.FirstOrDefault(t => string.Equals(t, nom, StringComparison.CurrentCultureIgnoreCase)) ?? nom;
        foreach (var element in _selection.Where(e => !e.Tags.Contains(nom, StringComparer.CurrentCultureIgnoreCase)))
            InsererTrie(element.Tags, nom);
        NouveauTag = "";
        RemplirFiche();
    }

    [RelayCommand]
    private void RetirerTag(string? nom)
    {
        if (string.IsNullOrEmpty(nom) || _selection.Count == 0) return;
        using (var baseDeDonnees = OuvrirBase())
        {
            baseDeDonnees.RetirerTag(IdsSelection, nom);
            RemplacerTousLesTags(baseDeDonnees.ListerTags());
        }
        foreach (var element in _selection)
            foreach (var tag in element.Tags.Where(t => string.Equals(t, nom, StringComparison.CurrentCultureIgnoreCase)).ToList())
                element.Tags.Remove(tag);
        RemplirFiche();
    }

    [RelayCommand]
    private void BasculerFavori()
    {
        if (_selection.Count == 0) return;
        DefinirFavori(_selection, !FavoriSelection);
    }

    /// <summary>Ajoute ou retire des favoris (bouton de la fiche, ou dépôt sur « ★ Favoris »).</summary>
    public void DefinirFavori(IReadOnlyList<ElementViewModel> elements, bool favori)
    {
        using (var baseDeDonnees = OuvrirBase())
            baseDeDonnees.DefinirFavori(elements.Select(e => e.Donnees.Id), favori);
        foreach (var element in elements)
            element.Favori = favori;
        RecompterSpeciaux();
        RemplirFiche();
        if (NoeudSelectionne?.Type == TypeNoeud.Favoris)
            Filtrer();
    }

    private void RemplacerTousLesTags(IEnumerable<string> tags)
    {
        TousLesTags.Clear();
        foreach (var tag in tags)
            TousLesTags.Add(tag);
    }

    private static void InsererTrie(ObservableCollection<string> liste, string valeur)
    {
        var position = 0;
        while (position < liste.Count && string.Compare(liste[position], valeur, StringComparison.CurrentCultureIgnoreCase) < 0)
            position++;
        liste.Insert(position, valeur);
    }

    // =============================================================================================
    //  Indexation et actualisation
    // =============================================================================================

    public async Task<RapportIndexation> IndexerAsync(string dossier)
    {
        IndexationEnCours = true;
        try
        {
            var rapport = await Task.Run(() =>
            {
                using var baseDeDonnees = OuvrirBaseEnArrierePlan();
                return new Indexeur(baseDeDonnees).Indexer(dossier);
            });
            await ChargerAsync();
            return rapport;
        }
        finally
        {
            IndexationEnCours = false;
        }
    }

    /// <summary>
    /// Revérifie tous les dossiers suivis, en arrière-plan (au démarrage et avec le bouton « Actualiser »).
    /// La galerie n'est rechargée que si quelque chose a changé.
    /// </summary>
    public async Task ActualiserAsync()
    {
        if (IndexationEnCours) return;
        IndexationEnCours = true;
        TexteEtat = Textes.T("Etat.Actualisation");
        try
        {
            var (aChange, nouveaux, absents) = await Task.Run(() =>
            {
                bool changement = false;
                int ajoutes = 0;
                var manquants = new List<string>();
                using var baseDeDonnees = OuvrirBaseEnArrierePlan();
                foreach (var dossier in baseDeDonnees.ListerDossiersSuivis())
                {
                    if (!Directory.Exists(dossier))
                    {
                        manquants.Add(dossier);
                        continue;
                    }
                    var rapport = new Indexeur(baseDeDonnees).Indexer(dossier);
                    changement |= rapport.AChange;
                    ajoutes += rapport.Nouveaux;
                }
                return (changement, ajoutes, manquants);
            });

            if (aChange) await ChargerAsync();
            TexteEtat = absents.Count > 0 ? Textes.T("Etat.DossierAbsent", absents[0])
                : nouveaux > 0 ? Textes.T("Etat.Nouveautes", nouveaux)
                : Textes.T("Etat.AJour");
        }
        catch (Exception erreur)
        {
            TexteEtat = erreur.Message;
        }
        finally
        {
            IndexationEnCours = false;
        }
    }

    public IReadOnlyList<string> ListerDossiersSuivis()
    {
        using var baseDeDonnees = OuvrirBase();
        return baseDeDonnees.ListerDossiersSuivis();
    }

    public void RetirerDossierSuivi(string dossier)
    {
        using var baseDeDonnees = OuvrirBase();
        baseDeDonnees.RetirerDossierSuivi(dossier);
    }

    // =============================================================================================
    //  Dossiers virtuels et rangement
    // =============================================================================================

    public void CreerDossier(NoeudViewModel parent, string nom)
    {
        using (var baseDeDonnees = OuvrirBase())
            baseDeDonnees.CreerDossier(parent.Section, parent.DossierId, nom);
        parent.EstDeplie = true;
        Charger();
    }

    public void RenommerDossier(NoeudViewModel noeud, string nom)
    {
        if (noeud.DossierId is not { } id) return;
        using (var baseDeDonnees = OuvrirBase())
            baseDeDonnees.RenommerDossier(id, nom);
        Charger();
    }

    public void SupprimerDossier(NoeudViewModel noeud)
    {
        if (noeud.DossierId is not { } id) return;
        using (var baseDeDonnees = OuvrirBase())
            baseDeDonnees.EnTransaction(() =>
            {
                baseDeDonnees.SupprimerDossier(id);
                baseDeDonnees.DefinirSousDossiersMasques(noeud.Cle, false); // réglage devenu inutile
            });
        if (NoeudSelectionne == noeud && noeud.Parent is not null)
            NoeudSelectionne = noeud.Parent;
        Charger();
    }

    /// <summary>
    /// Clic droit « Masquer / Afficher le contenu des sous-dossiers » : réglage propre à ce dossier (ou à cette
    /// section), enregistré dans la base. Le nombre affiché dans l'arbre reste le total (décision de l'utilisateur).
    /// </summary>
    public void BasculerSousDossiers(NoeudViewModel noeud)
    {
        if (!noeud.PeutCreerDossier) return;
        var masques = !noeud.SousDossiersMasques;
        using (var baseDeDonnees = OuvrirBase())
        {
            baseDeDonnees.DefinirSousDossiersMasques(noeud.Cle, masques);
            _sousDossiersMasques = baseDeDonnees.ListerSousDossiersMasques();
        }
        noeud.SousDossiersMasques = masques;
        if (NoeudSelectionne == noeud)
            Filtrer();
    }

    public void Classer(IReadOnlyList<ElementViewModel> elements, NoeudViewModel cible)
    {
        using (var baseDeDonnees = OuvrirBase())
            baseDeDonnees.ClasserDansDossier(elements.Select(e => e.Donnees.Id), cible.Section, cible.DossierId);
        Charger();
    }

    public void DeplacerVersSection(IReadOnlyList<ElementViewModel> elements, Section source, NoeudViewModel cible)
    {
        using (var baseDeDonnees = OuvrirBase())
            baseDeDonnees.DeplacerVersSection(elements.Select(e => e.Donnees.Id), source, cible.Section, cible.DossierId);
        Charger();
    }

    public void AjouterASection(IReadOnlyList<ElementViewModel> elements, NoeudViewModel cible)
    {
        using (var baseDeDonnees = OuvrirBase())
            baseDeDonnees.AjouterASection(elements.Select(e => e.Donnees.Id), cible.Section, cible.DossierId);
        Charger();
    }

    /// <summary>
    /// Dépôt depuis « Favoris » ou « Nouveautés » (éléments de sections variées) : ceux déjà présents dans
    /// la section cible y sont rangés ; les autres y sont ajoutés, sans être retirés de leur section.
    /// </summary>
    public void RangerDepuisVueSpeciale(IReadOnlyList<ElementViewModel> elements, NoeudViewModel cible)
    {
        using (var baseDeDonnees = OuvrirBase())
        {
            var presents = elements.Where(e => e.Donnees.Dossiers.ContainsKey(cible.Section)).Select(e => e.Donnees.Id).ToList();
            var absents = elements.Where(e => !e.Donnees.Dossiers.ContainsKey(cible.Section)).Select(e => e.Donnees.Id).ToList();
            baseDeDonnees.ClasserDansDossier(presents, cible.Section, cible.DossierId);
            if (absents.Count > 0)
                baseDeDonnees.AjouterASection(absents, cible.Section, cible.DossierId);
        }
        Charger();
    }

    // =============================================================================================
    //  Intégration Revit (jalon J5)
    // =============================================================================================

    /// <summary>Résultat du dernier envoi vers Revit, affiché sous le bouton.</summary>
    [ObservableProperty]
    private string _messageRevit = "";

    partial void OnElementSelectionneChanged(ElementViewModel? value)
    {
        MessageRevit = "";
        MessageAutoCAD = "";
        MessageIllustrator = "";
        MettreAJourRetrait();
    }

    // ---- « Retirer de Revit / AutoCAD… » : quitter la section affichée sans toucher au fichier ----

    /// <summary>Vrai si le bouton « Retirer de … » a un sens pour l'élément sélectionné et la section affichée.</summary>
    [ObservableProperty]
    private bool _peutRetirerSection;

    /// <summary>Libellé du bouton, avec le nom de la section affichée (« Retirer de Revit »).</summary>
    [ObservableProperty]
    private string _texteRetirerSection = "";

    /// <summary>
    /// Section affichée à gauche (section ou un de ses dossiers) ; null pour Favoris et Nouveautés,
    /// où le bouton ne s'affiche pas (on ne saurait pas de quelle section retirer l'élément).
    /// </summary>
    private Section? SectionAffichee => NoeudSelectionne is { EstSpecial: false } noeud ? noeud.Section : null;

    private void MettreAJourRetrait()
    {
        var section = SectionAffichee;
        PeutRetirerSection = section is { } s && ElementSelectionne is { } element
            && element.Donnees.Dossiers.ContainsKey(s)
            // Seul dans « À classer » : il n'y a nulle part ailleurs où l'envoyer.
            && !(s == Section.AClasser && element.Donnees.Dossiers.Count == 1);
        TexteRetirerSection = section is { } libelle ? Textes.T("Fiche.RetirerSection", libelle.Libelle()) : "";
    }

    /// <summary>
    /// Retire l'élément de la section affichée : il reste dans ses autres sections (ou va dans « À classer »
    /// si c'était la seule), et le fichier n'est pas touché.
    /// </summary>
    [RelayCommand]
    private void RetirerDeSection(ElementViewModel? element)
    {
        if (element is null || SectionAffichee is not { } section) return;
        using (var baseDeDonnees = OuvrirBase())
            baseDeDonnees.RetirerDeSection([element.Donnees.Id], section);
        Charger(); // galerie et compteurs de l'arbre remis à jour
    }

    /// <summary>Résultat du dernier envoi vers Illustrator, affiché sous le bouton.</summary>
    [ObservableProperty]
    private string _messageIllustrator = "";

    /// <summary>Place l'image dans le document ouvert d'Illustrator, en lien ou incorporée selon les Paramètres (jalon J7).</summary>
    [RelayCommand]
    private void PlacerDansIllustrator(ElementViewModel? element)
    {
        if (element is null) return;
        var (resultat, detail) = ServiceIllustrator.Placer(element.Chemin, Parametres.IllustratorIncorporer);
        MessageIllustrator = resultat switch
        {
            ResultatIllustrator.Place => Textes.T(Parametres.IllustratorIncorporer ? "Illustrator.PlaceIncorpore" : "Illustrator.PlaceLien"),
            ResultatIllustrator.IllustratorAbsent => Textes.T("Illustrator.Absent"),
            ResultatIllustrator.AucunDocument => Textes.T("Illustrator.AucunDocument"),
            _ => Textes.T("Illustrator.Erreur", detail),
        };
        if (resultat == ResultatIllustrator.Place) MarquerUtilises([element]);
    }

    /// <summary>Résultat du dernier envoi vers AutoCAD, affiché sous le bouton.</summary>
    [ObservableProperty]
    private string _messageAutoCAD = "";

    /// <summary>Insère le .dwg comme bloc dans le dessin ouvert d'AutoCAD (jalon J6).</summary>
    [RelayCommand]
    private void InsererDansAutoCAD(ElementViewModel? element)
    {
        if (element is null) return;
        // La fenêtre se réduit dès que la commande part vers AutoCAD (AutoCAD peut ne répondre qu'une fois
        // le bloc posé) ; si AutoCAD refuse la commande, elle revient pour afficher le message.
        var reduite = false;
        var (resultat, detail) = ServiceAutoCAD.Inserer(element.Chemin, () =>
        {
            reduite = true;
            InsertionReussie?.Invoke();
        });
        MessageAutoCAD = resultat switch
        {
            ResultatAutoCAD.Envoye => Textes.T("AutoCAD.Envoye"),
            ResultatAutoCAD.AutoCADAbsent => Textes.T("AutoCAD.Absent"),
            ResultatAutoCAD.AucunDessin => Textes.T("AutoCAD.AucunDessin"),
            ResultatAutoCAD.AutoCADOccupe => Textes.T("AutoCAD.Occupe"),
            _ => Textes.T("AutoCAD.Erreur", detail),
        };
        if (resultat == ResultatAutoCAD.Envoye) MarquerUtilises([element]);
        if (reduite && resultat != ResultatAutoCAD.Envoye) InsertionEchouee?.Invoke();
    }

    /// <summary>Ouvre le .dwg dans un nouvel onglet d'AutoCAD (AutoCAD est lancé s'il est fermé).</summary>
    [RelayCommand]
    private void OuvrirDansAutoCAD(ElementViewModel? element)
    {
        if (element is null) return;
        // Comme pour l'insertion : la fenêtre se réduit, et revient si AutoCAD refuse.
        var reduite = false;
        var (resultat, detail) = ServiceAutoCAD.Ouvrir(element.Chemin, () =>
        {
            reduite = true;
            InsertionReussie?.Invoke();
        });
        MessageAutoCAD = resultat switch
        {
            ResultatAutoCAD.Envoye => Textes.T("AutoCAD.Ouvert"),
            ResultatAutoCAD.Lance => Textes.T("AutoCAD.Lancement"),
            ResultatAutoCAD.Introuvable => Textes.T("AutoCAD.Introuvable"),
            ResultatAutoCAD.AutoCADOccupe => Textes.T("AutoCAD.Occupe"),
            _ => Textes.T("AutoCAD.Erreur", detail),
        };
        if (resultat is ResultatAutoCAD.Envoye or ResultatAutoCAD.Lance) MarquerUtilises([element]);
        if (reduite && resultat is not (ResultatAutoCAD.Envoye or ResultatAutoCAD.Lance)) InsertionEchouee?.Invoke();
    }

    /// <summary>Envoie la famille à l'add-in ArchiThèque de Revit, qui la charge puis lance son placement.</summary>
    [RelayCommand]
    private async Task ChargerDansRevit(ElementViewModel? element)
    {
        if (element is null) return;
        MessageRevit = "…";
        var demande = new DemandeRevit(ProtocoleRevit.ActionCharger, element.Chemin,
            Textes.Langue == LangueChoisie.Anglais ? "en" : "fr");
        var reponse = await ProtocoleRevit.EnvoyerAsync(demande);
        MessageRevit = reponse is null ? Textes.T("Revit.Absent")
            : reponse.Ok ? Textes.T("Revit.Envoye")
            : Textes.T("Revit.Refus", reponse.Message);
        if (reponse?.Ok != true) return;
        MarquerUtilises([element]);
        InsertionReussie?.Invoke();
    }

    /// <summary>Retrouve les éléments à partir d'une liste d'identifiants « 12,15,18 » (glisser-déposer).</summary>
    public IReadOnlyList<ElementViewModel> ElementsParIds(string ids)
    {
        var voulus = ids.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => long.TryParse(t, out var id) ? id : -1).ToHashSet();
        return _tous.Where(e => voulus.Contains(e.Donnees.Id)).ToList();
    }

    [RelayCommand]
    private void OuvrirEmplacement(ElementViewModel? element)
    {
        if (element is null) return;
        // Un guillemet est impossible dans un vrai nom de fichier : retiré, il ne peut pas ajouter d'autres options.
        Process.Start("explorer.exe", $"/select,\"{element.Chemin.Replace("\"", "")}\"");
        MarquerUtilises([element]);
    }

    /// <summary>Nombre d'éléments gardés dans « Récemment utilisés ».</summary>
    private const int NombreRecents = 30;

    /// <summary>
    /// Place les éléments en tête de « Récemment utilisés » (insérés dans un logiciel, ouverts dans AutoCAD
    /// ou dans l'Explorateur). Retenu dans le fichier des réglages ; les plus anciens au-delà de 30 sortent.
    /// </summary>
    public void MarquerUtilises(IEnumerable<ElementViewModel> elements)
    {
        var ids = elements.Select(e => e.Donnees.Id).ToList();
        Parametres.RecemmentUtilises = ids.Concat(Parametres.RecemmentUtilises.Except(ids))
            .Distinct().Take(NombreRecents).ToList();
        Parametres.Enregistrer();

        // Compteur de l'arbre et galerie (si « Récemment utilisés » est affiché) remis à jour sans tout recharger.
        if (Racines.FirstOrDefault(r => r.Type == TypeNoeud.Recents) is { } noeud)
            noeud.Nombre = _tous.Count(e => Parametres.RecemmentUtilises.Contains(e.Donnees.Id));
        if (NoeudSelectionne?.Type == TypeNoeud.Recents)
            Filtrer();
    }

    /// <summary>Levé après un envoi réussi vers Revit ou AutoCAD : la fenêtre se réduit pour laisser la place au logiciel.</summary>
    public event Action? InsertionReussie;

    /// <summary>Levé si AutoCAD refuse la commande après la réduction : la fenêtre revient pour afficher le message.</summary>
    public event Action? InsertionEchouee;

    /// <summary>Fichiers d'un élément : le fichier lui-même, et pour un matériau PBR toutes ses maps.</summary>
    public static IReadOnlyList<string> FichiersDe(ElementViewModel element) =>
        element.Donnees.Maps.Select(m => m.Chemin).Prepend(element.Chemin)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>
    /// Sécurité : seuls les fichiers situés dans un dossier suivi peuvent partir à la Corbeille, quoi que dise
    /// la base. Renvoie le message de refus pour le premier fichier en dehors, ou null si tout est permis.
    /// </summary>
    private static string? RefusSuppression(IEnumerable<string> fichiers, IReadOnlyList<string> dossiersSuivis)
    {
        var dehors = fichiers.FirstOrDefault(f => File.Exists(f)
            && RangementTelechargement.BibliothequeContenant(Path.GetDirectoryName(Path.GetFullPath(f))!, dossiersSuivis) is null);
        return dehors is null ? null : Textes.T("Suppression.HorsBibliotheque", dehors);
    }

    /// <summary>
    /// Supprime l'élément : ses fichiers vont dans la Corbeille de Windows (récupérables), puis il est retiré
    /// d'ArchiThèque. Renvoie un message d'erreur, ou null si tout s'est bien passé. En cas d'erreur,
    /// l'élément reste dans ArchiThèque.
    /// </summary>
    public string? Supprimer(ElementViewModel element)
    {
        if (RefusSuppression(FichiersDe(element), ListerDossiersSuivis()) is { } refus) return refus;
        try
        {
            foreach (var fichier in FichiersDe(element).Where(File.Exists))
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(fichier,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }
        catch (OperationCanceledException)
        {
            return Textes.T("Suppression.Annulee");
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
        {
            return Textes.T("Suppression.Erreur", erreur.Message);
        }

        using (var baseDeDonnees = OuvrirBase())
            baseDeDonnees.SupprimerRessource(element.Donnees.Id);
        Charger(); // galerie, compteurs de l'arbre et tags remis à jour
        return null;
    }

    // =============================================================================================
    //  Doublons (fenêtre ouverte depuis les Paramètres)
    // =============================================================================================

    /// <summary>
    /// Groupes d'éléments au contenu identique (même empreinte SHA-256), les plus lourds d'abord. Dans chaque
    /// groupe, le premier est celui proposé à garder : favori, puis rangé dans le plus de sections, puis
    /// chemin le plus court. Les matériaux PBR sont laissés de côté (leurs maps vont ensemble).
    /// </summary>
    public IReadOnlyList<IReadOnlyList<ElementViewModel>> GroupesDoublons()
    {
        var groupes = _tous
            .Where(e => e.Donnees.Maps.Count == 0 && e.Donnees.Empreinte.Length > 0)
            .GroupBy(e => e.Donnees.Empreinte)
            .Where(g => g.Count() > 1)
            .OrderByDescending(g => g.First().Donnees.Taille)
            .Select(g => (IReadOnlyList<ElementViewModel>)g
                .OrderByDescending(e => e.Favori)
                .ThenByDescending(e => e.Donnees.Dossiers.Count(d => d.Key != Section.AClasser))
                .ThenBy(e => e.Chemin.Length)
                .ToList())
            .ToList();
        return groupes;
    }

    /// <summary>
    /// Garde un fichier et envoie les autres à la Corbeille ; ce qui avait été mis sur les autres (sections,
    /// favori, tags…) est reporté sur celui gardé. Renvoie un message d'erreur, ou null si tout s'est bien passé.
    /// En cas d'erreur, les fichiers déjà partis à la Corbeille sont quand même retirés de la base.
    /// </summary>
    public string? GarderDoublon(ElementViewModel garde, IReadOnlyList<ElementViewModel> autres)
    {
        var supprimes = new List<ElementViewModel>();
        string? erreur = null;
        var suivis = ListerDossiersSuivis();
        foreach (var autre in autres)
        {
            if (RefusSuppression([autre.Chemin], suivis) is { } refus)
            {
                erreur = refus;
                break;
            }
            try
            {
                if (File.Exists(autre.Chemin))
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(autre.Chemin,
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                supprimes.Add(autre);
            }
            catch (OperationCanceledException)
            {
                erreur = Textes.T("Suppression.Annulee");
                break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                erreur = Textes.T("Suppression.Erreur", ex.Message);
                break;
            }
        }

        if (supprimes.Count > 0)
        {
            using (var baseDeDonnees = OuvrirBase())
                baseDeDonnees.FusionnerDoublons(garde.Donnees, supprimes.Select(e => e.Donnees).ToList());
            Charger();
        }
        return erreur;
    }

    /// <summary>Nombre d'ouvertures de la base par l'interface : sert à savoir si elle a pu être modifiée entre-temps.</summary>
    private int _ouverturesBase;

    private BaseDeDonnees OuvrirBase()
    {
        _ouverturesBase++;
        return new BaseDeDonnees(BaseDeDonnees.CheminParDefaut);
    }

    private static BaseDeDonnees OuvrirBaseEnArrierePlan() => new(BaseDeDonnees.CheminParDefaut);

    public void Dispose()
    {
        _attenteRecherche.Stop();
        if (_attenteTaille.IsEnabled)
        {
            _attenteTaille.Stop();
            Parametres.Enregistrer();
        }
        _vignettes.Dispose();
    }
}
