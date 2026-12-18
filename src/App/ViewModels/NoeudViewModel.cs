using System.Collections.ObjectModel;
using ArchiTheque.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ArchiTheque.App.ViewModels;

/// <summary>Sorte de nœud dans l'arbre de gauche.</summary>
public enum TypeNoeud
{
    /// <summary>Une section (Revit, AutoCAD…).</summary>
    Section,

    /// <summary>Un dossier virtuel créé par l'utilisateur.</summary>
    Dossier,

    /// <summary>« ★ Favoris » : tous les favoris, toutes sections confondues.</summary>
    Favoris,

    /// <summary>« Nouveautés » : fichiers arrivés depuis la précédente ouverture.</summary>
    Nouveautes,

    /// <summary>« Récemment utilisés » : les 30 derniers éléments insérés ou ouverts.</summary>
    Recents,
}

/// <summary>Un nœud de l'arbre de gauche : section, dossier virtuel, Favoris ou Nouveautés.</summary>
public sealed partial class NoeudViewModel : ObservableObject
{
    public NoeudViewModel(TypeNoeud type, Section section, long? dossierId, string nom, NoeudViewModel? parent)
    {
        Type = type;
        Section = section;
        DossierId = dossierId;
        Nom = nom;
        Parent = parent;
    }

    public TypeNoeud Type { get; }

    /// <summary>Section du nœud (sans signification pour Favoris et Nouveautés).</summary>
    public Section Section { get; }

    /// <summary>Identifiant du dossier virtuel ; <c>null</c> pour les autres nœuds.</summary>
    public long? DossierId { get; }

    public string Nom { get; }
    public NoeudViewModel? Parent { get; }
    public ObservableCollection<NoeudViewModel> Enfants { get; } = [];

    public bool EstSection => Type == TypeNoeud.Section;
    public bool EstDossier => Type == TypeNoeud.Dossier;

    /// <summary>Vrai pour « Favoris », « Récemment utilisés » et « Nouveautés », qui regroupent des éléments de toutes les sections.</summary>
    public bool EstSpecial => Type is TypeNoeud.Favoris or TypeNoeud.Nouveautes or TypeNoeud.Recents;

    /// <summary>On peut créer un sous-dossier dans une section ou un dossier.</summary>
    public bool PeutCreerDossier => Type is TypeNoeud.Section or TypeNoeud.Dossier;

    /// <summary>Clé stable, pour retrouver le même nœud après un rechargement.</summary>
    public string Cle => EstSpecial ? Type.ToString() : $"{Section}:{DossierId}";

    /// <summary>Nombre d'éléments dans ce nœud et dans tous ses sous-dossiers.</summary>
    [ObservableProperty]
    private int _nombre;

    /// <summary>Vrai si la galerie n'affiche que les éléments directs de ce nœud, sans ceux de ses sous-dossiers.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TexteSousDossiers))]
    private bool _sousDossiersMasques;

    /// <summary>
    /// Vrai si ce nœud contient des sous-dossiers : l'option du clic droit n'apparaît que dans ce cas.
    /// (L'arbre est entièrement reconstruit à chaque création ou suppression de dossier.)
    /// </summary>
    public bool ASousDossiers => PeutCreerDossier && Enfants.Count > 0;

    /// <summary>Libellé de l'option du clic droit, selon l'état actuel du nœud.</summary>
    public string TexteSousDossiers =>
        Textes.T(SousDossiersMasques ? "Menu.AfficherSousDossiers" : "Menu.MasquerSousDossiers");

    [ObservableProperty]
    private bool _estDeplie;

    [ObservableProperty]
    private bool _estSelectionne;

    /// <summary>Vrai pendant qu'on survole ce nœud en glissant des vignettes (mise en évidence).</summary>
    [ObservableProperty]
    private bool _estCibleDepot;

    /// <summary>Ce nœud et tous ses descendants.</summary>
    public IEnumerable<NoeudViewModel> AvecDescendants()
    {
        yield return this;
        foreach (var enfant in Enfants)
            foreach (var noeud in enfant.AvecDescendants())
                yield return noeud;
    }
}
