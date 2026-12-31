using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

/// <summary>
/// Sur quoi l'utilisateur travaille en ce moment, puis son temps d'écran pour la période choisie. Seul le temps
/// au premier plan est montré ici : une seule app l'est à la fois. En mode essentiel, il n'en reste que l'app active,
/// le temps d'écran du jour et le graphique.
/// </summary>
public sealed class HomePage : Page
{
    private const int ShortRanking = 10;

    // Au-delà, de grandes cartes repousseraient les statistiques hors de l'écran.
    private const int LargeCards = 2;
    private const int ShortNow = 6;
    private const long NoGroup = 0;

    private static readonly TimeSpan s_tick = TimeSpan.FromSeconds(1);

    // Les totaux s'affichent à la minute près : les recalculer chaque seconde ne montrerait rien de plus.
    private static readonly TimeSpan s_statsDelay = TimeSpan.FromSeconds(20);

    private readonly DispatcherTimer _timer;
    private EssentialView? _essentialView;
    private bool _isEssential;
    private DateTimeOffset _statsAt;
    private bool? _software;
    private long _groupId = NoGroup;
    private bool _showsGroups;
    private bool _showsAll;
    private bool _showsAllNow;

    public HomePage(AppServices services)
        : base(services)
    {
        Stats = new StatsModel(services);
        _isEssential = services.Settings.IsEssential();
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = s_tick };
        _timer.Tick += (_, _) => Tick();
    }

    public override string Name => Strings.NavHome;

    public override string Icon => "\uE80F";

    public override FrameworkElement View => ShowsEssential ? _essentialView ??= new EssentialView { DataContext = this } : base.View;

    /// <summary>Gardé d'une ouverture à l'autre : c'est ainsi que l'utilisateur laisse RedTime à l'écran.</summary>
    public bool IsEssential
    {
        get => _isEssential;
        set
        {
            if (value != _isEssential)
            {
                _isEssential = value;
                Services.Settings.SetEssential(value);

                // La fenêtre remet la page à jour et voit que son écran n'est plus le même.
                Services.NotifyChanged();

                // La même case existe sur les deux écrans : le clavier y reste.
                View.Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                    (View is EssentialView view ? view.EssentialBox : ((HomeView)View).EssentialBox).Focus());
            }
        }
    }

    /// <summary>Mode essentiel : l'app au premier plan, sinon la dernière qui l'a été.</summary>
    public NowRow? Last { get; private set; }

    /// <summary>Mode essentiel : temps d'écran depuis minuit, peu importe la période du graphique.</summary>
    public TimeSpan Today { get; private set; }

    public StatsModel Stats { get; }

    /// <summary>Une ou deux apps ouvertes : de grandes cartes.</summary>
    public ObservableCollection<NowRow> LargeNow { get; } = [];

    /// <summary>Plusieurs apps à la fois : de petites cartes. Une seule des deux listes est remplie.</summary>
    public ObservableCollection<NowRow> SmallNow { get; } = [];

    public ObservableCollection<RankRow> Ranking { get; } = [];

    public bool HasNow => LargeNow.Count + SmallNow.Count > 0;

    public bool HasMoreNow { get; private set; }

    public string MoreNowText { get; private set; } = string.Empty;

    /// <summary>Rien n'a encore jamais été enregistré.</summary>
    public bool IsFirstRun { get; private set; }

    public StartupChoice Startup => Services.Startup;

    public bool HasHistory => !IsFirstRun;

    /// <summary>La période ou le filtre ne donne rien.</summary>
    public bool IsPeriodEmpty => HasHistory && Stats.IsEmpty;

    public bool HasStats => HasHistory && Stats.HasData;

    public Choice<int>[] Kinds { get; } =
    [
        new(Strings.KindAll, 0),
        new(Strings.Games, 1),
        new(Strings.Software, 2),
    ];

    public int Kind
    {
        get => _software switch { null => 0, false => 1, true => 2 };
        set
        {
            _software = value switch { 1 => false, 2 => true, _ => null };
            RefreshStats();
        }
    }

    public IReadOnlyList<Choice<long>> GroupChoices { get; private set; } = [];

    public bool HasGroups => GroupChoices.Count > 1;

    public Choice<long>? Group
    {
        get => GroupChoices.FirstOrDefault(c => c.Value == _groupId);
        set
        {
            if (value is not null && value.Value != _groupId)
            {
                _groupId = value.Value;
                RefreshStats();
            }
        }
    }

    public Choice<bool>[] RankingKinds { get; } =
    [
        new(Strings.RankingApps, false),
        new(Strings.NavGroups, true),
    ];

    public bool ShowsGroups
    {
        get => _showsGroups;
        set
        {
            _showsGroups = value;
            RefreshStats();
        }
    }

    public bool HasMore { get; private set; }

    public string MoreText { get; private set; } = string.Empty;

    public void ShowAll()
    {
        _showsAll = true;
        RefreshStats();
    }

    public void ShowAllNow()
    {
        _showsAllNow = true;
        RefreshNow();
        NotifyAll();
    }

    public override void Refresh()
    {
        if (!ShowsEssential)
        {
            RefreshNow();
        }

        RefreshStats();
        if (ShowsEssential)
        {
            RefreshEssential();
        }

        Schedule();
    }

    public override void Pause() => _timer.Stop();

    protected override FrameworkElement CreateView() => new HomeView { DataContext = this };

    // Rien n'a encore jamais été enregistré : l'accueil explique d'abord RedTime.
    private bool ShowsEssential => _isEssential && HasHistory;

    private void Tick()
    {
        var isDue = DateTimeOffset.UtcNow - _statsAt >= s_statsDelay;
        if (ShowsEssential)
        {
            // Cet écran reste ouvert toute la journée : entre deux relevés, le compteur avance sans relire la base.
            if (!isDue && Last is { IsInFront: true } active)
            {
                active.Advance(DateTimeOffset.UtcNow);
            }
            else
            {
                Refresh();
            }

            return;
        }

        RefreshNow();
        if (isDue)
        {
            RefreshStats();
        }
        else
        {
            NotifyAll();
        }

        Schedule();
    }

    /// <summary>Le compteur ne tourne que s'il a quelque chose à compter.</summary>
    private void Schedule()
    {
        // Sans app au premier plan, le mode essentiel n'a que « Il y a 3 min » et minuit à suivre.
        var interval = ShowsEssential && Last is not { IsInFront: true } ? s_statsDelay : s_tick;
        if (_timer.Interval != interval)
        {
            _timer.Interval = interval;
        }

        _timer.IsEnabled = ShowsEssential || HasNow;
    }

    private void RefreshEssential()
    {
        var now = DateTimeOffset.UtcNow;
        if (Services.Sessions.LastInFront(now, TimeZoneInfo.Local) is { } group)
        {
            var id = group.App.Id;
            if (Last?.AppId != id)
            {
                Last = new NowRow(id, () => Services.Navigator.OpenApp(id));
            }

            Last!.Update(group, now, Services.Icons.Get(id));
        }
        else
        {
            Last = null;
        }

        Today = Services.Compute(Period.Containing(PeriodKind.Day, Format.Today)).Total;
        NotifyAll();
    }

    private void RefreshNow()
    {
        var now = DateTimeOffset.UtcNow;
        var today = Interval.ForDay(Format.Today, TimeZoneInfo.Local);
        var groups = SessionGroup.From(Services.Sessions.Load(today, now))
            .Where(g => NowRow.IsNow(g, now))
            .DistinctBy(g => g.App.Id)
            .OrderByDescending(g => g.LastInFront(now))
            .ToList();
        var hidden = _showsAllNow ? 0 : Math.Max(0, groups.Count - ShortNow);
        HasMoreNow = hidden > 0;
        MoreNowText = Format.Text(Strings.RankingMore, hidden);
        var isLarge = groups.Count <= LargeCards;
        Fill(LargeNow, isLarge ? groups : []);
        Fill(SmallNow, isLarge ? [] : groups[..(groups.Count - hidden)]);
    }

    private void Fill(ObservableCollection<NowRow> rows, List<SessionGroup> groups) =>
        rows.Sync(
            groups,
            r => r.AppId!.Value,
            g => g.App.Id,
            g => new NowRow(g.App.Id, () => Services.Navigator.OpenApp(g.App.Id)),
            (row, g) => row.Update(g, DateTimeOffset.UtcNow, Services.Icons.Get(g.App.Id)));

    private void RefreshStats()
    {
        _statsAt = DateTimeOffset.UtcNow;
        var groups = Services.Groups.All();
        IReadOnlyList<Choice<long>> choices =
            [new(Strings.AllGroups, NoGroup), .. groups.Select(g => new Choice<long>(g.Name, g.Id))];
        if (!choices.SequenceEqual(GroupChoices))
        {
            GroupChoices = choices;
        }

        var group = groups.FirstOrDefault(g => g.Id == _groupId);
        _groupId = group?.Id ?? NoGroup;

        // Les filtres sont cachés en mode essentiel : le graphique ne doit pas en suivre un sans le dire. Et une barre
        // ouverte par un clic y resterait, sans rien pour revenir en arrière.
        Stats.Filter = _isEssential ? StatsFilter.None : new StatsFilter(group?.AppIds, _software);
        Stats.OpensBars = !_isEssential;
        Stats.Refresh();

        // Une app ouverte mais pas encore utilisée ne suffit pas : il n'y a toujours rien à montrer.
        IsFirstRun = Stats.IsEmpty && Services.Compute(Services.AllTime()).Total < TimeSpan.FromSeconds(1);

        var result = Stats.Result!;
        _showsGroups &= HasGroups;
        var ranked = _showsGroups ? result.By(groups).Where(g => g.Time > TimeSpan.Zero).ToList() : [];
        var hidden = _showsAll || _showsGroups ? 0 : Math.Max(0, result.Apps.Count - ShortRanking);
        if (_showsGroups)
        {
            RankRow.Update(Ranking, ranked, result.Total, Services);
        }
        else
        {
            RankRow.Update(Ranking, [.. result.Apps.Take(result.Apps.Count - hidden)], result.Total, Services);
        }

        HasMore = hidden > 0;
        MoreText = Format.Text(Strings.RankingMore, hidden);
        NotifyAll();
    }
}
