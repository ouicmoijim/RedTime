using System.Collections.ObjectModel;
using System.Windows;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

/// <summary>Apps vues par RedTime, qui attendent que l'utilisateur dise ce qu'elles sont.</summary>
public sealed class InboxPage(AppServices services) : Page(services)
{
    public override string Name => Strings.NavInbox;

    public override string Icon => "\uE7B8";

    public override int Badge => Pending.Count;

    public ObservableCollection<PendingRow> Pending { get; } = [];

    public ObservableCollection<TrackedApp> Ignored { get; } = [];

    public bool HasPending => Pending.Count > 0;

    public bool IsEmpty => !HasPending;

    public bool HasIgnored => Ignored.Count > 0;

    public override void Refresh()
    {
        var apps = Services.Apps.Pending();

        // Une ligne déjà affichée reste en place : l'utilisateur est peut-être en train de la renommer.
        Pending.Sync(apps, r => r.Id, a => a.Id, a => new PendingRow(a), (row, a) => row.Update(a));
        Ignored.Sync(Services.Apps.List(AppStatus.Ignored), a => a, a => a, a => a);
        NotifyAll();
    }

    public void Classify(PendingRow row, AppKind kind)
    {
        Services.Apps.Classify(row.Id, kind, row.CleanName);
        Services.NotifyConfigChanged();
    }

    public void Ignore(PendingRow row)
    {
        Services.Apps.Ignore(row.Id);
        Services.NotifyConfigChanged();
    }

    public void ProposeAgain(TrackedApp app)
    {
        Services.Apps.ProposeAgain(app.Id);
        Services.NotifyConfigChanged();
    }

    protected override FrameworkElement CreateView() => new InboxView { DataContext = this };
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
        Details = Format.Text(
            Strings.InboxDetails, program, DurationText.Compact(current.Open), DurationText.Compact(current.Active));
        NotifyAll();
    }
}
