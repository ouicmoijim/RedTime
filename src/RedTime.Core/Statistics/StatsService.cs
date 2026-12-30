using RedTime.Core.Apps;

namespace RedTime.Core.Statistics;

/// <summary>Ce qu'il faut garder.</summary>
/// <param name="AppIds">Seulement ces apps, ou <c>null</c> pour toutes.</param>
/// <param name="Software">Seulement les logiciels, seulement les jeux, ou <c>null</c> pour les deux.</param>
public sealed record StatsFilter(IReadOnlySet<long>? AppIds = null, bool? Software = null)
{
    public static StatsFilter None { get; } = new();

    public bool Accepts(TrackedApp app) =>
        AppIds?.Contains(app.Id) != false
        && (Software is not { } software || software == (app.Kind == AppKind.Software));
}

/// <summary>
/// Calcule les totaux d'une période. Chaque durée est coupée aux bornes de la période et de chaque barre
/// du graphique : une session de 23 h à 1 h donne une heure à chaque jour.
/// </summary>
public static class StatsService
{
    /// <param name="weekStart">Jour où commence une barre d'une semaine.</param>
    public static StatsResult Compute(
        StatsData data,
        Period period,
        DateTimeOffset now,
        TimeZoneInfo zone,
        StatsFilter? filter = null,
        DayOfWeek weekStart = DayOfWeek.Monday)
    {
        filter ??= StatsFilter.None;
        var days = DayStarts(period, zone);
        var (unit, edges) = Buckets(period, days, zone, weekStart);
        var tally = new Tally(data, filter, zone, edges, days);
        tally.Run();

        var elapsedDays = Math.Clamp(DayIndex(days, now.ToUnixTimeSeconds()) + 1, 1, period.Days);
        var starts = Array.ConvertAll(edges[..^1], e => TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(e), zone).DateTime);
        var undated = period.Kind == PeriodKind.All ? tally.AddUndated() : 0;
        var previous = period.Kind == PeriodKind.All
            ? 0
            : Total(data, period.PreviousPortion(now, zone), zone, filter);

        var (streak, streakStart) = Streak(tally.UsedDays);

