namespace RedTime.Core.Statistics;

public enum PeriodKind
{
    Day,
    Week,
    Month,
    Year,
    All,
    Custom,
}

/// <summary>Une période choisie par l'utilisateur, en jours locaux. <paramref name="Last"/> en fait partie.</summary>
public sealed record Period(PeriodKind Kind, DateOnly First, DateOnly Last)
{
    public int Days => Last.DayNumber - First.DayNumber + 1;

    /// <summary>Le jour, la semaine, le mois ou l'année où tombe <paramref name="day"/>.</summary>
    /// <param name="weekStart">Premier jour de la semaine, au choix de l'utilisateur.</param>
    public static Period Containing(PeriodKind kind, DateOnly day, DayOfWeek weekStart = DayOfWeek.Monday)
    {
        var first = kind switch
        {
            PeriodKind.Day => day,
            PeriodKind.Week => WeekOf(day, weekStart),
            PeriodKind.Month => new DateOnly(day.Year, day.Month, 1),
            PeriodKind.Year => new DateOnly(day.Year, 1, 1),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        return new Period(kind, first, Move(kind, first, 1, 1).AddDays(-1));
    }

    /// <summary>Premier jour de la semaine où tombe <paramref name="day"/>.</summary>
    public static DateOnly WeekOf(DateOnly day, DayOfWeek weekStart) =>
        day.AddDays(-(((int)day.DayOfWeek - (int)weekStart + 7) % 7));

    /// <summary>La période suivante (1) ou précédente (-1), de même nature.</summary>
    public Period Shift(int by)
    {
        if (Kind == PeriodKind.All)
        {
            return this;
        }

        var first = Move(Kind, First, by, Days);
        return this with { First = first, Last = Move(Kind, first, 1, Days).AddDays(-1) };
    }

    public bool Contains(DateOnly day) => First <= day && day <= Last;

    public Interval ToInterval(TimeZoneInfo zone) =>
        new(Interval.ForDay(First, zone).Start, Interval.ForDay(Last, zone).End);

    /// <summary>
    /// Ce qui se compare honnêtement à cette période : toute la précédente si elle est finie, sinon la
    /// même portion. Le mercredi à midi, la semaine se compare à la précédente jusqu'au mercredi à midi.
    /// </summary>
    public Interval PreviousPortion(DateTimeOffset now, TimeZoneInfo zone)
    {
        var previous = Shift(-1).ToInterval(zone);
        var current = ToInterval(zone);
        if (now >= current.End || now <= current.Start)
        {
            return previous;
        }

        var local = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        var end = Interval.ToUtc(
            Kind switch
            {
                PeriodKind.Month => local.AddMonths(-1),
                PeriodKind.Year => local.AddYears(-1),
                _ => local.AddDays(-Days),
            },
            zone);
        return new Interval(previous.Start, end < previous.End ? end : previous.End);
    }

    /// <summary>Tout ce qu'il faut lire pour afficher cette période et la comparer.</summary>
    public Interval ToLoad(TimeZoneInfo zone) =>
        ToInterval(zone) with { Start = Shift(-1).ToInterval(zone).Start };

    private static DateOnly Move(PeriodKind kind, DateOnly first, int by, int days) => kind switch
    {
        PeriodKind.Week => first.AddDays(7 * by),
        PeriodKind.Month => first.AddMonths(by),
        PeriodKind.Year => first.AddYears(by),
        PeriodKind.Day => first.AddDays(by),
        _ => first.AddDays(days * by),
    };
}
