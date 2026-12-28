using System.Collections.ObjectModel;
using System.ComponentModel;

namespace RedTime.App.Pages;

/// <summary>Prévient l'écran que tout a pu changer. Les pages sont petites : le détail ne ferait rien gagner.</summary>
public abstract class ObservableModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}

/// <summary>Un choix offert dans une liste.</summary>
public sealed record Choice<T>(string Title, T Value)
{
    /// <summary>Lu par les lecteurs d'écran.</summary>
    public override string ToString() => Title;
}

internal static class Rows
{
    /// <summary>
    /// Met une liste affichée à jour. Les lignes encore présentes sont gardées : l'utilisateur ne perd ni
    /// le focus du clavier ni ce qu'il est en train d'écrire.
    /// </summary>
    public static void Sync<TRow, TItem, TKey>(
        this ObservableCollection<TRow> rows,
        IReadOnlyList<TItem> items,
        Func<TRow, TKey> rowKey,
        Func<TItem, TKey> itemKey,
        Func<TItem, TRow> create,
        Action<TRow, TItem>? update = null)
        where TKey : notnull
    {
        // Ligne par ligne : vider la liste ferait perdre sa place au clavier, et ses boutons aux lecteurs d'écran.
        var wanted = items.Select(itemKey).ToHashSet();
        for (var i = rows.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(rowKey(rows[i])))
            {
                rows.RemoveAt(i);
            }
        }

        for (var i = 0; i < items.Count; i++)
        {
            var key = itemKey(items[i]);
            var at = i;
            while (at < rows.Count && !rowKey(rows[at]).Equals(key))
            {
                at++;
            }

            if (at == rows.Count)
            {
                rows.Insert(i, create(items[i]));
            }
            else if (at != i)
            {
                rows.Move(at, i);
            }
        }

        for (var i = 0; update is not null && i < rows.Count; i++)
        {
            update(rows[i], items[i]);
        }
    }
}
