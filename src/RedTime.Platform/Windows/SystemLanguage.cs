using Windows.Win32;

namespace RedTime.Platform;

/// <summary>Langue de Windows.</summary>
public static class SystemLanguage
{
    // Dans un numéro de langue de Windows, les 10 premiers bits donnent la langue, sans la région.
    private const int LanguageMask = 0x3FF;
    private const int French = 0x0C;

    /// <summary>Vrai si Windows est affiché en français, quel que soit le pays.</summary>
    public static bool IsFrench => (PInvoke.GetUserDefaultUILanguage() & LanguageMask) == French;
}
