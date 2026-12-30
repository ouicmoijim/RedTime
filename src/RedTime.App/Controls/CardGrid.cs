using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Controls;

/// <summary>Cartes de même taille, sur autant de colonnes que la largeur en permet.</summary>
public sealed class CardGrid : Panel
{
    private int _columns = 1;

    /// <summary>Largeur sous laquelle une carte devient illisible, marge comprise.</summary>
    public double MinCard { get; set; } = 285;

    protected override Size MeasureOverride(Size availableSize)
    {
        // Sur un seul rang, les cartes se partagent toute la largeur.
        var fitting = double.IsInfinity(availableSize.Width) ? InternalChildren.Count : (int)(availableSize.Width / MinCard);
        _columns = Math.Clamp(fitting, 1, Math.Max(1, InternalChildren.Count));
        var cell = new Size(double.IsInfinity(availableSize.Width) ? MinCard : availableSize.Width / _columns, double.PositiveInfinity);
        var height = 0.0;
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(cell);
            height = Math.Max(height, child.DesiredSize.Height);
        }

        return new Size(cell.Width * _columns, height * Rows);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (width, height) = (finalSize.Width / _columns, finalSize.Height / Math.Max(1, Rows));
        for (var i = 0; i < InternalChildren.Count; i++)
        {
            InternalChildren[i].Arrange(new Rect(i % _columns * width, i / _columns * height, width, height));
        }

        return finalSize;
    }

    private int Rows => (InternalChildren.Count + _columns - 1) / _columns;
}
