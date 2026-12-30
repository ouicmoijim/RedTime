using RedTime.Core.Statistics;

namespace RedTime.App.Controls;

/// <summary>Un moment de la journée passé sur une app.</summary>
/// <param name="From">Début, de 0 (minuit) à 1 (minuit suivant).</param>
/// <param name="Hours">« 20 h 10 – 22 h 24 ».</param>
/// <param name="Time">Temps de l'app.</param>
/// <param name="Others">Temps d'autres apps au même moment, trop court pour avoir son propre bloc.</param>
public sealed record StripBlock(
    string Name, ImageSource? Image, bool IsSoftware, bool IsAdded, double From, double To, string Hours, TimeSpan Time, TimeSpan Others, Action Open)
{
    /// <summary>Lu par les lecteurs d'écran.</summary>
    public string Describe() =>
        $"{Name}, {Hours}, {DurationText.Compact(Time)}"
        + (Others >= TimeSpan.FromMinutes(1) ? $", {Strings.StripOthers} {DurationText.Compact(Others)}" : string.Empty)
        + (IsAdded ? $", {Strings.AddedTag}" : string.Empty);
}

/// <summary>Une heure écrite sous la frise.</summary>
public sealed record StripHour(double At, int Hour, string Label);

/// <param name="Elapsed">Part de la journée déjà passée.</param>
public sealed record StripDay(DateOnly Date, IReadOnlyList<StripBlock> Blocks, IReadOnlyList<StripHour> Hours, double Elapsed);
