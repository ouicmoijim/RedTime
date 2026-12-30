using RedTime.Core.Apps;

namespace RedTime.Core.Statistics;

public enum BucketUnit
{
    Hour,
    Day,
    Week,
    Month,
    Year,
}

/// <summary>Une barre du graphique.</summary>
/// <param name="Start">Début, en heure locale.</param>
public sealed record StatsBucket(BucketUnit Unit, DateTime Start, TimeSpan Games, TimeSpan Software)
{
    public TimeSpan Total => Games + Software;

    /// <summary>Part ajoutée à la main ou importée, comprise dans les deux autres.</summary>
    public TimeSpan AddedGames { get; init; }

    public TimeSpan AddedSoftware { get; init; }
}

public sealed record AppTotal(TrackedApp App, TimeSpan Time, int Sessions)
{
    /// <summary>Dernier moment compté de la période, ou <c>null</c> si tout son temps est non daté.</summary>
    public DateTimeOffset? LastUsed { get; init; }

    /// <summary>Part ajoutée à la main ou importée.</summary>
    public TimeSpan Added { get; init; }

    /// <summary>Un émulateur sans jeu reconnu compte avec les jeux.</summary>
    public bool IsSoftware => App.Kind == AppKind.Software;
}

/// <summary>Une session marquante.</summary>
public sealed record StatsSession(TrackedApp App, DateTimeOffset Start, TimeSpan Time);

/// <summary>Un groupe de l'utilisateur.</summary>
public sealed record AppGroup(long Id, string Name, IReadOnlySet<long> AppIds)
{
    /// <summary>Chaque nouveau jeu y entre de lui-même.</summary>
    public bool AddsGames { get; init; }
}

/// <summary>Temps passé dans un groupe, avec ses apps de la plus à la moins utilisée.</summary>
public sealed record GroupTotal(AppGroup Group, IReadOnlyList<AppTotal> Apps)
{
    public TimeSpan Games { get; } = Sum(Apps, software: false);

    public TimeSpan Software { get; } = Sum(Apps, software: true);

    public TimeSpan Time => Games + Software;

    private static TimeSpan Sum(IReadOnlyList<AppTotal> apps, bool software) =>
        TimeSpan.FromSeconds(apps.Where(a => a.IsSoftware == software).Sum(a => a.Time.TotalSeconds));
}

public sealed record StatsResult(Period Period, IReadOnlyList<StatsBucket> Buckets, IReadOnlyList<AppTotal> Apps)
{
    /// <summary>Temps ajouté sans date. Compris dans le total, et seulement « Depuis toujours ».</summary>
    public TimeSpan Undated { get; init; }

    /// <summary>Tout le temps ajouté à la main ou importé, daté ou non. Compris dans le total.</summary>
    public TimeSpan Added { get; init; }

    public TimeSpan Games { get; init; }

    public TimeSpan Software { get; init; }

    public TimeSpan Total => Games + Software;

    /// <summary>Par jour déjà écoulé de la période, sans le temps non daté.</summary>
    public TimeSpan AveragePerDay { get; init; }

    /// <summary>La même portion de la période précédente. <c>null</c> s'il n'y a rien à comparer.</summary>
    public TimeSpan? Previous { get; init; }

    public int Sessions { get; init; }

    public StatsSession? Longest { get; init; }

    /// <summary>Plus longue suite de jours avec du temps compté.</summary>
    public int Streak { get; init; }

    /// <summary>Premier jour de cette suite, la première s'il y en a plusieurs. <c>null</c> sans aucun jour.</summary>
    public DateOnly? StreakStart { get; init; }

    /// <summary>La barre la plus haute du graphique : le mois le plus chargé, pour une année.</summary>
    public StatsBucket? Busiest => Buckets.MaxBy(b => b.Total) is { } top && top.Total > TimeSpan.Zero ? top : null;

    /// <summary>Le temps de chaque groupe. Une app dans deux groupes compte dans les deux.</summary>
    public IReadOnlyList<GroupTotal> By(IEnumerable<AppGroup> groups) =>
        [.. groups
            .Select(g => new GroupTotal(g, [.. Apps.Where(a => g.AppIds.Contains(a.App.Id))]))
            .OrderByDescending(g => g.Time)
            .ThenBy(g => g.Group.Name, StringComparer.CurrentCultureIgnoreCase)];
}
