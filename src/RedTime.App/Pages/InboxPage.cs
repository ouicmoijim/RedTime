using System.Collections.ObjectModel;
using System.Windows;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

/// <summary>Apps vues par RedTime, qui attendent que l'utilisateur dise ce qu'elles sont.</summary>
public sealed class InboxPage(AppServices services) : Page(services)
{
    private PendingRow? _current;

    public override string Name => Strings.NavInbox;

    public override string Icon => "\uE7B8";

    public override int Badge => Pending.Count;

    public ObservableCollection<PendingRow> Pending { get; } = [];

    public ObservableCollection<RemovedRow> Ignored { get; } = [];

    public bool HasPending => Pending.Count > 0;

    public bool IsEmpty => !HasPending;

    public bool HasIgnored => Ignored.Count > 0;

    /// <summary>App visée par K et L, entourée à l'écran : la première, ou celle que l'utilisateur regarde.</summary>
    public PendingRow? Current
    {
        get => _current;
        set
        {
            _current = value;
            foreach (var row in Pending)
            {
                row.IsCurrent = row == value;
            }
        }
    }

    public override void Refresh()
    {
        // Une ligne déjà affichée reste en place : l'utilisateur est peut-être en train de la renommer.
        var at = Current is { } current ? Pending.IndexOf(current) : 0;
        Pending.Sync(Services.Apps.Pending(), r => r.Id, a => a.Id, a => new PendingRow(a), (row, a) => row.Update(a));
        Current = Current is { } kept && Pending.Contains(kept) ? kept
            : Pending.Count > 0 ? Pending[Math.Clamp(at, 0, Pending.Count - 1)]
            : null;
        Ignored.Sync(Services.Apps.Removed(), r => r.App, a => a, a => new RemovedRow(a));
        NotifyAll();
    }

    public override bool Keep()
    {
        // Une fois l'app classée, la suivante a déjà pris sa place, ou il n'y en a plus.
        if (Current is not { } row)
        {
            return false;
        }

        Services.Corrections.Keep(row.Id, null, row.CleanName);
        return true;
    }

    public override bool Loose()
    {
        // Une fois l'app classée, la suivante a déjà pris sa place, ou il n'y en a plus.
        if (Current is not { } row)
        {
            return false;
        }

        Services.Corrections.Loose(row.Id);
        return true;
    }

    public void Classify(PendingRow row, AppKind kind) => Services.Corrections.Keep(row.Id, kind, row.CleanName);

    public void Ignore(PendingRow row) => Services.Corrections.Loose(row.Id);

    public void BringBack(RemovedRow row)
    {
        Services.Apps.BringBack(row.App.Id);
        Services.NotifyConfigChanged();
    }

    protected override FrameworkElement CreateView() => new InboxView { DataContext = this };
}

public sealed class PendingRow(PendingApp app) : ObservableModel
{
    private bool _isCurrent;

    public long Id => app.Id;

    /// <summary>Modifiable : le nom trouvé dans le programme n'est pas toujours le bon.</summary>
    public string Name { get; set; } = app.Name;

    public string CleanName => AppName.Clean(Name) is { Length: > 0 } name ? name : app.Name;

    /// <summary>« Studio.exe, ouvert 2 h 10, utilisé 45 min ».</summary>
    public string Details { get; private set; } = string.Empty;

    public bool IsCurrent
    {
        get => _isCurrent;
        set
        {
            if (_isCurrent != value)
            {
                _isCurrent = value;
                NotifyAll();
            }
        }
    }

    /// <summary>La touche K est montrée sur le bouton qu'elle remplace.</summary>
    public bool KeepsGame => IsCurrent && app.Kind == AppKind.Game;

    public bool KeepsSoftware => IsCurrent && app.Kind != AppKind.Game;

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public override string ToString() => $"{Name}, {Details}";

    public void Update(PendingApp current)
    {
        app = current;
        var program = current.Matcher[(current.Matcher.LastIndexOf('\\') + 1)..];
        Details = Format.Text(
            Strings.InboxDetails, program, DurationText.Compact(current.Open), DurationText.Compact(current.Active));
        NotifyAll();
    }
}

/// <summary>Une app retirée du compteur.</summary>
public sealed record RemovedRow(RemovedApp App) : IAppItem
{
    public long? AppId => App.Id;

    public string Name => App.Name;

    public string Details => App.Kept > TimeSpan.Zero ? Format.Text(Strings.InboxKept, DurationText.Compact(App.Kept)) : string.Empty;

    public string Spoken => $"{Strings.InboxProposeAgain}, {Name}";
}
