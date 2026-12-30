using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using RedTime.Core.Statistics;

namespace RedTime.App.Controls;

/// <summary>
/// Graphique à barres empilées, dessiné à la main, sans bibliothèque. Les barres montent de zéro quand la page
/// s'ouvre ou que la période change. L'infobulle fait partie du dessin, sans fenêtre de plus.
/// </summary>
public sealed class BarChart : FrameworkElement
{
    public static readonly DependencyProperty BarsProperty = DependencyProperty.Register(
        nameof(Bars),
        typeof(IReadOnlyList<ChartBar>),
        typeof(BarChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((BarChart)d).OnBarsChanged(e.OldValue as IReadOnlyList<ChartBar>)));

    private static readonly DependencyProperty s_progressProperty = DependencyProperty.Register(
        "Progress", typeof(double), typeof(BarChart), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double LabelHeight = 24;
    private const double TopSpace = 10;
    private const double Gap = 2;
    private const double Corner = 4;
    private const double MaxBarWidth = 40;

    // Part de l'animation entre le départ de la première barre et celui de la dernière : elles montent en vague.
    private const double Wave = 0.45;

    private int _hovered = -1;

    // D'où partent les barres, en part de la hauteur. Rien : elles partent de zéro.
    private BarHeights[]? _from;
    private BarHeights[] _shown = [];

    public BarChart()
    {
        Focusable = true;
        FocusVisualStyle = (Style)Application.Current.FindResource("FocusRing");
        Loaded += (_, _) => Grow(null);
    }

    public IReadOnlyList<ChartBar>? Bars
    {
        get => (IReadOnlyList<ChartBar>?)GetValue(BarsProperty);
        set => SetValue(BarsProperty, value);
    }

    private int Hovered
    {
        get => _hovered;
        set
        {
            if (_hovered == value)
            {
                return;
            }

            _hovered = value;
            Cursor = value >= 0 && Bars![value].Open is not null ? Cursors.Hand : null;
            InvalidateVisual();
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(0, double.IsInfinity(availableSize.Height) ? 240 : availableSize.Height);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Hovered = IndexAt(e.GetPosition(this).X);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        Hovered = -1;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        Activate(IndexAt(e.GetPosition(this).X));
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        Hovered = -1;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Bars is not { Count: > 0 } bars)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Left or Key.Right:
                Hovered = _hovered < 0
                    ? (e.Key == Key.Left ? bars.Count - 1 : 0)
                    : Math.Clamp(_hovered + (e.Key == Key.Left ? -1 : 1), 0, bars.Count - 1);
                (UIElementAutomationPeer.FromElement(this) as Peer)?.Announce(bars[_hovered].Describe());
                e.Handled = true;
                break;
            case Key.Enter or Key.Space when _hovered >= 0:
                Activate(_hovered);
                e.Handled = true;
                break;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    protected override void OnRender(DrawingContext drawingContext)
    {
        // Sans ce fond, la souris ne serait vue que sur les barres.
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (Bars is not { Count: > 0 } bars)
        {
            return;
        }

        var (left, width, height) = Plot(out var step, out var top);
        var line = new Pen((Brush)FindResource("Line"), 1);
        line.Freeze();
        var pixel = 1 / VisualTreeHelper.GetDpi(this).DpiScaleX;
        for (var value = 0; value <= top; value += step)
        {
            var y = Math.Round((TopSpace + height - (height * value / top)) / pixel) * pixel;
            drawingContext.DrawLine(line, new Point(left, y - (pixel / 2)), new Point(left + width, y - (pixel / 2)));
            if (value > 0)
            {
                var text = Text(DurationText.Axis(value), "TextSoft");
                drawingContext.DrawText(text, new Point(left - 10 - text.Width, y - (text.Height / 2)));
            }
        }

        var slot = width / bars.Count;
        var barWidth = Math.Max(2, Math.Min(MaxBarWidth, Math.Round(slot * 0.64)));
        var labels = bars.Select(b => Text(b.Label, "TextSoft")).ToList();
        var every = Math.Max(1, (int)Math.Ceiling((labels.Max(l => l.Width) + 8) / slot));
        if (_shown.Length != bars.Count)
        {
            _shown = new BarHeights[bars.Count];
        }

        var progress = (double)GetValue(s_progressProperty);
        for (var i = 0; i < bars.Count; i++)
        {
            var x = left + (i * slot);
            if (i == _hovered)
            {
                drawingContext.DrawRoundedRectangle(
                    (Brush)FindResource("SurfaceHover"), null, new Rect(x, 0, slot, TopSpace + height), Corner, Corner);
            }

            var start = bars.Count > 1 ? Wave * i / (bars.Count - 1) : 0;
            _shown[i] = BarHeights.Between(_from?[i] ?? default, BarHeights.Of(bars[i], top), Motion.Ease((progress - start) / (1 - Wave)));
            DrawBar(drawingContext, bars[i], _shown[i], x + ((slot - barWidth) / 2), barWidth, height);
            if (i % every == 0)
            {
                drawingContext.DrawText(labels[i], new Point(x + ((slot - labels[i].Width) / 2), TopSpace + height + 7));
            }
        }

        if (_hovered >= 0)
        {
            DrawTooltip(drawingContext, bars[_hovered], left + ((_hovered + 0.5) * slot), barWidth);
        }
    }

    private void OnBarsChanged(IReadOnlyList<ChartBar>? old)
    {
        if (_hovered >= Bars?.Count)
        {
            _hovered = -1;
        }

        if (!IsLoaded || Bars is not { Count: > 0 } bars)
        {
            _from = null;
            return;
        }

        if (old is null || !old.Select(b => b.Title).SequenceEqual(bars.Select(b => b.Title)))
        {
            Grow(null);
            return;
        }

        // Même période : un filtre fait glisser les barres vers leur nouvelle hauteur. Une minute de plus ne se voit pas.
        // Des barres déjà en mouvement gardent leur élan et visent les nouvelles valeurs.
        Plot(out _, out var top);
        if ((double)GetValue(s_progressProperty) == 1 && _shown.Length == bars.Count
            && bars.Where((b, i) => BarHeights.Of(b, top).IsFarFrom(_shown[i])).Any())
        {
            Grow([.. _shown]);
        }
    }

    private void Grow(BarHeights[]? from)
    {
        _from = from;
        if (Motion.IsOn)
        {
            Motion.Play(this, s_progressProperty, Motion.Growth, Motion.Arrival);
        }
    }

    private void Activate(int index)
    {
        if (index >= 0 && Bars![index].Open is { } open)
        {
            Hovered = -1;
            open();
        }
    }

    private int IndexAt(double x)
    {
        if (Bars is not { Count: > 0 } bars)
        {
            return -1;
        }

        var (left, width, _) = Plot(out _, out _);
        return x < left || x >= left + width ? -1 : Math.Min(bars.Count - 1, (int)((x - left) / (width / bars.Count)));
    }

    /// <summary>Zone des barres et échelle verticale.</summary>
    private (double Left, double Width, double Height) Plot(out int step, out int top)
    {
        (step, top) = ChartBar.Scale(Bars!);

        // Le plus long n'est pas toujours celui du haut : « 1 h 30 » sous « 2 h ».
        var widest = 0.0;
        for (var value = step; value <= top; value += step)
        {
            widest = Math.Max(widest, Text(DurationText.Axis(value), "TextSoft").Width);
        }

        var left = Math.Ceiling(widest) + 12;
        return (left, Math.Max(1, ActualWidth - left), Math.Max(1, ActualHeight - LabelHeight - TopSpace));
    }

    private void DrawBar(DrawingContext context, ChartBar bar, BarHeights shown, double x, double width, double height)
    {
        var bottom = TopSpace + height;
        if (bar.WhileOpen > bar.Total && shown.Open > 0)
        {
            // Derrière la barre pleine, une barre cernée : la partie qui dépasse est le temps passé derrière une autre app.
            var outline = new Pen((Brush)FindResource(bar.IsSoftware ? "BlueMark" : "RedMark"), 1);
            outline.Freeze();
            context.DrawGeometry(
                (Brush)FindResource(bar.IsSoftware ? "BlueBehind" : "RedBehind"), outline, Shape(bottom, Scale(shown.Open), isTop: true));
        }

        var games = Scale(shown.Games);
        var software = Scale(shown.Software);
        if (games > 0)
        {
            Draw("RedMark", Shape(bottom, games, isTop: software == 0), Part(bar.AddedGames, bar.Games));
        }

        if (software > 0)
        {
            var offset = games > 0 ? games + Gap : 0;
            Draw("BlueMark", Shape(bottom - offset, Math.Max(1, software - (games > 0 ? Gap : 0)), isTop: true), Part(bar.AddedSoftware, bar.Software));
        }

        // Le temps ajouté est rayé, en haut de sa couleur.
        void Draw(string brush, Geometry shape, double added)
        {
            context.DrawGeometry((Brush)FindResource(brush), null, shape);
            if (added > 0)
            {
                var area = shape.Bounds;
                context.PushClip(new RectangleGeometry(area with { Height = Math.Min(area.Height, area.Height * added) }));
                context.DrawGeometry((Brush)FindResource("Hatch"), null, shape);
                context.Pop();
            }
        }

        // Une minute dans une année se voit encore.
        double Scale(double part) => part > 0 ? Math.Max(2, height * part) : 0;

        static double Part(TimeSpan added, TimeSpan whole) => whole > TimeSpan.Zero ? added / whole : 0;

        StreamGeometry Shape(double from, double size, bool isTop)
        {
            var radius = isTop ? Math.Min(Corner, Math.Min(width / 2, size)) : 0;
            var geometry = new StreamGeometry();
            using (var path = geometry.Open())
            {
                path.BeginFigure(new Point(x, from), isFilled: true, isClosed: true);
                path.LineTo(new Point(x, from - size + radius), true, false);
                path.ArcTo(new Point(x + radius, from - size), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
                path.LineTo(new Point(x + width - radius, from - size), true, false);
                path.ArcTo(new Point(x + width, from - size + radius), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
                path.LineTo(new Point(x + width, from), true, false);
            }

            geometry.Freeze();
            return geometry;
        }
    }

    private void DrawTooltip(DrawingContext context, ChartBar bar, double center, double barWidth)
    {
        var lines = new List<TooltipLine> { new(null, Text(bar.Title, "TextSoft")) };
        if (bar.WhileOpen is { } open)
        {
            lines.Add(new(bar.IsSoftware ? "BlueMark" : "RedMark", Text(Strings.InFront, "Text"), Text(DurationText.Compact(bar.Total), "Text")));
            lines.Add(new(bar.IsSoftware ? "BlueBehind" : "RedBehind", Text(Strings.WhileOpen, "Text"), Text(DurationText.Compact(open), "Text")));
        }
        else
        {
            lines.Add(new(null, Text(DurationText.Compact(bar.Total), "Text", 17, bold: true)));
        }

        if (bar.Games > TimeSpan.Zero && bar.Software > TimeSpan.Zero)
        {
            lines.Add(new("RedMark", Text(Strings.Games, "Text"), Text(DurationText.Compact(bar.Games), "Text")));
            lines.Add(new("BlueMark", Text(Strings.Software, "Text"), Text(DurationText.Compact(bar.Software), "Text")));
        }

        if (bar.Added > TimeSpan.Zero)
        {
            lines.Add(new(null, Text(Strings.AddedTile, "TextSoft"), Text(DurationText.Compact(bar.Added), "TextSoft")));
        }

        ChartDrawing.Tooltip(context, this, lines, center - (barWidth / 2), center + (barWidth / 2), top: 4);
    }

    private FormattedText Text(string text, string brush, double size = ChartDrawing.FontSize, bool bold = false) =>
        ChartDrawing.Text(this, text, brush, size, bold);

    /// <summary>Un lecteur d'écran lit toutes les barres, ou celle choisie avec les flèches.</summary>
    private sealed class Peer(BarChart chart) : FrameworkElementAutomationPeer(chart)
    {
        public void Announce(string text) =>
            RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, text, "bar");

        protected override string GetClassNameCore() => nameof(BarChart);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string GetNameCore()
        {
            var bars = chart.Bars ?? [];
            return $"{Strings.ChartLabel}. " + string.Join("; ", bars.Where(b => b.Total > TimeSpan.Zero).Select(b => b.Describe()));
        }

        protected override string GetHelpTextCore() => Strings.ChartHelp;
    }
}
