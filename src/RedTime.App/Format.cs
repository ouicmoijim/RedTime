using System.Globalization;
using RedTime.Core;
using RedTime.Core.Statistics;

namespace RedTime.App;

/// <summary>Dates et heures telles qu'elles s'affichent, dans la langue choisie.</summary>
public static class Format
{
    private static readonly CultureInfo s_french = CultureInfo.GetCultureInfo("fr-CA");
    private static readonly CultureInfo s_english = CultureInfo.GetCultureInfo("en-US");

    public static CultureInfo Culture => Language.IsFrench ? s_french : s_english;

    /// <summary>Premier jour de la semaine, choisi dans les réglages.</summary>
    public static DayOfWeek WeekStart { get; set; } = DayOfWeek.Monday;

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>Remplit les « {0} » d'un texte de <see cref="Strings"/>.</summary>
    public static string Text(string pattern, params object[] values) => string.Format(Culture, pattern, values);

    public static DateOnly DayOf(DateTimeOffset utc) => DateOnly.FromDateTime(utc.LocalDateTime);

    /// <summary>« 20 h 10 » ou « 8:10 PM ».</summary>
    public static string Time(DateTimeOffset utc) => Time(utc.LocalDateTime);

    public static string Time(DateTime local) => Language.IsFrench
        ? string.Create(CultureInfo.InvariantCulture, $"{local.Hour} h {local.Minute:00}")
        : local.ToString("h:mm tt", s_english);

    /// <summary>« 20 h » ou « 8 PM ». La fin de la journée est « 24 h » ou « 12 AM ».</summary>
    public static string Hour(int hour) => Language.IsFrench
        ? string.Create(CultureInfo.InvariantCulture, $"{hour} h")
        : new DateTime(1, 1, 1, hour % 24, 0, 0).ToString("h tt", s_english);

    /// <summary>« lundi 28 décembre », avec l'année si ce n'est pas la nôtre.</summary>
    public static string Day(DateOnly day) => Language.IsFrench
        ? $"{day.ToString("dddd", s_french)} {DayMonth(day, "MMMM")}"
        : $"{day.ToString("dddd", s_english)}, {DayMonth(day, "MMMM")}";

    /// <summary>« 28 décembre », avec l'année si ce n'est pas la nôtre.</summary>
    public static string LongDay(DateOnly day) => DayMonth(day, "MMMM");

    /// <summary>« 28 déc. », avec l'année si ce n'est pas la nôtre.</summary>
    public static string ShortDay(DateOnly day) => DayMonth(day, "MMM");

    /// <summary>« 28 déc. », quand l'année est déjà écrite ailleurs.</summary>
    public static string DayOfYear(DateOnly day) => DayMonth(day, "MMM", withYear: false);

    /// <summary>« Aujourd'hui », « Hier » ou la date.</summary>
    public static string RelativeDay(DateOnly day) => (Today.DayNumber - day.DayNumber) switch
    {
        0 => Strings.Today,
        1 => Strings.Yesterday,
        _ => Capital(Day(day)),
    };

    public static string LastUsed(DateTimeOffset? utc)
    {
        if (utc is not { } time)
        {
            return Strings.NeverSeen;
        }

        var day = DayOf(time);
        return (Today.DayNumber - day.DayNumber) switch
        {
            <= 0 => Strings.UsedToday,
            1 => Strings.UsedYesterday,
            var days and < 7 => Text(Strings.UsedDaysAgo, days),
            _ => Text(Strings.UsedOn, ShortDay(day)),
        };
    }

    /// <summary>Dernière utilisation. Un jeu importé et jamais relancé n'en a pas, mais il a du temps.</summary>
    public static string Use(DateTimeOffset? lastUsed, TimeSpan added) =>
        lastUsed is null && added > TimeSpan.Zero ? Strings.AddedTitle : LastUsed(lastUsed);

