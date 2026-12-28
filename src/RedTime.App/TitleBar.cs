using System.Runtime.InteropServices;

namespace RedTime.App;

/// <summary>
/// Met la barre de titre de Windows aux couleurs de RedTime. Garder la vraie barre conserve
/// l'ancrage des fenêtres et évite d'en redessiner une.
/// </summary>
internal static partial class TitleBar
{
    // Attributs de dwmapi.h. Couleurs au format 0xBBGGRR.
    private const int ImmersiveDarkMode = 20;
    private const int BorderColor = 34;
    private const int CaptionColor = 35;
    private const int TextColor = 36;

    private const int Red = 0x161680;
    private const int Black = 0x000000;
    private const int Text = 0xEEEEF6;

    /// <summary>Les couleurs exigent Windows 11; Windows 10 garde une barre sombre standard.</summary>
    public static void Paint(nint window)
    {
        Set(window, ImmersiveDarkMode, 1);
        Set(window, BorderColor, Red);
        Set(window, CaptionColor, Black);
        Set(window, TextColor, Text);
    }

    private static void Set(nint window, int attribute, int value) =>
        _ = DwmSetWindowAttribute(window, attribute, in value, sizeof(int));

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint window, int attribute, in int value, int size);
}
