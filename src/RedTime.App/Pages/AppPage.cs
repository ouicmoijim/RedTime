using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using RedTime.App.Dialogs;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

/// <summary>Un groupe, et si l'app en fait partie.</summary>
public sealed class GroupChip(AppGroup group, Action<AppGroup, bool> set) : ObservableModel
{
    private AppGroup _group = group;
    private bool _isMember;

    public long Id => _group.Id;

    public string Name => _group.Name;

    public bool IsMember
    {
        get => _isMember;
        set => set(_group, value);
    }

    public void Update(AppGroup current, long appId)
    {
        (_group, _isMember) = (current, current.AppIds.Contains(appId));
        NotifyAll();
    }

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public override string ToString() => Name;
}

/// <summary>Fiche d'une app : son temps, ses sessions et ses réglages.</summary>
public sealed class AppPage : Page
{
    private const int MaxSessions = 100;

    private readonly long _id;
    private TrackedApp? _app;

    public AppPage(AppServices services, long appId)
        : base(services)
    {
        _id = appId;
        Stats = new StatsModel(services) { Filter = new StatsFilter(new HashSet<long> { appId }) };
    }

    public override string Name => _app?.Name ?? string.Empty;

    public StatsModel Stats { get; }

    public ObservableCollection<SessionRow> Sessions { get; } = [];

    /// <summary>Tout le temps ajouté, sans égard à la période : c'est ici qu'il se corrige.</summary>
    public ObservableCollection<AddedRow> Added { get; } = [];

    public ObservableCollection<GroupChip> Groups { get; } = [];

    public ImageSource? Image { get; private set; }

    public bool IsSoftware => _app?.Kind == AppKind.Software;

    public string KindName => _app?.Kind switch
    {
        AppKind.Software => Strings.KindSoftware,
        AppKind.Emulator => Strings.KindEmulator,
        _ => Strings.KindGame,
    };

    /// <summary>« 128 h 40 depuis toujours ».</summary>
    public string AllTime { get; private set; } = string.Empty;

    public string LastUsed { get; private set; } = string.Empty;

    public bool HasSessions => Sessions.Count > 0;

    public bool HasNoSession => !HasSessions;

    public string LimitNote { get; private set; } = string.Empty;

    public Choice<AppKind>[] Kinds { get; } =
    [
        new(Strings.KindGame, AppKind.Game),
        new(Strings.KindSoftware, AppKind.Software),
        new(Strings.EmulatorEllipsis, AppKind.Emulator),
    ];

    public AppKind Kind
    {
        get => _app?.Kind ?? AppKind.Game;
        set
        {
            if (_app is not { } app || app.Kind == value)
            {
                return;
            }

            if (value == AppKind.Emulator)
            {
                // L'assistant doit d'abord savoir lire le titre de sa fenêtre.
                Application.Current.Dispatcher.BeginInvoke(() =>
                {
                    ((MainWindow)Application.Current.MainWindow).AddEmulator(app.Id, app.Name);
                    Refresh();
                });
                return;
            }

            Services.Apps.Classify(_id, value, app.Name);
            Services.NotifyConfigChanged();
        }
    }

    /// <summary>Le temps d'un émulateur va au jeu : il n'y a rien à régler, ni à fusionner.</summary>
    public bool CanCount => _app is not null and not { Kind: AppKind.Emulator };

    public bool OnlyWhenUsed
    {
        get => _app is { } app && Services.Settings.GetCountingRules().ModeOf(app) == CountingMode.Active;
        set
        {
            if (_app is { } app)
            {
                // Même choix que le réglage général : l'app recommence à le suivre.
                var mode = SettingsPage.ToMode(value);
                var usual = Services.Settings.GetCountingRules().ModeOf(app with { Counting = null });
                Services.Apps.SetCounting(_id, mode == usual ? null : mode);
                Services.NotifyConfigChanged();
            }
        }
    }

    public bool HasCustomImage => Services.Icons.HasCustom(_id);

