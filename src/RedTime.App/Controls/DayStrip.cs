using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using RedTime.Core.Statistics;

namespace RedTime.App.Controls;

/// <summary>Un moment de la journée passé sur une app.</summary>
/// <param name="From">Début, de 0 (minuit) à 1 (minuit suivant).</param>
/// <param name="Hours">« 20 h 10 – 22 h 24 ».</param>
/// <param name="Time">Temps de l'app.</param>
/// <param name="Others">Temps d'autres apps au même moment, trop court pour avoir son propre bloc.</param>
public sealed record StripBlock(
    string Name, ImageSource? Image, bool IsSoftware, bool IsAdded, double From, double To, string Hours, TimeSpan Time, TimeSpan Others, Action Open);

/// <summary>Une heure écrite sous la frise.</summary>
public sealed record StripHour(double At, int Hour, string Label);

/// <param name="Elapsed">Part de la journée déjà passée.</param>
public sealed record StripDay(DateOnly Date, IReadOnlyList<StripBlock> Blocks, IReadOnlyList<StripHour> Hours, double Elapsed);

/// <summary>
/// La journée de minuit à minuit, avec l'app au premier plan à chaque moment. Dessinée à la main, comme
/// <see cref="BarChart"/>. Elle se déroule de minuit à minuit quand on l'ouvre. L'infobulle dépasse sous la frise,
/// par-dessus la suite de la page.
/// </summary>
public sealed class DayStrip : FrameworkElement
{
    public static readonly DependencyProperty DayProperty = DependencyProperty.Register(
        nameof(Day),
        typeof(StripDay),
        typeof(DayStrip),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((DayStrip)d).OnDayChanged(e.OldValue as StripDay)));

    internal const double BandHeight = 44;

    private static readonly DependencyProperty s_progressProperty = DependencyProperty.Register(
        "Progress", typeof(double), typeof(DayStrip), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double LabelHeight = 24;
    private const double Corner = 3;
    private const double IconSide = 20;
    private const double MinIconSide = 12;
    private const double MaxNameWidth = 260;

    private int _hovered = -1;

    public DayStrip()
    {
        Focusable = true;
        FocusVisualStyle = (Style)Application.Current.FindResource("FocusRing");
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        Loaded += (_, _) => Unroll();
    }

    public StripDay? Day
    {
        get => (StripDay?)GetValue(DayProperty);
        set => SetValue(DayProperty, value);
    }

    private int Hovered
    {
        get => _hovered;
        set
        {
            if (_hovered != value)
            {
                _hovered = value;
                Cursor = value >= 0 ? Cursors.Hand : null;
                InvalidateVisual();
            }
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(0, BandHeight + LabelHeight);

    // Toute la bande réagit, trous compris, mais pas l'infobulle qui dépasse dessous.
    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters) =>
        new Rect(RenderSize).Contains(hitTestParameters.HitPoint) ? new PointHitTestResult(this, hitTestParameters.HitPoint) : null;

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
        if (Day is not { Blocks: { Count: > 0 } blocks })
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Left or Key.Right:
                Hovered = _hovered < 0
                    ? (e.Key == Key.Left ? blocks.Count - 1 : 0)
                    : Math.Clamp(_hovered + (e.Key == Key.Left ? -1 : 1), 0, blocks.Count - 1);
                (UIElementAutomationPeer.FromElement(this) as Peer)?.Announce(Describe(blocks[_hovered]));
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
        if (Day is not { } day)
        {
            return;
        }

        // Le reste de la journée d'aujourd'hui est plus sombre que les heures déjà passées.
        var elapsed = Snap(day.Elapsed * ActualWidth);
        drawingContext.DrawRectangle((Brush)FindResource("Surface"), null, new Rect(0, 0, ActualWidth, BandHeight));
        drawingContext.DrawRectangle((Brush)FindResource("Line"), null, new Rect(0, 0, elapsed, BandHeight));
        DrawHours(drawingContext, day.Hours);

        var unrolled = Motion.Ease((double)GetValue(s_progressProperty)) * ActualWidth;
        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, unrolled, BandHeight)));
        for (var i = 0; i < day.Blocks.Count; i++)
        {
            var area = AreaOf(day.Blocks, i);
            if (area.Left < unrolled)
            {
                DrawBlock(drawingContext, day.Blocks[i], area);
            }
        }

        drawingContext.Pop();
        if (_hovered >= 0)
        {
            var area = AreaOf(day.Blocks, _hovered);
            var outline = new Pen((Brush)FindResource("Text"), 2);
            outline.Freeze();
            drawingContext.DrawRoundedRectangle(null, outline, Rect.Inflate(area, 1, 1), Corner + 1, Corner + 1);
            DrawTooltip(drawingContext, day.Blocks[_hovered], area);
        }
    }

    private static string Describe(StripBlock block) =>
        $"{block.Name}, {block.Hours}, {DurationText.Compact(block.Time)}"
        + (block.Others >= TimeSpan.FromMinutes(1) ? $", {Strings.StripOthers} {DurationText.Compact(block.Others)}" : string.Empty)
        + (block.IsAdded ? $", {Strings.AddedTag}" : string.Empty);

    private void OnDayChanged(StripDay? old)
    {
        if (IsLoaded && Day?.Date != old?.Date)
        {
            Unroll();
        }

        if (_hovered >= (Day?.Blocks.Count ?? 0))
        {
            _hovered = -1;
        }
    }

    private void Unroll()
    {
        if (Motion.IsOn && Day is not null)
        {
            Motion.Play(this, s_progressProperty, Motion.Growth, Motion.Arrival);
        }
    }

    private void Activate(int index)
    {
        if (index >= 0)
        {
            Hovered = -1;
            Day!.Blocks[index].Open();
        }
    }

    /// <summary>Le bloc sous la souris, ou à quelques points : le plus court ne fait que deux points de large.</summary>
    private int IndexAt(double x)
    {
        const double Reach = 4;
        var (best, distance) = (-1, Reach);
        for (var i = 0; i < (Day?.Blocks.Count ?? 0); i++)
        {
            var area = AreaOf(Day!.Blocks, i);
            var away = Math.Max(0, Math.Max(area.Left - x, x - area.Right));
            if (away < distance)
            {
                (best, distance) = (i, away);
            }
        }

        return best;
    }

    private Rect AreaOf(IReadOnlyList<StripBlock> blocks, int index)
    {
        var left = Snap(blocks[index].From * ActualWidth);
        var right = Snap(blocks[index].To * ActualWidth);

        // Deux blocs voisins de la même couleur restent deux blocs.
        if (index + 1 < blocks.Count && Snap(blocks[index + 1].From * ActualWidth) - right < 1)
        {
            right -= 1;
        }

        // Quelques secondes avant minuit se voient encore, sans dépasser la bande.
        var width = Math.Max(2, right - left);
        return new Rect(Math.Max(0, Math.Min(left, ActualWidth - width)), 0, width, BandHeight);
    }

    private double Snap(double x)
    {
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        return Math.Round(x * scale) / scale;
    }

    private void DrawBlock(DrawingContext context, StripBlock block, Rect area)
    {
        var radius = Math.Min(Corner, area.Width / 2);
        context.DrawRoundedRectangle((Brush)FindResource(MarkOf(block)), null, area, radius, radius);
        if (block.IsAdded)
        {
            context.DrawRoundedRectangle((Brush)FindResource("Hatch"), null, area, radius, radius);
        }

        // Deux couleurs ne disent pas quelle app : son icône, et son nom s'il tient en entier.
        var name = Text(block.Name, "Text");
        var icon = block.Image is null ? 0 : IconSide + 7;
        var hasName = !block.IsAdded && 16 + icon + name.Width <= area.Width;
        if (hasName)
        {
            context.DrawText(name, new Point(area.Left + 8 + icon, (BandHeight - name.Height) / 2));
        }

        var side = Math.Min(IconSide, area.Width - 4);
        if (side < MinIconSide)
        {
            return;
        }

        if (block.Image is { } image)
        {
            var left = hasName ? area.Left + 8 : area.Left + ((area.Width - side) / 2);
            context.DrawImage(image, new Rect(Snap(left), Snap((BandHeight - side) / 2), side, side));
        }
        else if (!hasName && !block.IsAdded && AppIcon.LetterOf(block.Name) is { } initial)
        {
            var letter = Text(initial, "Text", 14, bold: true);
            context.DrawText(letter, new Point(area.Left + ((area.Width - letter.Width) / 2), (BandHeight - letter.Height) / 2));
        }
    }

    private void DrawHours(DrawingContext context, IReadOnlyList<StripHour> hours)
    {
        if (hours.Count == 0)
        {
            return;
        }

        var line = new Pen((Brush)FindResource("TextSoft"), 1);
        line.Freeze();
        var labels = hours.ToDictionary(h => h, h => Text(h.Label, "TextSoft"));

        // La dernière étiquette est collée au bord : elle s'approche d'une demi-largeur de la précédente.
        var widest = (labels.Values.Max(l => l.Width) * 1.5) + 8;
        var every = Array.Find([2, 3, 4, 6, 12], step => ActualWidth * step / 24 >= widest);
        foreach (var hour in hours.Where(h => h.Hour % (every == 0 ? 12 : every) == 0))
        {
            var x = Snap(hour.At * ActualWidth);
            var at = Math.Clamp(x, 0.5, Math.Max(0.5, ActualWidth - 0.5));
            context.DrawLine(line, new Point(at, BandHeight + 2), new Point(at, BandHeight + 6));
            var label = labels[hour];
            context.DrawText(label, new Point(Math.Clamp(x - (label.Width / 2), 0, Math.Max(0, ActualWidth - label.Width)), BandHeight + 7));
        }
    }

    private void DrawTooltip(DrawingContext context, StripBlock block, Rect area)
    {
        var name = Text(block.Name, "Text", 15, bold: true);
        name.MaxTextWidth = MaxNameWidth;
        name.MaxLineCount = 1;
        name.Trimming = TextTrimming.CharacterEllipsis;
        var lines = new List<TooltipLine>
        {
            new(null, name),
            new(null, Text(block.Hours, "TextSoft")),
            new(MarkOf(block), Text(block.IsAdded ? Strings.AddedTile : Strings.InFront, "Text"), Text(DurationText.Compact(block.Time), "Text")),
        };
        if (block.Others >= TimeSpan.FromMinutes(1))
        {
            lines.Add(new(null, Text(Strings.StripOthers, "TextSoft"), Text(DurationText.Compact(block.Others), "TextSoft")));
        }

        // Sous la frise, au milieu d'un long bloc plutôt qu'à son bout.
        var middle = Math.Min(area.Right, area.Left + 60);
        ChartDrawing.Tooltip(context, this, lines, area.Left, middle, BandHeight + 6);
    }

    private static string MarkOf(StripBlock block) => block.IsSoftware ? "BlueMark" : "RedMark";

    private FormattedText Text(string text, string brush, double size = ChartDrawing.FontSize, bool bold = false) =>
        ChartDrawing.Text(this, text, brush, size, bold);

    /// <summary>
    /// Un lecteur d'écran lit le bloc choisi avec les flèches. Une journée peut en avoir cent : les mêmes heures
    /// sont écrites dans la liste des sessions, juste dessous.
    /// </summary>
    private sealed class Peer(DayStrip strip) : FrameworkElementAutomationPeer(strip)
    {
        public void Announce(string text) =>
            RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, text, "block");

        protected override string GetClassNameCore() => nameof(DayStrip);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string GetNameCore() => Strings.StripLabel;

        protected override string GetHelpTextCore() => Strings.StripHelp;
    }
}
