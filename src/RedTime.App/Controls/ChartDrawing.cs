using System.Windows;
using System.Windows.Media;

namespace RedTime.App.Controls;

/// <summary>Une ligne d'infobulle.</summary>
/// <param name="Mark">Pinceau du petit repère de couleur, ou <c>null</c>.</param>
/// <param name="Value">À droite, ou <c>null</c>.</param>
internal sealed record TooltipLine(string? Mark, FormattedText Name, FormattedText? Value = null);

/// <summary>Ce que les graphiques dessinent de la même façon.</summary>
internal static class ChartDrawing
{
    public const double FontSize = 12;

    private const double Padding = 12;
    private const double LineHeight = 20;

    public static FormattedText Text(FrameworkElement chart, string text, string brush, double size = FontSize, bool bold = false) => new(
        text,
        Format.Culture,
        FlowDirection.LeftToRight,
        new Typeface(
            (FontFamily)chart.FindResource(bold ? "TitleFont" : "TextFont"),
            FontStyles.Normal,
            bold ? FontWeights.SemiBold : FontWeights.Normal,
            FontStretches.Normal),
        size,
        (Brush)chart.FindResource(brush),
        VisualTreeHelper.GetDpi(chart).PixelsPerDip);

    /// <summary>Dessine l'infobulle dans le graphique, sans fenêtre de plus.</summary>
    /// <param name="from">Bord gauche de ce qu'elle explique.</param>
    /// <param name="to">Bord droit.</param>
    public static void Tooltip(DrawingContext context, FrameworkElement chart, IReadOnlyList<TooltipLine> lines, double from, double to, double top)
    {
        var width = (Padding * 2) + lines.Max(l => l.Value is null ? l.Name.Width : 14 + l.Name.Width + 18 + l.Value.Width);
        var height = (Padding * 2) + (LineHeight * lines.Count) + 2;

        // À droite, ou à gauche s'il n'y a pas la place.
        var x = to + 10;
        if (x + width > chart.ActualWidth)
        {
            x = Math.Max(0, from - 10 - width);
        }

        var border = new Pen((Brush)chart.FindResource("Red"), 1);
        border.Freeze();
        context.DrawRoundedRectangle(
            (Brush)chart.FindResource("Black"), border, new Rect(Math.Round(x) + 0.5, top + 0.5, Math.Ceiling(width), height), 6, 6);
        var y = top + 0.5 + Padding;
        foreach (var (mark, name, value) in lines)
        {
            var baseline = y + ((LineHeight - name.Height) / 2);
            if (mark is not null)
            {
                context.DrawRoundedRectangle((Brush)chart.FindResource(mark), null, new Rect(x + Padding, y + 5, 8, 10), 2, 2);
            }

            context.DrawText(name, new Point(x + Padding + (mark is null ? 0 : 14), baseline));
            if (value is not null)
            {
                context.DrawText(value, new Point(x + width - Padding - value.Width, baseline));
            }

            y += value is null && name.Height > 18 ? LineHeight + 2 : LineHeight;
        }
    }
}
