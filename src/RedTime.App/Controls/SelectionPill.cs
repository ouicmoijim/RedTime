using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace RedTime.App.Controls;

/// <summary>
/// Fond rouge du choix sélectionné, placé derrière les éléments d'une <see cref="ListBox"/>, dans son modèle.
/// Il glisse d'un choix à l'autre.
/// </summary>
public sealed class SelectionPill : FrameworkElement
{
    private static readonly DependencyProperty s_areaProperty = DependencyProperty.Register(
        "Area", typeof(Rect), typeof(SelectionPill), new FrameworkPropertyMetadata(default(Rect), FrameworkPropertyMetadataOptions.AffectsRender));

    private ListBox? _list;
    private object? _selected;

    public SelectionPill()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) =>
        {
            Leave();
            _list = (ListBox)TemplatedParent;
            _selected = _list.SelectedItem;
            _list.SelectionChanged += OnSelected;

            // La liste change aussi de taille ou de forme : fenêtre plus étroite, autre langue.
            _list.LayoutUpdated += OnLayout;
            Follow();
        };
        Unloaded += (_, _) => Leave();
    }

    public double Radius { get; set; } = 6;

    // La liste dit déjà quel choix est sélectionné.
    protected override AutomationPeer? OnCreateAutomationPeer() => null;

    protected override void OnRender(DrawingContext drawingContext)
    {
        var area = (Rect)GetValue(s_areaProperty);
        if (area.Width > 0)
        {
            drawingContext.DrawRoundedRectangle((Brush)FindResource("Red"), null, area, Radius, Radius);
        }
    }

    private void OnSelected(object sender, SelectionChangedEventArgs e) => Follow();

    private void OnLayout(object? sender, EventArgs e) => Follow();

    private void Leave()
    {
        if (_list is not null)
        {
            _list.SelectionChanged -= OnSelected;
            _list.LayoutUpdated -= OnLayout;
            _list = null;
        }
    }

    private void Follow()
    {
        var selected = _list!.SelectedItem;
        var area = default(Rect);
        if (selected is not null && _list.ItemContainerGenerator.ContainerFromItem(selected) is ListBoxItem { IsVisible: true } item)
        {
            area = new Rect(item.TranslatePoint(default, this), item.RenderSize);
        }

        var target = (Rect)GetAnimationBaseValue(s_areaProperty);
        if (area == target)
        {
            return;
        }

        var from = (Rect)GetValue(s_areaProperty);
        var glides = !Equals(selected, _selected) && Motion.IsOn && from.Width > 0 && area.Width > 0;
        _selected = selected;
        SetValue(s_areaProperty, area);
        BeginAnimation(s_areaProperty, glides
            ? new RectAnimation(from, area, Motion.Glide) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop }
            : null);
    }
}