    public override void Refresh()
    {
        _app = Services.Apps.List(AppStatus.Tracked).FirstOrDefault(a => a.Id == _id);
        if (_app is null)
        {
            // Fusionnée ou ignorée.
            Services.Navigator.GoBack();
            return;
        }

        var all = Services.Compute(Services.AllTime(), Stats.Filter).Apps is [var total, ..] ? total : null;
        AllTime = Format.Text(Strings.AllTimeTotal, DurationText.Compact(all?.Time ?? TimeSpan.Zero));
        LastUsed = Format.Use(all?.LastUsed, all?.Added ?? TimeSpan.Zero);
        Image = Services.Icons.Get(_id);
        Stats.Refresh();
        RefreshSessions();
        Added.Sync(
            [.. Services.Entries.List(_id).Select(e =>
                new AddedRow(e, null, null, IsSoftware, TimeSpan.FromSeconds(e.Time.Seconds), Services.Corrections))],
            r => r,
            r => r,
            r => r);
        Groups.Sync(
            Services.Groups.All(),
            c => c.Id,
            g => g.Id,
            g => new GroupChip(g, SetGroup),
            (chip, g) => chip.Update(g, _id));
        NotifyAll();
    }

    public void Rename()
    {
        if (NameDialog.Ask(Strings.Rename, Strings.NameLabel, Name, Strings.Save) is { } name)
        {
            Services.Apps.Rename(_id, name);
            Services.NotifyConfigChanged();
        }
    }

    public void AddTime() => Services.Corrections.AddTime(_id);

    public override bool Keep()
    {
        Services.Corrections.Keep(_id);
        return true;
    }

    public override bool Loose()
    {
        Services.Corrections.Loose(_id);
        return true;
    }

    public void AddToNewGroup()
    {
        if (GroupsPage.AskNew(Services, [_id]) is not null)
        {
            Services.NotifyChanged();
        }
    }

    /// <returns>Faux si le fichier n'est pas une image.</returns>
    public bool SetImage(string path)
    {
        var done = Services.Icons.SetCustom(_id, path);
        Refresh();
        return done;
    }

    public void ResetImage()
    {
        Services.Icons.ResetCustom(_id);
        Refresh();
    }

    public void Merge()
    {
        var others = Services.Apps.List(AppStatus.Tracked).Where(a => a.Id != _id && a.Kind != AppKind.Emulator);
        if (PickAppDialog.Ask(Name, others, Services) is { } other)
        {
            Services.Apps.Merge(_id, other);
            Services.Icons.Refresh();
            Services.NotifyConfigChanged();
        }
    }

    public void Ignore()
    {
        var time = DurationText.Compact(Services.Compute(Services.AllTime(), Stats.Filter).Total);
        if (ConfirmDialog.Ask(
            Format.Text(Strings.IgnoreConfirmTitle, Name),
            Format.Text(Strings.IgnoreConfirmText, time),
            Strings.IgnoreConfirm))
        {
            Services.Apps.Erase(_id);
            Services.NotifyConfigChanged();
        }
    }

    protected override FrameworkElement CreateView() => new AppView { DataContext = this };

    private void SetGroup(AppGroup group, bool isMember)
    {
        Services.Groups.Set(group.Id, _id, isMember);
        Services.NotifyChanged();
    }

    private void RefreshSessions()
    {
        var range = Services.Period.Current.ToInterval(TimeZoneInfo.Local);
        var groups = SessionGroup
            .From(Services.Sessions.Load(range, DateTimeOffset.UtcNow, Services.Settings.GetCountingRules(), _id))
            .Where(g => g.CountedWithin(range) >= TimeSpan.FromSeconds(1))
            .ToList();
        LimitNote = groups.Count > MaxSessions ? Format.Text(Strings.SessionsLimit, MaxSessions) : string.Empty;
        Sessions.Sync(
            [.. groups.Take(MaxSessions)],
            SessionRow.KeyOf,
            SessionRow.KeyOf,
            g => new SessionRow(g, Services.Corrections, null),
            (row, g) => row.Update(g, range, null, null));
    }
}
