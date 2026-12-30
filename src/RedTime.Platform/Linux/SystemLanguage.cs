namespace RedTime.Platform;

/// <summary>Langue de la session.</summary>
public static class SystemLanguage
{
    public static bool IsFrench => Reads(
        Environment.GetEnvironmentVariable("LANGUAGE"),
        Environment.GetEnvironmentVariable("LC_ALL"),
        Environment.GetEnvironmentVariable("LC_MESSAGES"),
        Environment.GetEnvironmentVariable("LANG"));

    /// <summary>
    /// <c>LANGUAGE</c> est une liste, de la langue préférée à la moins aimée. Les autres suivent leur ordre habituel :
    /// la première qui est remplie décide.
    /// </summary>
    internal static bool Reads(string? preferred, params ReadOnlySpan<string?> locales)
    {
        if (!string.IsNullOrEmpty(preferred))
        {
            return IsFrenchName(preferred.Split(':')[0]);
        }

        foreach (var locale in locales)
        {
            if (!string.IsNullOrEmpty(locale))
            {
                return IsFrenchName(locale);
            }
        }

        return false;
    }

    // « fr », « fr_CA.UTF-8 », mais pas « frp » (francoprovençal).
    private static bool IsFrenchName(string locale) =>
        locale.StartsWith("fr", StringComparison.OrdinalIgnoreCase) && (locale.Length == 2 || !char.IsLetter(locale[2]));
}
