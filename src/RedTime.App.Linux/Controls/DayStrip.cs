using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering;
using RedTime.Core.Statistics;

namespace RedTime.App.Controls;

/// <summary>
/// La journée de minuit à minuit, avec l'app au premier plan à chaque moment. Dessinée à la main, comme
/// <see cref="BarChart"/>. Elle se déroule de minuit à minuit quand on l'ouvre. L'infobulle dépasse sous la frise,
/// par-dessus la suite de la page.
/// </summary>
public sealed class DayStrip : Control, ICustomHitTest
{
    public static readonly StyledProperty<StripDay?> DayProperty = AvaloniaProperty.Register<DayStrip, StripDay?>(nameof(Day));

    internal const double BandHeight = 44;

    private const double LabelHeight = 24;
    private const double Corner = 3;
    private const double IconSide = 20;
    private const double MinIconSide = 12;
    private const double MaxNameWidth = 260;

    private readonly Growth _growth;
    private int _hovered = -1;

    static DayStrip()
    {
        AffectsRender<DayStrip>(DayProperty);
        DayProperty.Changed.AddClassHandler<DayStrip>((s, e) => s.OnDayChanged(e.GetOldValue<StripDay?>()));
    }

    public DayStrip()
    {
        _growth = new Growth(this, InvalidateVisual);
        Focusable = true;
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);
        Loaded += (_, _) => Unroll();
    }

    public StripDay? Day
    {
        get => GetValue(DayProperty);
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
                Cursor = value >= 0 ? new Cursor(StandardCursorType.Hand) : null;
                InvalidateVisual();
            }
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(0, BandHeight + LabelHeight);

    // Toute la bande réagit, trous compris, mais pas l'infobulle qui dépasse dessous.
    public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Hovered = IndexAt(e.GetPosition(this).X);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Hovered = -1;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        Activate(IndexAt(e.GetPosition(this).X));
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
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
                AutomationProperties.SetName(this, blocks[_hovered].Describe());
                e.Handled = true;
                break;
            case Key.Enter or Key.Space when _hovered >= 0:
                Activate(_hovered);
                e.Handled = true;
                break;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    public override void Render(DrawingContext context)
    {
        if (Day is not { } day)
        {
            return;
        }

        // Le reste de la journée d'aujourd'hui est plus sombre que les heures déjà passées.
        var elapsed = Snap(day.Elapsed * Bounds.Width);
        context.DrawRectangle(Look.Brush("Surface"), null, new Rect(0, 0, Bounds.Width, BandHeight));
        context.DrawRectangle(Look.Brush("Line"), null, new Rect(0, 0, elapsed, BandHeight));
        DrawHours(context, day.Hours);

        var unrolled = Motion.Ease(_growth.Value) * Bounds.Width;
        using (context.PushClip(new Rect(0, 0, unrolled, BandHeight)))
        {
            for (var i = 0; i < day.Blocks.Count; i++)
            {
                var area = AreaOf(day.Blocks, i);
                if (area.Left < unrolled)
                {
                    DrawBlock(context, day.Blocks[i], area);
                }
            }
        }

        if (_hovered >= 0)
        {
            var area = AreaOf(day.Blocks, _hovered);
            var outline = new Pen(Look.Brush("Text"), 2);
            context.DrawRectangle(null, outline, area.Inflate(1), Corner + 1, Corner + 1);
            DrawTooltip(context, day.Blocks[_hovered], area);
        }
    }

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
        _growth.Play();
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
        var left = Snap(blocks[index].From * Bounds.Width);
        var right = Snap(blocks[index].To * Bounds.Width);

        // Deux blocs voisins de la même couleur restent deux blocs.
        if (index + 1 < blocks.Count && Snap(blocks[index + 1].From * Bounds.Width) - right < 1)
        {
            right -= 1;
        }

        // Quelques secondes avant minuit se voient encore, sans dépasser la bande.
        var width = Math.Max(2, right - left);
        return new Rect(Math.Max(0, Math.Min(left, Bounds.Width - width)), 0, width, BandHeight);
    }

    private double Snap(double x)
    {
        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        return Math.Round(x * scale) / scale;
    }

    private void DrawBlock(DrawingContext context, StripBlock block, Rect area)
    {
        var radius = Math.Min(Corner, area.Width / 2);
        context.DrawRectangle(Look.Brush(MarkOf(block)), null, area, radius, radius);
        if (block.IsAdded)
        {
            context.DrawRectangle(Look.Brush("Hatch"), null, area, radius, radius);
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

        var line = new Pen(Look.Brush("TextSoft"), 1);
        var labels = hours.ToDictionary(h => h, h => Text(h.Label, "TextSoft"));

        // La dernière étiquette est collée au bord : elle s'approche d'une demi-largeur de la précédente.
        var widest = (labels.Values.Max(l => l.Width) * 1.5) + 8;
        var every = Array.Find([2, 3, 4, 6, 12], step => Bounds.Width * step / 24 >= widest);
        foreach (var hour in hours.Where(h => h.Hour % (every == 0 ? 12 : every) == 0))
        {
            var x = Snap(hour.At * Bounds.Width);
            var at = Math.Clamp(x, 0.5, Math.Max(0.5, Bounds.Width - 0.5));
            context.DrawLine(line, new Point(at, BandHeight + 2), new Point(at, BandHeight + 6));
            var label = labels[hour];
            context.DrawText(label, new Point(Math.Clamp(x - (label.Width / 2), 0, Math.Max(0, Bounds.Width - label.Width)), BandHeight + 7));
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

    private static FormattedText Text(string text, string brush, double size = ChartDrawing.FontSize, bool bold = false) =>
        ChartDrawing.Text(text, brush, size, bold);

    /// <summary>
    /// Un lecteur d'écran lit le bloc choisi avec les flèches. Une journée peut en avoir cent : les mêmes heures
    /// sont écrites dans la liste des sessions, juste dessous.
    /// </summary>
    private sealed class Peer(DayStrip strip) : ControlAutomationPeer(strip)
    {
        protected override string GetClassNameCore() => nameof(DayStrip);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string GetNameCore() =>
            AutomationProperties.GetName(strip) is { Length: > 0 } chosen ? chosen : Strings.StripLabel;

        protected override string GetHelpTextCore() => Strings.StripHelp;
    }
}
