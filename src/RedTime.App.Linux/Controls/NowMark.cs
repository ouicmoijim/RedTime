using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace RedTime.App.Controls;

/// <summary>Trait vert sur la frise d'aujourd'hui : l'heure qu'il est. Posé par-dessus <see cref="DayStrip"/>.</summary>
public sealed class NowMark : Control
{
    public static readonly StyledProperty<StripDay?> DayProperty = AvaloniaProperty.Register<NowMark, StripDay?>(nameof(Day));

    static NowMark() => AffectsRender<NowMark>(DayProperty);

    public NowMark() => IsHitTestVisible = false;

    public StripDay? Day
    {
        get => GetValue(DayProperty);
        set => SetValue(DayProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Day is not { Elapsed: > 0 and < 1 } day)
        {
            return;
        }

        var x = Math.Round(day.Elapsed * Bounds.Width);
        var brush = Look.Brush("Green");
        context.DrawRectangle(brush, null, new Rect(x - 1, 0, 2, DayStrip.BandHeight));
        context.DrawEllipse(brush, null, new Point(x, -1), 4, 4);
    }
}
