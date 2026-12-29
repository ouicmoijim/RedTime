using System.Globalization;
using System.Text.RegularExpressions;

namespace RedTime.Core.Statistics;

/// <summary>Durées telles qu'elles s'affichent.</summary>
public static partial class DurationText
{
    /// <summary>
    /// Lit une durée écrite par l'utilisateur : « 2 h 30 », « 2:30 », « 90 min », « 2h », « 1,5 h ». Un
    /// nombre seul est en heures.
    /// </summary>
    /// <returns><c>null</c> si le texte n'est pas une durée.</returns>
    public static TimeSpan? Parse(string text)
    {
        var match = Pattern().Match(text);
        if (!match.Success)
        {
            return null;
        }

        var hours = Number("hours");
        var minutes = Number("minutes");

        // Dans « 2 h 75 », les minutes sont une erreur de frappe. « 90 min » est correct.
        return match.Groups["hours"].Success && minutes >= 60 ? null : TimeSpan.FromSeconds(Math.Round((hours * 3600) + (minutes * 60)));

        double Number(string name) => match.Groups[name] is { Success: true } group
            ? double.Parse(group.Value.Replace(',', '.').Replace(" ", string.Empty, StringComparison.Ordinal), CultureInfo.InvariantCulture)
            : 0;
    }

    [GeneratedRegex(
        @"^\s*(?:(?<hours>\d{1,3}(?: \d{3})+|\d{1,6}(?:[.,]\d{1,3})?)\s*(?:h(?:eures?|ours?|rs?)?\.?|$)\s*(?:(?<minutes>\d{1,2})\s*(?:m(?:in(?:utes?)?)?\.?)?)?"
        + @"|(?<hours>\d{1,6})\s*:\s*(?<minutes>\d{2})|(?<minutes>\d{1,6})\s*m(?:in(?:utes?)?)?\.?)\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    /// <summary>« 2 h 14 » (« 2 h 14 min » en anglais), « 45 min » ou « 38 s ».</summary>
    public static string Compact(TimeSpan duration) => Compact(duration, Language.IsFrench);

    public static string Compact(TimeSpan duration, bool french)
    {
        var seconds = (long)duration.TotalSeconds;
        var (hours, minutes) = (seconds / 3600, seconds / 60 % 60);
        return seconds switch
        {
            < 60 => string.Create(CultureInfo.InvariantCulture, $"{seconds} s"),
            < 3600 => string.Create(CultureInfo.InvariantCulture, $"{minutes} min"),
            _ when french => string.Create(CultureInfo.InvariantCulture, $"{hours} h {minutes:00}"),
            _ when minutes == 0 => string.Create(CultureInfo.InvariantCulture, $"{hours} h"),
            _ => string.Create(CultureInfo.InvariantCulture, $"{hours} h {minutes} min"),
        };
    }

    /// <summary>Texte d'un axe : « 2 h » pour une heure pile, « 1 h 30 » sinon.</summary>
    public static string Axis(int seconds) => seconds >= 3600 && seconds % 3600 == 0
        ? string.Create(CultureInfo.InvariantCulture, $"{seconds / 3600} h")
        : Compact(TimeSpan.FromSeconds(seconds));

    /// <summary>« 2:14:08 », pour un compteur qui avance.</summary>
    public static string Stopwatch(TimeSpan duration)
    {
        var seconds = (long)duration.TotalSeconds;
        return string.Create(CultureInfo.InvariantCulture, $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}");
    }
}
