using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;

namespace RedTime.App.Controls;

/// <summary>Trait vert sur la frise d'aujourd'hui : l'heure qu'il est. Posé par-dessus <see cref="DayStrip"/>.</summary>
public sealed class NowMark : FrameworkElement
{
    public static readonly DependencyProperty DayProperty = DependencyProperty.Register(
        nameof(Day), typeof(StripDay), typeof(NowMark), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public NowMark() => IsHitTestVisible = false;

    public StripDay? Day
    {
        get => (StripDay?)GetValue(DayProperty);
        set => SetValue(DayProperty, value);
    }

    // Les heures sont lues dans la liste des sessions.
    protected override AutomationPeer? OnCreateAutomationPeer() => null;

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (Day is not { Elapsed: > 0 and < 1 } day)
        {
            return;
        }

        var x = Math.Round(day.Elapsed * ActualWidth);
        var brush = (Brush)FindResource("Green");
        drawingContext.DrawRectangle(brush, null, new Rect(x - 1, 0, 2, DayStrip.BandHeight));
        drawingContext.DrawEllipse(brush, null, new Point(x, -1), 4, 4);
    }
}