    public static string Period(Period period) => period.Kind switch
    {
        PeriodKind.Day => RelativeDay(period.First),
        PeriodKind.Week when period.Contains(Today) => Strings.ThisWeek,
        PeriodKind.Month => Capital(period.First.ToString("MMMM yyyy", Culture)),
        PeriodKind.Year => period.First.ToString("yyyy", Culture),
        PeriodKind.All => Strings.PeriodAll,
        _ => Range(period.First, period.Last),
    };

    /// <summary>« 21 au 27 décembre 2026 ».</summary>
    public static string Range(DateOnly first, DateOnly last)
    {
        if (first == last)
        {
            return Capital(Day(first));
        }

        var sameYear = first.Year == last.Year;
        var sameMonth = sameYear && first.Month == last.Month;
        if (Language.IsFrench)
        {
            var start = sameMonth ? DayNumber(first) : $"{DayNumber(first)} {first.ToString(sameYear ? "MMMM" : "MMMM yyyy", s_french)}";
            return $"{start} au {DayNumber(last)} {last.ToString("MMMM yyyy", s_french)}";
        }

        var end = sameMonth ? last.ToString("%d, yyyy", s_english) : last.ToString("MMMM d, yyyy", s_english);
        return $"{first.ToString(sameYear ? "MMMM d" : "MMMM d, yyyy", s_english)} – {end}";
    }

    /// <summary>Titre complet d'une barre du graphique.</summary>
    public static string Bucket(StatsBucket bucket)
    {
        var day = DateOnly.FromDateTime(bucket.Start);
        return bucket.Unit switch
        {
            BucketUnit.Hour => $"{Time(bucket.Start)} – {Time(bucket.Start.AddHours(1))}",
            BucketUnit.Day => Capital(Day(day)),
            BucketUnit.Week => Text(Strings.WeekOf, DayMonth(day, "MMMM")),
            BucketUnit.Month => Capital(day.ToString("MMMM yyyy", Culture)),
            _ => day.ToString("yyyy", Culture),
        };
    }

    /// <summary>Texte court sous une barre.</summary>
    public static string BucketLabel(StatsBucket bucket, PeriodKind kind) => bucket.Unit switch
    {
        BucketUnit.Hour => Hour(bucket.Start.Hour),
        BucketUnit.Day when kind == PeriodKind.Week => bucket.Start.ToString("ddd", Culture).TrimEnd('.'),
        BucketUnit.Day => bucket.Start.Day.ToString(CultureInfo.InvariantCulture),
        BucketUnit.Week => DayMonth(DateOnly.FromDateTime(bucket.Start), "MMM", withYear: false),
        BucketUnit.Month => bucket.Start.ToString("MMM", Culture).TrimEnd('.'),
        _ => bucket.Start.ToString("yyyy", Culture),
    };

    /// <summary>« Juillet ».</summary>
    public static string Month(DateTime month) => Capital(month.ToString("MMMM", Culture));

    public static string Percent(double share) => share is > 0 and < 0.01
        ? (Language.IsFrench ? "< 1 %" : "<1%")
        : share.ToString("P0", Culture);

    /// <summary>« Lundi ».</summary>
    public static string DayName(DayOfWeek day) => Capital(Culture.DateTimeFormat.GetDayName(day));

    public static string Capital(string text) => text.Length == 0 ? text : char.ToUpper(text[0], Culture) + text[1..];

    private static string DayMonth(DateOnly day, string month, bool withYear = true)
    {
        var year = withYear && day.Year != Today.Year;
        return Language.IsFrench
            ? $"{DayNumber(day)} {day.ToString(year ? month + " yyyy" : month, s_french)}"
            : day.ToString(year ? month + " d, yyyy" : month + " d", s_english);
    }

    private static string DayNumber(DateOnly day) => day.Day == 1 ? "1er" : day.Day.ToString(CultureInfo.InvariantCulture);
}
