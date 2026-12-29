using System.Collections.ObjectModel;
using System.Windows;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

/// <summary>Toutes les sessions d'un jour, à corriger au besoin.</summary>
public sealed class JournalPage(AppServices services) : Page(services)
{
    private DateOnly? _day;
    private DateOnly? _longDay;

    public override string Name => Strings.NavJournal;

    public override string Icon => "\uE787";

    public ObservableCollection<SessionRow> Sessions { get; } = [];

    /// <summary>Temps ajouté qui touche ce jour, daté ou réparti sur une période.</summary>
    public ObservableCollection<AddedRow> Added { get; } = [];

    public DateOnly Day
    {
        get => _day ?? Format.Today;
        set
        {
            _day = value >= Format.Today ? null : value;
            Refresh();
        }
    }

    public string Title => Format.RelativeDay(Day);

    public string Total { get; private set; } = string.Empty;

    public bool HasAdded => Added.Count > 0;

    public bool HasTime => Sessions.Count > 0 || HasAdded;

    public bool IsEmpty => !HasTime;

    public bool CanGoNext => Day < Format.Today;

    /// <summary>Des sessions de plus de 12 heures attendent une vérification.</summary>
    public string LongText { get; private set; } = string.Empty;

    public void AddTime() => Services.Corrections.AddTime(null, Day);

    public void Move(int days) => Day = Day.AddDays(days);

    /// <summary>Va au jour de la plus récente longue session.</summary>
    public void ShowLong()
    {
        if (_longDay is { } day)
        {
            Day = day;
        }
    }

    public override void Refresh()
    {
        var now = DateTimeOffset.UtcNow;
        var rules = Services.Settings.GetCountingRules();
        var range = Interval.ForDay(Day, TimeZoneInfo.Local);

        // Un logiciel ouvert mais jamais utilisé n'a rien à montrer.
        var groups = SessionGroup.From(Services.Sessions.Load(range, now, rules))
            .Where(g => g.CountedWithin(range) >= TimeSpan.FromSeconds(1))
            .ToList();
        Sessions.Sync(
            groups,
            SessionRow.KeyOf,
            SessionRow.KeyOf,
            g => new SessionRow(g, Services.Corrections, () => Services.Navigator.OpenApp(g.App.Id)),
            (row, g) => row.Update(g, range, Day, Services.Icons.Get(g.App.Id)));

        var apps = Services.Apps.List(AppStatus.Tracked).ToDictionary(a => a.Id);
        var added = Services.Entries.List()
            .Select(e => (Entry: e, App: apps[e.Time.AppId], Shown: e.Time.Within(range, TimeZoneInfo.Local)))
            .Where(e => e.Shown > TimeSpan.Zero)
            .Select(e => new AddedRow(
                e.Entry, e.App.Name, Services.Icons.Get(e.App.Id), e.App.Kind == AppKind.Software, e.Shown, Services.Corrections))
            .ToList();
        Added.Sync(added, r => r, r => r, r => r);
        Total = DurationText.Compact(TimeSpan.FromSeconds(
            groups.Sum(g => g.CountedWithin(range).TotalSeconds) + added.Sum(a => a.Shown.TotalSeconds)));

        var suspicious = Services.Sessions.LongSessions()
            .SelectMany(s => SessionGroup.From(Services.Sessions.Load(s, now, rules)))
            .Where(g => g.IsSuspicious)
            .DistinctBy(SessionRow.KeyOf)
            .ToList();
        _longDay = suspicious.Count == 0 ? null : Format.DayOf(suspicious.Max(g => g.Span.Start));
        LongText = suspicious.Count switch
        {
            0 => string.Empty,
            1 => Strings.LongOne,
            var count => Format.Text(Strings.LongMany, count),
        };
        NotifyAll();
    }

    protected override FrameworkElement CreateView() => new JournalView { DataContext = this };
}
