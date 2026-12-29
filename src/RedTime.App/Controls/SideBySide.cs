using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Controls;

/// <summary>
/// Deux éléments : le second à droite du premier, ou dessous quand la fenêtre est trop étroite. Garde lisibles un
/// titre et son bouton dans une petite fenêtre, ou quand Windows agrandit tout.
/// </summary>
public sealed class SideBySide : Panel
{
    private const double Gap = 20;
    private const double StackedGap = 10;

    private bool _isStacked;

    /// <summary>Largeur sous laquelle le premier élément devient illisible.</summary>
    public double MinMain { get; set; } = 200;

    protected override Size MeasureOverride(Size availableSize)
    {
        var (main, side) = (InternalChildren[0], InternalChildren[1]);
        side.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        if (side.Visibility == Visibility.Collapsed)
        {
            _isStacked = false;
            main.Measure(availableSize);
            return main.DesiredSize;
        }

        var forMain = availableSize.Width - side.DesiredSize.Width - Gap;
        _isStacked = forMain < MinMain;
        if (_isStacked)
        {
            main.Measure(availableSize);
            side.Measure(availableSize);
            return new Size(
                Math.Max(main.DesiredSize.Width, side.DesiredSize.Width),
                main.DesiredSize.Height + StackedGap + side.DesiredSize.Height);
        }

        main.Measure(new Size(forMain, availableSize.Height));
        return new Size(
            main.DesiredSize.Width + Gap + side.DesiredSize.Width,
            Math.Max(main.DesiredSize.Height, side.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (main, side) = (InternalChildren[0], InternalChildren[1]);
        var (width, height) = (Math.Min(side.DesiredSize.Width, finalSize.Width), side.DesiredSize.Height);
        if (_isStacked)
        {
            main.Arrange(new Rect(0, 0, finalSize.Width, main.DesiredSize.Height));
            side.Arrange(new Rect(0, main.DesiredSize.Height + StackedGap, width, height));
            return finalSize;
        }

        var space = side.Visibility == Visibility.Collapsed ? 0 : width + Gap;
        main.Arrange(new Rect(0, 0, Math.Max(0, finalSize.Width - space), finalSize.Height));
        side.Arrange(new Rect(finalSize.Width - width, 0, width, finalSize.Height));
        return finalSize;
    }
}