        return new StatsResult(
            period,
            [.. starts.Select((start, i) => new StatsBucket(unit, start, Seconds(tally.Games[i]), Seconds(tally.Software[i]))
            {
                AddedGames = Seconds(tally.AddedGames[i]),
                AddedSoftware = Seconds(tally.AddedSoftware[i]),
            })],
            [.. tally.Apps
                .Where(a => a.Value.Seconds >= 1)
                .Select(a => new AppTotal(data.Apps[a.Key], Seconds(a.Value.Seconds), a.Value.Sessions)
                {
                    LastUsed = a.Value.LastEnd > 0 ? DateTimeOffset.FromUnixTimeSeconds(a.Value.LastEnd) : null,
                    Added = Seconds(tally.AddedByApp.GetValueOrDefault(a.Key)),
                })
                .OrderByDescending(a => a.Time)
                .ThenBy(a => a.App.Name, StringComparer.CurrentCultureIgnoreCase)])
        {
            Undated = Seconds(undated),
            Added = Seconds(tally.AddedByApp.Values.Sum()),
            Games = Seconds(tally.Games.Sum() + tally.UndatedGames),
            Software = Seconds(tally.Software.Sum() + undated - tally.UndatedGames),
            AveragePerDay = Seconds((tally.Games.Sum() + tally.Software.Sum()) / elapsedDays),
            Previous = previous >= 1 ? Seconds(previous) : null,
            Sessions = tally.Apps.Values.Sum(a => a.Sessions),
            Longest = tally.Longest is { } longest
                ? new StatsSession(data.Apps[longest.AppId], DateTimeOffset.FromUnixTimeSeconds(longest.Start), Seconds(longest.Seconds))
                : null,
            Streak = streak,
            StreakStart = streak > 0 ? period.First.AddDays(streakStart) : null,
        };
    }

    /// <summary>Total d'un intervalle quelconque, sans le temps non daté.</summary>
    public static double Total(StatsData data, Interval range, TimeZoneInfo zone, StatsFilter? filter = null)
    {
        long[] edges = [range.Start.ToUnixTimeSeconds(), range.End.ToUnixTimeSeconds()];
        var tally = new Tally(data, filter ?? StatsFilter.None, zone, edges);
        tally.Run();
        return tally.Games[0] + tally.Software[0];
    }

    /// <summary>Unité des barres : assez fine pour montrer une forme, assez grosse pour rester lisible.</summary>
    public static BucketUnit UnitOf(Period period) => (period.Kind, period.Days) switch
    {
        (PeriodKind.Day, _) => BucketUnit.Hour,
        (PeriodKind.Week or PeriodKind.Month, _) => BucketUnit.Day,
        (PeriodKind.Year, _) => BucketUnit.Month,

        // Les premières années, une ou deux barres ne montreraient rien.
        (PeriodKind.All, > 1096) => BucketUnit.Year,
        (_, 1) => BucketUnit.Hour,
        (_, <= 31) => BucketUnit.Day,
        (_, <= 180) => BucketUnit.Week,
        (_, <= 1096) => BucketUnit.Month,
        _ => BucketUnit.Year,
    };

    private static TimeSpan Seconds(double value) => TimeSpan.FromSeconds(Math.Round(value));

    /// <summary>Début de chaque jour local, plus la fin du dernier.</summary>
    private static long[] DayStarts(Period period, TimeZoneInfo zone)
    {
        var result = new long[period.Days + 1];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = Interval.ForDay(period.First.AddDays(i), zone).Start.ToUnixTimeSeconds();
        }

        return result;
    }

    private static (BucketUnit Unit, long[] Edges) Buckets(
        Period period, long[] days, TimeZoneInfo zone, DayOfWeek weekStart)
    {
        var unit = UnitOf(period);
        var edges = new List<long>();
        if (unit == BucketUnit.Hour)
        {
            // Un jour de changement d'heure a 23 ou 25 barres.
            for (var edge = days[0]; edge < days[^1]; edge += 3600)
            {
                edges.Add(edge);
            }
        }
        else
        {
            for (var i = 0; i < period.Days; i++)
            {
                var day = period.First.AddDays(i);
                if (i == 0
                    || unit == BucketUnit.Day
                    || (unit == BucketUnit.Week && day.DayOfWeek == weekStart)
                    || (unit == BucketUnit.Month && day.Day == 1)
                    || (unit == BucketUnit.Year && day.DayOfYear == 1))
                {
                    edges.Add(days[i]);
                }
            }
        }

        edges.Add(days[^1]);
        return (unit, [.. edges]);
    }

    /// <returns>Position du jour (ou de la barre) qui contient <paramref name="time"/>.</returns>
    private static int DayIndex(long[] edges, long time)
    {
        var index = Array.BinarySearch(edges, time);
        return index >= 0 ? index : ~index - 1;
    }

    private static (int Days, int First) Streak(bool[] days)
    {
        var (best, first, current) = (0, 0, 0);
        for (var i = 0; i < days.Length; i++)
        {
            current = days[i] ? current + 1 : 0;
            if (current > best)
            {
                (best, first) = (current, i - current + 1);
            }
        }

        return (best, first);
    }

    /// <summary>Additionne tout, une seule fois par session.</summary>
    private sealed class Tally(StatsData data, StatsFilter filter, TimeZoneInfo zone, long[] edges, long[]? days = null)
    {
        private long _groupApp = -1;
        private long _groupStart;
        private long _groupEnd;
        private double _groupSeconds;
        private bool _isManual;

        public double[] Games { get; } = new double[edges.Length - 1];

        public double[] Software { get; } = new double[edges.Length - 1];

        /// <summary>Part du temps ajouté dans chaque barre, comprise dans les deux autres.</summary>
        public double[] AddedGames { get; } = new double[edges.Length - 1];

        public double[] AddedSoftware { get; } = new double[edges.Length - 1];

        public Dictionary<long, double> AddedByApp { get; } = [];

        public Dictionary<long, (double Seconds, int Sessions, long LastEnd)> Apps { get; } = [];

        public bool[] UsedDays { get; } = new bool[days is null ? 0 : days.Length - 1];

        public (long AppId, long Start, double Seconds)? Longest { get; private set; }

        public double UndatedGames { get; private set; }

        public void Run()
        {
            foreach (var session in data.Sessions)
            {
                if (session.End <= edges[0] || session.Start >= edges[^1] || Find(session.AppId) is not { } app)
                {
                    continue;
                }

                // Une app relancée avant 60 secondes continue la même session.
                if (session.AppId != _groupApp || session.Start - _groupEnd >= SessionGroup.ResumeDelay.TotalSeconds)
                {
                    CloseGroup();
                    (_groupApp, _groupStart, _groupSeconds) = (session.AppId, session.Start, 0);
                }

                _groupEnd = session.End;
                if (data.Mode == CountingMode.Open)
                {
                    _groupSeconds += Add(app, session.Start, session.End);
                }
                else if (data.ActiveBySession.TryGetValue(session.Id, out var range))
                {
                    for (var i = range.First; i < range.First + range.Count; i++)
                    {
                        _groupSeconds += Add(app, data.Active[i].Start, data.Active[i].End);
                    }
                }
            }

            CloseGroup();
            AddManual();
        }

        /// <returns>Le temps non daté, à compter seulement « Depuis toujours ».</returns>
        public double AddUndated()
        {
            var total = 0.0;
            _isManual = true;
            foreach (var entry in data.Manual)
            {
                if (entry.Dating == ManualDating.Undated && Find(entry.AppId) is { } app)
                {
                    total += entry.Seconds;
                    UndatedGames += app.Kind == AppKind.Software ? 0 : entry.Seconds;
                    AddToApp(app.Id, entry.Seconds);
                }
            }

            return total;
        }

        private TrackedApp? Find(long appId) =>
            data.Apps.TryGetValue(appId, out var app) && filter.Accepts(app) ? app : null;

        private void AddManual()
        {
            _isManual = true;
            foreach (var entry in data.Manual)
            {
                if (entry.Dating == ManualDating.Undated || Find(entry.AppId) is not { } app)
                {
                    continue;
                }

                if (entry.Dating == ManualDating.Exact)
                {
                    (_groupApp, _groupStart, _groupSeconds) = (app.Id, entry.Start, Add(app, entry.Start, entry.Start + entry.Seconds));
                    CloseGroup();
                    continue;
                }

                // Réparti également entre ses jours, et dans chaque jour.
                var share = (double)entry.Seconds / (entry.To.DayNumber - entry.From.DayNumber + 1);
                for (var day = entry.From; day <= entry.To; day = day.AddDays(1))
                {
                    var local = Interval.ForDay(day, zone);
                    var (start, end) = (local.Start.ToUnixTimeSeconds(), local.End.ToUnixTimeSeconds());
                    if (end > edges[0] && start < edges[^1])
                    {
                        Add(app, start, end, share / (end - start));
                    }
                }
            }
        }

        /// <param name="density">Secondes comptées par seconde écoulée.</param>
        /// <returns>Secondes comptées dans la période.</returns>
        private double Add(TrackedApp app, long start, long end, double density = 1)
        {
            start = Math.Max(start, edges[0]);
            end = Math.Min(end, edges[^1]);
            if (end <= start)
            {
                return 0;
            }

            var target = app.Kind == AppKind.Software ? Software : Games;
            for (var i = DayIndex(edges, start); i < target.Length && edges[i] < end; i++)
            {
                var part = (Math.Min(end, edges[i + 1]) - Math.Max(start, edges[i])) * density;
                target[i] += part;
                if (_isManual)
                {
                    (app.Kind == AppKind.Software ? AddedSoftware : AddedGames)[i] += part;
                }
            }

            // Un temps réparti sur plusieurs jours ne dit pas lesquels ont vraiment servi.
            if (days is not null && density >= 1)
            {
                for (var i = DayIndex(days, start); i < UsedDays.Length && days[i] < end; i++)
                {
                    UsedDays[i] = true;
                }
            }

            var seconds = (end - start) * density;
            AddToApp(app.Id, seconds, end: density >= 1 ? end : 0);
            return seconds;
        }

        private void AddToApp(long appId, double seconds, int sessions = 0, long end = 0)
        {
            var known = Apps.GetValueOrDefault(appId);
            Apps[appId] = (known.Seconds + seconds, known.Sessions + sessions, Math.Max(known.LastEnd, end));
            if (_isManual)
            {
                AddedByApp[appId] = AddedByApp.GetValueOrDefault(appId) + seconds;
            }
        }

        private void CloseGroup()
        {
            if (_groupSeconds > 0)
            {
                AddToApp(_groupApp, 0, sessions: 1);
                if (!(_groupSeconds <= Longest?.Seconds))
                {
                    Longest = (_groupApp, _groupStart, _groupSeconds);
                }
            }

            (_groupApp, _groupSeconds) = (-1, 0);
        }
    }
}
