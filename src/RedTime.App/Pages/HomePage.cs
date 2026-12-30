using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

/// <summary>
/// Sur quoi l'utilisateur travaille en ce moment, puis son temps d'écran pour la période choisie. Seul le temps
/// au premier plan est montré ici : une seule app l'est à la fois.
/// </summary>
public sealed class HomePage : Page
{
    private const int ShortRanking = 10;

    // Au-delà, de grandes cartes repousseraient les statistiques hors de l'écran.
    private const int LargeCards = 2;
    private const int ShortNow = 6;
    private const long NoGroup = 0;

    private readonly DispatcherTimer _timer;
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
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
    }

    public override string Name => Strings.NavHome;

    public override string Icon => "\uE80F";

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
        RefreshNow();
        RefreshStats();

        // Le compteur ne tourne que s'il a quelque chose à compter.
        _timer.IsEnabled = HasNow;
    }

    public override void Pause() => _timer.Stop();

    protected override FrameworkElement CreateView() => new HomeView { DataContext = this };

    private void Tick()
    {
        RefreshNow();

        // Les totaux s'affichent à la minute près : les recalculer chaque seconde ne montrerait rien de plus.
        if (DateTimeOffset.UtcNow - _statsAt >= TimeSpan.FromSeconds(20))
        {
            RefreshStats();
        }
        else
        {
            NotifyAll();
        }

        _timer.IsEnabled = HasNow;
    }

    private void RefreshNow()
    {
        var now = DateTimeOffset.UtcNow;
        var today = Interval.ForDay(Format.Today, TimeZoneInfo.Local);
        var groups = SessionGroup.From(Services.Sessions.Load(today, now))
            .Where(g => NowRow.IsNow(g, now))
            .DistinctBy(g => g.App.Id)
            .OrderByDescending(g => NowRow.LastInFront(g, now))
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
        Stats.Filter = new StatsFilter(group?.AppIds, _software);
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
