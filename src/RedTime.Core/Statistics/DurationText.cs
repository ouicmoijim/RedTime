using System.Globalization;

namespace RedTime.Core.Statistics;

/// <summary>Durées telles qu'elles s'affichent.</summary>
public static class DurationText
{
    /// <summary>« 2 h 14 », « 45 min » ou « 38 s ».</summary>
    public static string Compact(TimeSpan duration)
    {
        var seconds = (long)duration.TotalSeconds;
        var (hours, minutes) = (seconds / 3600, seconds / 60 % 60);
        return seconds switch
        {
            < 60 => string.Create(CultureInfo.InvariantCulture, $"{seconds} s"),
            < 3600 => string.Create(CultureInfo.InvariantCulture, $"{minutes} min"),
            _ => string.Create(CultureInfo.InvariantCulture, $"{hours} h {minutes:00}"),
        };
    }

    /// <summary>« 2:14:08 », pour un compteur qui avance.</summary>
    public static string Stopwatch(TimeSpan duration)
    {
        var seconds = (long)duration.TotalSeconds;
        return string.Create(CultureInfo.InvariantCulture, $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}");
    }
}
