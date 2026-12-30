using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using RedTime.Core.Statistics;

namespace RedTime.App.Controls;

/// <summary>Une barre : les jeux en bas, les logiciels au-dessus.</summary>
/// <param name="Label">Sous la barre.</param>
/// <param name="Title">Dans l'infobulle.</param>
/// <param name="Open">Ouvre cette période, ou <c>null</c> s'il n'y a rien de plus précis à montrer.</param>
public sealed record ChartBar(string Label, string Title, TimeSpan Games, TimeSpan Software, Action? Open)
{
    public TimeSpan Total => Games + Software;

    /// <summary>Parts ajoutées à la main ou importées, comprises dans les deux durées. Elles sont rayées.</summary>
    public TimeSpan AddedGames { get; init; }

    public TimeSpan AddedSoftware { get; init; }

    public TimeSpan Added => AddedGames + AddedSoftware;

    /// <summary>Temps ouvert, premier plan compris, ou <c>null</c> si seul le premier plan est montré.</summary>
    public TimeSpan? WhileOpen { get; init; }

    /// <summary>Couleur du temps ouvert.</summary>
    public bool IsSoftware { get; init; }

    public TimeSpan Height => WhileOpen > Total ? WhileOpen.Value : Total;
}

/// <summary>
/// Graphique à barres empilées, dessiné à la main : ni bibliothèque, ni animation. L'infobulle fait partie
/// du dessin, sans fenêtre de plus.
/// </summary>
public sealed class BarChart : FrameworkElement
{
    public static readonly DependencyProperty BarsProperty = DependencyProperty.Register(
        nameof(Bars),
        typeof(IReadOnlyList<ChartBar>),
        typeof(BarChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((BarChart)d).OnBarsChanged()));

    private const double FontSize = 12;
    private const double LabelHeight = 24;
    private const double TopSpace = 10;
    private const double Gap = 2;
    private const double Corner = 4;
    private const double MaxBarWidth = 40;

    // Du plus fin au plus large, pour que l'axe ait toujours de 2 à 5 pas à des valeurs rondes.
    private static readonly int[] s_steps =
    [
        60, 120, 300, 600, 900, 1800, 3600, 7200, 10_800, 14_400, 21_600, 43_200, 72_000,
        36_000 * 5, 36_000 * 10, 36_000 * 20, 36_000 * 50, 36_000 * 100, 36_000 * 200, 36_000 * 500,
    ];

    private int _hovered = -1;

