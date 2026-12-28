namespace RedTime.Core.Statistics;

/// <summary>Une période, fin exclue.</summary>
public readonly record struct Interval(DateTimeOffset Start, DateTimeOffset End)
{
    public TimeSpan Duration => End > Start ? End - Start : TimeSpan.Zero;

    /// <summary>La partie commune avec <paramref name="other"/>, vide s'il n'y en a pas.</summary>
    public Interval Clip(Interval other)
    {
        var start = Start > other.Start ? Start : other.Start;
        var end = End < other.End ? End : other.End;
        return end > start ? new(start, end) : new(start, start);
    }

    /// <summary>
    /// Une journée locale en UTC. Le jour d'un changement d'heure dure 23 ou 25 heures.
    /// </summary>
    public static Interval ForDay(DateOnly day, TimeZoneInfo zone) =>
        new(ToUtc(day.ToDateTime(TimeOnly.MinValue), zone), ToUtc(day.AddDays(1).ToDateTime(TimeOnly.MinValue), zone));

    /// <summary>Convertit une heure locale. Une heure sautée au changement d'heure devient la suivante.</summary>
    public static DateTimeOffset ToUtc(DateTime local, TimeZoneInfo zone)
    {
        // Dans quelques pays, l'heure avance à minuit : ce jour-là commence à 1 h.
        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(30);
        }

        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
