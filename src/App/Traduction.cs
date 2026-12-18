using System.Windows.Markup;
using ArchiTheque.Core;

namespace ArchiTheque.App;

/// <summary>
/// Permet d'écrire un texte traduit directement dans les fenêtres :
/// <c>Text="{loc:T App.Recherche}"</c> affiche « Rechercher… » ou « Search… » selon la langue.
/// La langue étant fixée au démarrage, le texte est lu une seule fois, à l'ouverture de la fenêtre.
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }

    public TExtension(string cle) => Cle = cle;

    /// <summary>Clé du texte dans <see cref="Textes"/>.</summary>
    [ConstructorArgument("cle")]
    public string Cle { get; set; } = "";

    public override object ProvideValue(IServiceProvider services) => Textes.T(Cle);
}
