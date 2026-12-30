using RedTime.Core.Statistics;

namespace RedTime.App.Controls;

/// <summary>Une barre : les jeux en bas, les logiciels au-dessus.</summary>
/// <param name="Label">Sous la barre.</param>
/// <param name="Title">Dans l'infobulle.</param>
/// <param name="Open">Ouvre cette période, ou <c>null</c> s'il n'y a rien de plus précis à montrer.</param>
public sealed record ChartBar(string Label, string Title, TimeSpan Games, TimeSpan Software, Action? Open)
{
    // Du plus fin au plus large, pour que l'axe ait toujours de 2 à 5 pas à des valeurs rondes.
    private static readonly int[] s_steps =
    [
        60, 120, 300, 600, 900, 1800, 3600, 7200, 10_800, 14_400, 21_600, 43_200, 72_000,
        36_000 * 5, 36_000 * 10, 36_000 * 20, 36_000 * 50, 36_000 * 100, 36_000 * 200, 36_000 * 500,
    ];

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

    /// <summary>Échelle verticale commune, en secondes.</summary>
    /// <returns>Un pas de valeur ronde, et la valeur du haut.</returns>
    public static (int Step, int Top) Scale(IReadOnlyList<ChartBar> bars)
    {
        var max = Math.Max(1, bars.Max(b => b.Height.TotalSeconds));
        var step = Array.Find(s_steps, s => max / s <= 5);
        step = step == 0 ? s_steps[^1] : step;
        return (step, (int)Math.Ceiling(max / step) * step);
    }

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public string Describe() =>
        (WhileOpen is { } open
            ? $"{Title} : {Strings.InFront} {DurationText.Compact(Total)}, {Strings.WhileOpen} {DurationText.Compact(open)}"
            : $"{Title} : {DurationText.Compact(Total)}, {Strings.Games} {DurationText.Compact(Games)}, "
                + $"{Strings.Software} {DurationText.Compact(Software)}")
        + (Added > TimeSpan.Zero ? $", {Format.Text(Strings.AddedPart, DurationText.Compact(Added))}" : string.Empty);
}

/// <summary>Hauteurs d'une barre, en part de celle du graphique.</summary>
public readonly record struct BarHeights(double Games, double Software, double Open)
{
    public static BarHeights Of(ChartBar bar, int top) =>
        new(bar.Games.TotalSeconds / top, bar.Software.TotalSeconds / top, (bar.WhileOpen?.TotalSeconds ?? 0) / top);

    public static BarHeights Between(BarHeights from, BarHeights to, double progress) => progress >= 1 ? to : new(
        from.Games + ((to.Games - from.Games) * progress),
        from.Software + ((to.Software - from.Software) * progress),
        from.Open + ((to.Open - from.Open) * progress));

    public bool IsFarFrom(BarHeights other)
    {
        const double Visible = 0.015;
        return Math.Abs(Games - other.Games) > Visible || Math.Abs(Software - other.Software) > Visible || Math.Abs(Open - other.Open) > Visible;
    }
}
