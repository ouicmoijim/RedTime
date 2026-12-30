using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace RedTime.App.Controls;

/// <summary>Barre horizontale d'un classement : les jeux, puis les logiciels. Elle s'allonge quand la page s'ouvre.</summary>
public sealed class ShareBar : Control
{
    public static readonly StyledProperty<double> GamesProperty = AvaloniaProperty.Register<ShareBar, double>(nameof(Games));
    public static readonly StyledProperty<double> SoftwareProperty = AvaloniaProperty.Register<ShareBar, double>(nameof(Software));

    private const double Gap = 2;

    private readonly Growth _growth;

    static ShareBar() => AffectsRender<ShareBar>(GamesProperty, SoftwareProperty);

    public ShareBar()
    {
        _growth = new Growth(this, InvalidateVisual);
        Loaded += (_, _) => _growth.Play();
    }

    /// <summary>Part de la largeur, de 0 à 1.</summary>
    public double Games
    {
        get => GetValue(GamesProperty);
        set => SetValue(GamesProperty, value);
    }

    public double Software
    {
        get => GetValue(SoftwareProperty);
        set => SetValue(SoftwareProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var (width, height) = (Bounds.Width, Bounds.Height);
        var radius = height / 2;
        context.DrawRectangle(Look.Brush("Line"), null, new Rect(0, 0, width, height), radius, radius);

        var grown = Motion.Ease(_growth.Value);
        if (grown == 0 || width <= height)
        {
            return;
        }

        var games = Games > 0 ? Math.Max(height, Games * width * grown) : 0;
        var software = Software > 0 ? Math.Max(height, Software * width * grown) : 0;
        if (games > 0)
        {
            context.DrawRectangle(Look.Brush("RedMark"), null, new Rect(0, 0, Math.Min(games, width), height), radius, radius);
        }

        if (software > 0)
        {
            var start = games > 0 ? Math.Min(games + Gap, width - height) : 0;
            context.DrawRectangle(Look.Brush("BlueMark"), null, new Rect(start, 0, Math.Clamp(software, 0, width - start), height), radius, radius);
        }
    }
}
