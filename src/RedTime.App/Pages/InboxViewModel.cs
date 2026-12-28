using System.Collections.ObjectModel;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

/// <summary>Apps vues par RedTime, qui attendent que l'utilisateur dise ce qu'elles sont.</summary>
/// <param name="onChanged">À appeler après chaque choix, pour que l'agent en tienne compte.</param>
public sealed class InboxViewModel(AppEditor editor, Action onChanged) : ObservableModel
{
    public ObservableCollection<PendingRow> Pending { get; } = [];

    public ObservableCollection<TrackedApp> Ignored { get; } = [];

    public int Count => Pending.Count;

    public bool HasPending => Count > 0;

    public bool IsEmpty => !HasPending;

    public bool HasIgnored => Ignored.Count > 0;

    public void Refresh()
    {
        var apps = editor.Pending();

        // Une ligne déjà affichée reste en place : l'utilisateur est peut-être en train de la renommer.
        if (!Pending.Select(r => r.Id).SequenceEqual(apps.Select(a => a.Id)))
        {
            var known = Pending.ToDictionary(r => r.Id);
            Pending.Clear();
            foreach (var app in apps)
            {
                Pending.Add(known.GetValueOrDefault(app.Id) ?? new PendingRow(app));
            }
        }

        for (var i = 0; i < apps.Count; i++)
        {
            Pending[i].Update(apps[i]);
        }

        var ignored = editor.List(AppStatus.Ignored);
        if (!Ignored.SequenceEqual(ignored))
        {
            Ignored.Clear();
            foreach (var app in ignored)
            {
                Ignored.Add(app);
            }
        }

        NotifyAll();
    }

    public void Classify(PendingRow row, AppKind kind)
    {
        editor.Classify(row.Id, kind, row.CleanName);
        onChanged();
    }

    public void Ignore(PendingRow row)
    {
        editor.Ignore(row.Id);
        onChanged();
    }

    public void ProposeAgain(TrackedApp app)
    {
        editor.ProposeAgain(app.Id);
        onChanged();
    }
}

public sealed class PendingRow(PendingApp app) : ObservableModel
{
    public long Id => app.Id;

    /// <summary>Modifiable : le nom trouvé dans le programme n'est pas toujours le bon.</summary>
    public string Name { get; set; } = app.Name;

    public string CleanName => AppName.Clean(Name) is { Length: > 0 } name ? name : app.Name;

    /// <summary>« Studio.exe, ouvert 2 h 10, utilisé 45 min ».</summary>
    public string Details { get; private set; } = string.Empty;

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public override string ToString() => $"{Name}, {Details}";

    public void Update(PendingApp current)
    {
        var program = current.Matcher[(current.Matcher.LastIndexOf('\\') + 1)..];
        Details = $"{program}, {Strings.InboxOpen} {DurationText.Compact(current.Open)}, "
            + $"{Strings.InboxActive} {DurationText.Compact(current.Active)}";
        NotifyAll();
    }
}
