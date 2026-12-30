using RedTime.Core.Apps;

namespace RedTime.Core.Statistics;

/// <summary>Une session, en secondes Unix.</summary>
public readonly record struct SessionTime(long Id, long AppId, long Start, long End);

/// <summary>Une plage où l'app était au premier plan, en secondes Unix.</summary>
public readonly record struct ActiveTime(long SessionId, long Start, long End);

public enum ManualDating
{
    /// <summary>L'heure de début est connue.</summary>
    Exact,

    /// <summary>Quelque part entre deux dates.</summary>
    Range,

    Undated,
}

/// <summary>Temps ajouté à la main ou importé.</summary>
public sealed record ManualTime(long AppId, ManualDating Dating, long Seconds)
{
    public long Start { get; init; }

    public DateOnly From { get; init; }

    public DateOnly To { get; init; }

    /// <summary>Part datée comprise dans <paramref name="range"/>. Le temps non daté n'est dans aucune période.</summary>
    public TimeSpan Within(Interval range, TimeZoneInfo zone)
    {
        if (Dating == ManualDating.Exact)
        {
            var start = DateTimeOffset.FromUnixTimeSeconds(Start);
            return new Interval(start, start.AddSeconds(Seconds)).Clip(range).Duration;
        }

        var total = TimeSpan.Zero;
        var share = Seconds / (double)(To.DayNumber - From.DayNumber + 1);
        for (var day = From; Dating == ManualDating.Range && day <= To; day = day.AddDays(1))
        {
            var local = Interval.ForDay(day, zone);
            total += TimeSpan.FromSeconds(share * (local.Clip(range).Duration / local.Duration));
        }

        return total;
    }
}

/// <summary>
/// Ce qu'il faut pour calculer des statistiques, relu de la base une fois par affichage.
/// </summary>
/// <param name="Mode">Mesure à additionner.</param>
/// <param name="Sessions">Triées par app, puis par heure de début.</param>
/// <param name="Active">Triées par session. Vide si seul le temps ouvert est demandé.</param>
public sealed record StatsData(
    IReadOnlyDictionary<long, TrackedApp> Apps,
    CountingMode Mode,
    IReadOnlyList<SessionTime> Sessions,
    IReadOnlyList<ActiveTime> Active,
    IReadOnlyList<ManualTime> Manual)
{
    private Dictionary<long, (int First, int Count)>? _activeBySession;

    /// <summary>Où se trouvent, dans <see cref="Active"/>, les plages de chaque session.</summary>
    internal Dictionary<long, (int First, int Count)> ActiveBySession => _activeBySession ??= IndexActive();

    private Dictionary<long, (int First, int Count)> IndexActive()
    {
        var index = new Dictionary<long, (int First, int Count)>();
        for (var i = 0; i < Active.Count; i++)
        {
            var id = Active[i].SessionId;
            index[id] = index.TryGetValue(id, out var known) ? (known.First, known.Count + 1) : (i, 1);
        }

        return index;
    }
}
