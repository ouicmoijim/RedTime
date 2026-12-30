using System.Collections.ObjectModel;
using System.Windows;
using RedTime.App.Controls;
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

    /// <summary>L'app au premier plan à chaque moment du jour, ou <c>null</c> s'il n'y a rien à dessiner.</summary>
    public StripDay? Strip { get; private set; }

    /// <summary>Temps du jour par couleur, à côté de sa légende. Vide s'il n'y en a pas.</summary>
    public string GamesTime { get; private set; } = string.Empty;

    public string SoftwareTime { get; private set; } = string.Empty;

    /// <summary>Le motif rayé doit être expliqué dès qu'il paraît.</summary>
    public bool StripHasAdded => Strip?.Blocks.Any(b => b.IsAdded) == true;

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
        var range = Interval.ForDay(Day, TimeZoneInfo.Local);

        // Une app restée derrière toute la journée n'a rien à montrer ici : sa fiche le dit.
        var sessions = Services.Sessions.Load(range, now);
        var groups = SessionGroup.From(sessions)
            .Where(g => g.ActiveWithin(range) >= TimeSpan.FromSeconds(1) || g.IsSuspicious)
            .ToList();
        Sessions.Sync(
            groups,
            SessionRow.KeyOf,
            SessionRow.KeyOf,
            g => new SessionRow(g, Services.Corrections, () => Services.Navigator.OpenApp(g.App.Id)),
            (row, g) => row.Update(g, range, Day, Services.Icons.Get(g.App.Id)));

        var apps = Services.Apps.List(AppStatus.Tracked).ToDictionary(a => a.Id);
        var entries = Services.Entries.List();
        var added = entries
            .Select(e => (Entry: e, App: apps[e.Time.AppId], Shown: e.Time.Within(range, TimeZoneInfo.Local)))
            .Where(e => e.Shown > TimeSpan.Zero)
            .Select(e => new AddedRow(
                e.Entry, e.App.Name, Services.Icons.Get(e.App.Id), e.App.Kind == AppKind.Software, e.Shown, Services.Corrections))
            .ToList();
        Added.Sync(added, r => r, r => r, r => r);
        var (games, software) = (Sum(isSoftware: false), Sum(isSoftware: true));
        Total = DurationText.Compact(games + software);
        GamesTime = games > TimeSpan.Zero ? DurationText.Compact(games) : string.Empty;
        SoftwareTime = software > TimeSpan.Zero ? DurationText.Compact(software) : string.Empty;
        Strip = ToStrip(
            [
                .. sessions.SelectMany(s => s.Active.Select(a => new FrontTime(s.App, a))),
                .. entries.Where(e => e.Time.Dating == ManualDating.Exact).Select(e =>
                {
                    var start = DateTimeOffset.FromUnixTimeSeconds(e.Time.Start);
                    return new FrontTime(apps[e.Time.AppId], new(start, start.AddSeconds(e.Time.Seconds)), IsAdded: true);
                }),
            ],
            range,
            now);

        var suspicious = Services.Sessions.LongSessions()
            .SelectMany(s => SessionGroup.From(Services.Sessions.Load(s, now)))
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

        TimeSpan Sum(bool isSoftware) => TimeSpan.FromSeconds(
            groups.Where(g => g.App.Kind == AppKind.Software == isSoftware).Sum(g => g.ActiveWithin(range).TotalSeconds)
            + added.Where(a => a.IsSoftware == isSoftware).Sum(a => a.Shown.TotalSeconds));
    }

    protected override FrameworkElement CreateView() => new JournalView { DataContext = this };

    private StripDay? ToStrip(IEnumerable<FrontTime> times, Interval range, DateTimeOffset now)
    {
        var blocks = DayTimeline.From(times, range)
            .Select(b => new StripBlock(
                b.App.Name,
                Services.Icons.Get(b.App.Id),
                b.App.Kind == AppKind.Software,
                b.IsAdded,
                At(b.Span.Start),
                At(b.Span.End),
                $"{Format.Time(b.Span.Start)} – {Format.Time(b.Span.End)}",
                b.Time,
                b.Others,
                () => Services.Navigator.OpenApp(b.App.Id)))
            .ToList();
        if (blocks.Count == 0)
        {
            return null;
        }

        // Le jour d'un changement d'heure a une heure de moins ou de plus : chaque heure est placée où elle tombe vraiment.
        var midnight = Day.ToDateTime(TimeOnly.MinValue);
        var hours = Enumerable.Range(0, 25)
            .Where(h => h is 0 or 24 || !TimeZoneInfo.Local.IsInvalidTime(midnight.AddHours(h)))
            .Select(h => new StripHour(At(Interval.ToUtc(midnight.AddHours(h), TimeZoneInfo.Local)), h, Format.Hour(h)))
            .ToList();
        return new StripDay(blocks, hours, Math.Clamp(At(now), 0, 1));

        double At(DateTimeOffset time) => (time - range.Start) / range.Duration;
    }
}
