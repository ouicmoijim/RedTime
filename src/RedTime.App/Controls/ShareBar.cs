using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;

namespace RedTime.App.Controls;

/// <summary>Barre horizontale d'un classement : les jeux, puis les logiciels.</summary>
public sealed class ShareBar : FrameworkElement
{
    public static readonly DependencyProperty GamesProperty = Register(nameof(Games));
    public static readonly DependencyProperty SoftwareProperty = Register(nameof(Software));

    private const double Gap = 2;

    /// <summary>Part de la largeur, de 0 à 1.</summary>
    public double Games
    {
        get => (double)GetValue(GamesProperty);
        set => SetValue(GamesProperty, value);
    }

    public double Software
    {
        get => (double)GetValue(SoftwareProperty);
        set => SetValue(SoftwareProperty, value);
    }

    // Les mêmes nombres sont écrits à côté.
    protected override AutomationPeer? OnCreateAutomationPeer() => null;

    protected override void OnRender(DrawingContext drawingContext)
    {
        var (width, height) = (ActualWidth, ActualHeight);
        var radius = height / 2;
        drawingContext.DrawRoundedRectangle((Brush)FindResource("Line"), null, new Rect(0, 0, width, height), radius, radius);

        var games = Games > 0 ? Math.Max(height, Games * width) : 0;
        var software = Software > 0 ? Math.Max(height, Software * width) : 0;
        if (games > 0)
        {
            drawingContext.DrawRoundedRectangle((Brush)FindResource("RedMark"), null, new Rect(0, 0, Math.Min(games, width), height), radius, radius);
        }

        if (software > 0)
        {
            var start = games > 0 ? Math.Min(games + Gap, width - height) : 0;
            drawingContext.DrawRoundedRectangle(
                (Brush)FindResource("BlueMark"), null, new Rect(start, 0, Math.Clamp(software, 0, width - start), height), radius, radius);
        }
    }

    private static DependencyProperty Register(string name) => DependencyProperty.Register(
        name, typeof(double), typeof(ShareBar), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
}