    public BarChart()
    {
        Focusable = true;
        FocusVisualStyle = (Style)Application.Current.FindResource("FocusRing");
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
                (UIElementAutomationPeer.FromElement(this) as Peer)?.Announce(Describe(bars[_hovered]));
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
        for (var i = 0; i < bars.Count; i++)
        {
            var x = left + (i * slot);
            if (i == _hovered)
            {
                drawingContext.DrawRoundedRectangle(
                    (Brush)FindResource("SurfaceHover"), null, new Rect(x, 0, slot, TopSpace + height), Corner, Corner);
            }

            DrawBar(drawingContext, bars[i], x + ((slot - barWidth) / 2), barWidth, height, top);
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

    private static string Describe(ChartBar bar) =>
        (bar.WhileOpen is { } open
            ? $"{bar.Title} : {Strings.InFront} {DurationText.Compact(bar.Total)}, {Strings.WhileOpen} {DurationText.Compact(open)}"
            : $"{bar.Title} : {DurationText.Compact(bar.Total)}, {Strings.Games} {DurationText.Compact(bar.Games)}, "
                + $"{Strings.Software} {DurationText.Compact(bar.Software)}")
        + (bar.Added > TimeSpan.Zero ? $", {Format.Text(Strings.AddedPart, DurationText.Compact(bar.Added))}" : string.Empty);

    private void OnBarsChanged()
    {
        if (_hovered >= Bars?.Count)
        {
            _hovered = -1;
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
        var max = Math.Max(1, Bars!.Max(b => b.Height.TotalSeconds));
        step = Array.Find(s_steps, s => max / s <= 5);
        step = step == 0 ? s_steps[^1] : step;
        top = (int)Math.Ceiling(max / step) * step;

        // Le plus long n'est pas toujours celui du haut : « 1 h 30 » sous « 2 h ».
        var widest = 0.0;
        for (var value = step; value <= top; value += step)
        {
            widest = Math.Max(widest, Text(DurationText.Axis(value), "TextSoft").Width);
        }

        var left = Math.Ceiling(widest) + 12;
        return (left, Math.Max(1, ActualWidth - left), Math.Max(1, ActualHeight - LabelHeight - TopSpace));
    }

    private void DrawBar(DrawingContext context, ChartBar bar, double x, double width, double height, int top)
    {
        var bottom = TopSpace + height;
        if (bar.WhileOpen is { } open && open > bar.Total)
        {
            // Derrière la barre pleine, une barre cernée : la partie qui dépasse est le temps passé derrière une autre app.
            var outline = new Pen((Brush)FindResource(bar.IsSoftware ? "BlueMark" : "RedMark"), 1);
            outline.Freeze();
            context.DrawGeometry(
                (Brush)FindResource(bar.IsSoftware ? "BlueBehind" : "RedBehind"), outline, Shape(bottom, Scale(open), isTop: true));
        }

        var games = Scale(bar.Games);
        var software = Scale(bar.Software);
        if (games > 0)
        {
            Draw("RedMark", Shape(bottom, games, isTop: software == 0), bar.AddedGames / bar.Games);
        }

        if (software > 0)
        {
            var offset = games > 0 ? games + Gap : 0;
            Draw("BlueMark", Shape(bottom - offset, Math.Max(1, software - (games > 0 ? Gap : 0)), isTop: true), bar.AddedSoftware / bar.Software);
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
        double Scale(TimeSpan time) => time > TimeSpan.Zero ? Math.Max(2, height * time.TotalSeconds / top) : 0;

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
        const double Padding = 12;
        const double LineHeight = 20;
        var lines = new List<(string? Mark, FormattedText Name, FormattedText? Value)>
        {
            (null, Text(bar.Title, "TextSoft"), null),
        };
        if (bar.WhileOpen is { } open)
        {
            lines.Add((bar.IsSoftware ? "BlueMark" : "RedMark", Text(Strings.InFront, "Text"), Text(DurationText.Compact(bar.Total), "Text")));
            lines.Add((bar.IsSoftware ? "BlueBehind" : "RedBehind", Text(Strings.WhileOpen, "Text"), Text(DurationText.Compact(open), "Text")));
        }
        else
        {
            lines.Add((null, Text(DurationText.Compact(bar.Total), "Text", 17, bold: true), null));
        }

        if (bar.Games > TimeSpan.Zero && bar.Software > TimeSpan.Zero)
        {
            lines.Add(("RedMark", Text(Strings.Games, "Text"), Text(DurationText.Compact(bar.Games), "Text")));
            lines.Add(("BlueMark", Text(Strings.Software, "Text"), Text(DurationText.Compact(bar.Software), "Text")));
        }

        if (bar.Added > TimeSpan.Zero)
        {
            lines.Add((null, Text(Strings.AddedTile, "TextSoft"), Text(DurationText.Compact(bar.Added), "TextSoft")));
        }

        var width = (Padding * 2) + lines.Max(l => l.Value is null ? l.Name.Width : 14 + l.Name.Width + 18 + l.Value.Width);
        var height = (Padding * 2) + (LineHeight * lines.Count) + 2;

        // À droite de la barre, ou à gauche s'il n'y a pas la place.
        var x = center + (barWidth / 2) + 10;
        if (x + width > ActualWidth)
        {
            x = Math.Max(0, center - (barWidth / 2) - 10 - width);
        }

        var border = new Pen((Brush)FindResource("Red"), 1);
        border.Freeze();
        context.DrawRoundedRectangle((Brush)FindResource("Black"), border, new Rect(Math.Round(x) + 0.5, 4.5, Math.Ceiling(width), height), 6, 6);
        var y = 4.5 + Padding;
        foreach (var (mark, name, value) in lines)
        {
            var baseline = y + ((LineHeight - name.Height) / 2);
            if (mark is not null)
            {
                context.DrawRoundedRectangle((Brush)FindResource(mark), null, new Rect(x + Padding, y + 5, 8, 10), 2, 2);
            }

            context.DrawText(name, new Point(x + Padding + (mark is null ? 0 : 14), baseline));
            if (value is not null)
            {
                context.DrawText(value, new Point(x + width - Padding - value.Width, baseline));
            }

            y += value is null && name.Height > 18 ? LineHeight + 2 : LineHeight;
        }
    }

    private FormattedText Text(string text, string brush, double size = FontSize, bool bold = false) => new(
        text,
        Format.Culture,
        FlowDirection.LeftToRight,
        new Typeface(
            (FontFamily)FindResource(bold ? "TitleFont" : "TextFont"),
            FontStyles.Normal,
            bold ? FontWeights.SemiBold : FontWeights.Normal,
            FontStretches.Normal),
        size,
        (Brush)FindResource(brush),
        VisualTreeHelper.GetDpi(this).PixelsPerDip);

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
            return $"{Strings.ChartLabel}. " + string.Join("; ", bars.Where(b => b.Total > TimeSpan.Zero).Select(Describe));
        }

        protected override string GetHelpTextCore() => Strings.ChartHelp;
    }
}
