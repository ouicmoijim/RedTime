using System.Globalization;
using System.Text.RegularExpressions;
using RedTime.Core;

namespace RedTime.App.Dialogs;

/// <summary>Une heure écrite par l'utilisateur.</summary>
public static partial class TimeInput
{
    /// <summary>Accepte « 20:10 », « 20 h 10 », « 20h » et « 8:10 PM ».</summary>
    public static TimeOnly? Parse(string text)
    {
        var match = TimePattern().Match(text);
        if (!match.Success)
        {
            return null;
        }

        var hour = int.Parse(match.Groups["hour"].ValueSpan, CultureInfo.InvariantCulture);
        var minute = match.Groups["minute"] is { Success: true } m ? int.Parse(m.ValueSpan, CultureInfo.InvariantCulture) : 0;
        if (match.Groups["half"] is { Success: true } half)
        {
            if (hour is < 1 or > 12)
            {
                return null;
            }

            hour = (hour % 12) + (char.ToUpperInvariant(half.ValueSpan[0]) == 'P' ? 12 : 0);
        }

        return hour < 24 && minute < 60 ? new TimeOnly(hour, minute) : null;
    }

    [GeneratedRegex(@"^\s*(?<hour>\d{1,2})(\s*[:hH]\s*(?<minute>\d{2})?)?\s*(?<half>[aApP])?\.?[mM]?\.?\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex TimePattern();

    /// <summary>L'heure telle qu'elle s'écrit dans une case.</summary>
    public static string Show(DateTimeOffset utc) =>
        utc.LocalDateTime.ToString(Language.IsFrench ? "HH:mm" : "h:mm tt", CultureInfo.InvariantCulture);
}
