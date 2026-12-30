using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace RedTime.App.Controls;

/// <summary>
/// Une icône au trait. Windows a une police d'icônes, pas Linux : les mêmes caractères sont donc dessinés ici, dans
/// un carré de 24 points.
/// </summary>
public sealed class Icon : TemplatedControl
{
    public static readonly StyledProperty<string?> GlyphProperty = AvaloniaProperty.Register<Icon, string?>(nameof(Glyph));

    private const double Side = 24;

    private static readonly Dictionary<char, Geometry> s_shapes = new Dictionary<char, string>
    {
        // Pages.
        ['\uE80F'] = "M3,11 L12,3.5 L21,11 M5.5,9.5 V20 H18.5 V9.5 M10,20 V14 H14 V20",
        ['\uE8F1'] = "M4,4 H8 V20 H4 Z M8,4 H12 V20 H8 Z M13.5,5 L17.2,4 L21,19 L17.2,20 Z",
        ['\uE8B7'] = "M3,6 H9.5 L11.5,8.5 H21 V19 H3 Z",
        ['\uE787'] = "M4,6 H20 V20 H4 Z M4,10.5 H20 M8,3.5 V8 M16,3.5 V8",
        ['\uE734'] = "M12,3.5 L14.6,9.2 L20.8,9.9 L16.2,14.1 L17.5,20.2 L12,17.1 L6.5,20.2 L7.8,14.1 L3.2,9.9 L9.4,9.2 Z",
        ['\uED1A'] = "M3,12 C6,7 9,5.5 12,5.5 C15,5.5 18,7 21,12 C18,17 15,18.5 12,18.5 C9,18.5 6,17 3,12 Z M12,9 A3,3 0 1 1 11.99,9 M4.5,20 L19.5,4",
        ['\uE713'] = "M4,7 H13 M18,7 H20 M4,17 H6 M11,17 H20 M15.5,4.5 A2.5,2.5 0 1 1 15.49,4.5 M8.5,14.5 A2.5,2.5 0 1 1 8.49,14.5",

        // Boutons.
        ['\uE7E8'] = "M12,3 V11.5 M7.2,6 A8,8 0 1 0 16.8,6",
        ['\uE711'] = "M5.5,5.5 L18.5,18.5 M18.5,5.5 L5.5,18.5",
        ['\uE72B'] = "M20,12 H4.5 M11,5 L4,12 L11,19",
        ['\uE70D'] = "M4,8 L12,16 L20,8",
        ['\uE76B'] = "M15.5,4 L7.5,12 L15.5,20",
        ['\uE76C'] = "M8.5,4 L16.5,12 L8.5,20",
        ['\uE892'] = "M12,4 L4,12 L12,20 M20,4 L12,12 L20,20",
        ['\uE893'] = "M12,4 L20,12 L12,20 M4,4 L12,12 L4,20",
        ['\uE73E'] = "M4,12.5 L9.5,18 L20,6.5",
        ['\uE710'] = "M12,4 V20 M4,12 H20",
        ['\uE70F'] = "M4,20 L5,15.5 L16,4.5 L19.5,8 L8.5,19 Z M13.5,7 L17,10.5",
        ['\uE74D'] = "M4,6.5 H20 M9,6.5 V4 H15 V6.5 M6,6.5 L7,20 H17 L18,6.5 M10,10 V16.5 M14,10 V16.5",
        ['\uE8AC'] = "M9,5 H3.5 V19 H9 M15,5 H20.5 V19 H15 M12,3 V21 M10,3 H14 M10,21 H14",
    }.ToDictionary(p => p.Key, p => (Geometry)StreamGeometry.Parse(p.Value));

    static Icon() => AffectsRender<Icon>(GlyphProperty, ForegroundProperty, FontSizeProperty);

    public Icon()
    {
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        Focusable = false;
    }

    public string? Glyph
    {
        get => GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    /// <summary>Les icônes déjà dessinées, pour vérifier qu'aucune page n'en demande une autre.</summary>
    internal static IReadOnlyCollection<char> Known => s_shapes.Keys;

    public override void Render(DrawingContext context)
    {
        if (Glyph is not [var glyph, ..] || !s_shapes.TryGetValue(glyph, out var shape))
        {
            return;
        }

        var side = Math.Min(Bounds.Width, Bounds.Height);
        var scale = side / Side;
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation((Bounds.Width - side) / 2, (Bounds.Height - side) / 2)))
        {
            // Le trait garde la même épaisseur à l'écran, sauf en grand.
            var pen = new Pen(Foreground, Math.Max(1.4, side / 26) / scale, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            context.DrawGeometry(null, pen, shape);
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(FontSize, FontSize);
}
