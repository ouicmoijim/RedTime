using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace RedTime.App.Controls;

/// <summary>Couleurs et polices du thème, pour ce qui est dessiné par le code.</summary>
internal static class Look
{
    public static IBrush Brush(string name) => (IBrush)Application.Current!.FindResource(name)!;

    public static Typeface Font(bool bold = false) =>
        new((FontFamily)Application.Current!.FindResource(bold ? "TitleFont" : "TextFont")!, weight: bold ? FontWeight.SemiBold : FontWeight.Normal);
}
