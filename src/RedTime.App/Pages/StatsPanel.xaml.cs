using System.Windows;
using System.Windows.Controls;

namespace RedTime.App.Pages;

public partial class StatsPanel : UserControl
{
    public static readonly DependencyProperty CornerProperty =
        DependencyProperty.Register(nameof(Corner), typeof(object), typeof(StatsPanel));

    public StatsPanel() => InitializeComponent();

    /// <summary>Ce qui se place juste au-dessus du graphique, à droite.</summary>
    public object? Corner
    {
        get => GetValue(CornerProperty);
        set => SetValue(CornerProperty, value);
    }
}
