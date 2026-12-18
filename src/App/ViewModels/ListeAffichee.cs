using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace ArchiTheque.App.ViewModels;

/// <summary>
/// Liste affichée par la galerie, remplaçable en une seule fois : la fenêtre n'est prévenue qu'à la fin,
/// au lieu d'une fois par élément.
/// </summary>
public sealed class ListeAffichee<T> : ObservableCollection<T>
{
    public void Remplacer(IReadOnlyList<T> elements)
    {
        if (Items.SequenceEqual(elements)) return;
        Items.Clear();
        foreach (var element in elements)
            Items.Add(element);
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
