using System.Collections.ObjectModel;
using System.Windows.Media;
using ArchiTheque.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ArchiTheque.App.ViewModels;

/// <summary>Une map d'un matériau PBR, telle qu'affichée dans la fiche.</summary>
public sealed record MapAffichee(string Role, string Fichier);

/// <summary>Un élément de la galerie (une ressource), sa vignette et ses métadonnées modifiables.</summary>
public sealed partial class ElementViewModel : ObservableObject
{
    private Action<ElementViewModel>? _demanderVignette;

    /// <param name="demanderVignette">Appelé une seule fois, quand la vignette doit être affichée.</param>
    public ElementViewModel(RessourceResume donnees, int versionRevitInstallee, Action<ElementViewModel> demanderVignette)
    {
        _demanderVignette = demanderVignette;
        Donnees = donnees;
        _favori = donnees.Favori;
        _description = donnees.Description;
        _source = donnees.Source;
        _nomPersonnalise = donnees.NomPersonnalise;
        Tags = new ObservableCollection<string>(donnees.Tags);
        VersionTropRecente = donnees.VersionRevit is { } v && v.Annee > versionRevitInstallee;
        AlerteVersion = VersionTropRecente ? Textes.T("Fiche.VersionTropRecente", versionRevitInstallee) : "";
    }

    public RessourceResume Donnees { get; }

    private ImageSource? _vignette;

    /// <summary>
    /// Vignette ; <c>null</c> tant qu'elle n'est pas prête, ou si le fichier n'en a pas.
    /// Elle n'est demandée qu'à la première lecture, donc seulement pour les éléments affichés à l'écran.
    /// </summary>
    public ImageSource? Vignette
    {
        get
        {
            if (_demanderVignette is { } demander)
            {
                _demanderVignette = null;
                demander(this);
            }
            return _vignette;
        }
        set => SetProperty(ref _vignette, value);
    }

    /// <summary>Après un rechargement : garde la vignette déjà affichée si le fichier n'a pas changé.</summary>
    public void ReprendreVignette(ElementViewModel ancien)
    {
        if (ancien._vignette is null || ancien.Chemin != Chemin
            || ancien.Donnees.Taille != Donnees.Taille || ancien.Donnees.Empreinte != Donnees.Empreinte) return;
        _vignette = ancien._vignette;
        _demanderVignette = null;
    }

    [ObservableProperty]
    private bool _favori;

    [ObservableProperty]
    private string _description;

    [ObservableProperty]
    private string _source;

    public ObservableCollection<string> Tags { get; }

    /// <summary>Classement lisible, ex. « Revit › Canapés › Cuir, AutoCAD » (calculé par la fenêtre principale).</summary>
    public string ClassementTexte { get; set; } = "";

    /// <summary>Nom choisi dans ArchiThèque ; <c>null</c> = nom d'origine. Le fichier n'est jamais renommé.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Nom))]
    [NotifyPropertyChangedFor(nameof(EstRenomme))]
    private string? _nomPersonnalise;

    /// <summary>Nom d'origine : le nom du matériau pour un matériau PBR, sinon le nom du fichier.</summary>
    public string NomOrigine => Donnees.NomMateriau ?? Donnees.Nom;

    /// <summary>Nom affiché : le nom choisi dans ArchiThèque s'il y en a un, sinon le nom d'origine.</summary>
    public string Nom => NomPersonnalise ?? NomOrigine;

    /// <summary>Vrai si l'élément porte un nom différent de celui de son fichier.</summary>
    public bool EstRenomme => NomPersonnalise is not null;

    public string Chemin => Donnees.Chemin;
    public string CheminRelatif => Donnees.CheminRelatif;

    /// <summary>Extension en majuscules sans le point (ex. « RFA »), affichée sur l'icône générique.</summary>
    public string Extension => Donnees.Extension.TrimStart('.').ToUpperInvariant();

    public string TailleTexte => Textes.Taille(Donnees.Taille);

    // --- Version Revit ---
    public bool EstRevit => InfosRevit.EstPrisEnCharge(Chemin);

    /// <summary>Vrai pour une famille (.rfa) : elle peut être chargée dans Revit avec le bouton.</summary>
    public bool EstFamilleRevit => string.Equals(Donnees.Extension, ".rfa", StringComparison.OrdinalIgnoreCase);

    /// <summary>Vrai pour un dessin AutoCAD (.dwg) : il peut être inséré comme bloc avec le bouton.</summary>
    public bool EstDwg => string.Equals(Donnees.Extension, ".dwg", StringComparison.OrdinalIgnoreCase);

    /// <summary>Vrai pour une image ou un fichier Illustrator : il peut être placé dans Illustrator avec le bouton.</summary>
    public bool EstPlacableIllustrator => Services.ServiceIllustrator.Extensions.Contains(Donnees.Extension);
    public string VersionTexte => Donnees.VersionRevit?.ToString() ?? Textes.T("Fiche.VersionInconnue");
    public bool VersionTropRecente { get; }
    public string AlerteVersion { get; }

    // --- Matériau PBR ---
    public bool EstPbr => Donnees.Maps.Count > 0;
    public string TitreMaps => Textes.T("Fiche.Maps", Donnees.Maps.Count);
    public IReadOnlyList<MapAffichee> Maps =>
        Donnees.Maps.Select(m => new MapAffichee(Textes.T($"Role.{m.Role}"), m.Nom)).ToList();
}
