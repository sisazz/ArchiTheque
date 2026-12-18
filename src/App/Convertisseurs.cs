using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ArchiTheque.App;

/// <summary>Affiche un élément seulement si la valeur liée n'est pas vide (ou l'inverse).</summary>
public sealed class NullVersVisibilite : IValueConverter
{
    public bool Inverse { get; set; }

    public object Convert(object? valeur, Type type, object? parametre, CultureInfo culture) =>
        (valeur is not null) ^ Inverse ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? valeur, Type type, object? parametre, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Affiche un élément si le booléen lié est vrai (ou faux, avec <see cref="Inverse"/>).</summary>
public sealed class BoolVersVisibilite : IValueConverter
{
    public bool Inverse { get; set; }

    public object Convert(object? valeur, Type type, object? parametre, CultureInfo culture) =>
        (valeur is true) ^ Inverse ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? valeur, Type type, object? parametre, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Inverse un booléen (ex. désactiver un bouton pendant une indexation).</summary>
public sealed class InverseBool : IValueConverter
{
    public object Convert(object? valeur, Type type, object? parametre, CultureInfo culture) => valeur is not true;

    public object ConvertBack(object? valeur, Type type, object? parametre, CultureInfo culture) => valeur is not true;
}
