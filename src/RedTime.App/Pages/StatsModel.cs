using System.Collections.ObjectModel;
using System.Globalization;
using RedTime.App.Controls;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.App.Pages;

public sealed record StatTile(string Label, string Value, string? Detail = null)
{
    /// <summary>Lu par les lecteurs d'écran.</summary>
    public override string ToString() => $"{Label} : {Value}{(Detail is null ? string.Empty : $", {Detail}")}";
}

/// <summary>Total, comparaison, chiffres et graphique d'une période, pour tout ou pour quelques apps.</summary>
public sealed class StatsModel(AppServices services) : ObservableModel
{
    public PeriodModel Period => services.Period;

    public StatsFilter Filter { get; set; } = StatsFilter.None;

    /// <summary>La fiche d'une app montre aussi le temps où elle est simplement ouverte.</summary>
    public bool ShowsBoth { get; init; }

    /// <summary>Un clic sur une barre ouvre sa période.</summary>
    public bool OpensBars { get; set; } = true;

    /// <summary>Temps au premier plan.</summary>
    public StatsResult? Result { get; private set; }

    /// <summary>Temps ouvert, premier plan compris. Seulement si les deux sont montrés.</summary>
    public StatsResult? OpenResult { get; private set; }

    public bool HasData => Result?.Total > TimeSpan.Zero;

    public bool IsEmpty => !HasData;

    public TimeSpan Total => Result?.Total ?? TimeSpan.Zero;

    public string TotalLabel => ShowsBoth ? Strings.InFront : Strings.ScreenTime;

    public TimeSpan OpenTotal => OpenResult?.Total ?? TimeSpan.Zero;

    public string Comparison { get; private set; } = string.Empty;

    public ObservableCollection<StatTile> Tiles { get; } = [];

    public IReadOnlyList<ChartBar> Bars { get; private set; } = [];

    /// <summary>Une légende ne sert que si les deux couleurs sont là.</summary>
    public bool HasLegend => Result is { } r && r.Games > TimeSpan.Zero && r.Software > TimeSpan.Zero;

    /// <summary>Le motif rayé doit être expliqué dès qu'il paraît.</summary>
    public bool HasAdded => Result?.Added > TimeSpan.Zero;

    /// <summary>Couleurs de la légende des deux temps : celles de l'app.</summary>
    public bool IsSoftware => OpenResult?.Software > TimeSpan.Zero;

    public bool HasBothLegend => OpenResult?.Total > TimeSpan.Zero;

    public bool HasAnyLegend => HasLegend || HasAdded || HasBothLegend;

    public void Refresh()
    {
        Period.Refresh();
        Result = services.Compute(Period.Current, Filter);
        OpenResult = ShowsBoth ? services.Compute(Period.Current, Filter, CountingMode.Open) : null;
        Comparison = Compare(Result);
        Bars = ToBars(Result);
        Tiles.Sync([.. ToTiles(Result)], t => t, t => t, t => t);
        NotifyAll();
    }

    /// <summary>« 12 h 05 de plus que l'année précédente », ou rien s'il n'y a rien à comparer.</summary>
    public static string Compare(StatsResult result)
    {
        if (result.Previous is not { } previous)
        {
            return string.Empty;
        }

        var name = result.Period.Kind switch
        {
            PeriodKind.Day => Strings.PreviousDayName,
            PeriodKind.Week => Strings.PreviousWeekName,
            PeriodKind.Month => Strings.PreviousMonthName,
            PeriodKind.Year => Strings.PreviousYearName,
            _ => Strings.PreviousPeriodName,
        };
        if (result.Period.Contains(Format.Today))
        {
            name += Strings.AtThisPoint;
        }

        var difference = result.Total - previous;
        var pattern = difference.Duration() < TimeSpan.FromMinutes(1) ? Strings.Same
            : difference > TimeSpan.Zero ? Strings.More
            : Strings.Less;
        return Format.Capital(Format.Text(pattern, DurationText.Compact(difference.Duration()), name));
    }

    private IEnumerable<StatTile> ToTiles(StatsResult result)
    {
        if (result.Period.Days > 1)
        {
            yield return new StatTile(Strings.Average, DurationText.Compact(result.AveragePerDay));
        }

        yield return new StatTile(Strings.Sessions, (OpenResult ?? result).Sessions.ToString("N0", Format.Culture));
        if (result.Longest is { } longest)
        {
            yield return new StatTile(
                Strings.Longest,
                DurationText.Compact(longest.Time),
                result.Apps.Count > 1 ? longest.App.Name : Format.Capital(Format.ShortDay(Format.DayOf(longest.Start))));
        }

        if (result.Period.Days > 1)
        {
            yield return new StatTile(Strings.Streak, result.Streak.ToString(CultureInfo.InvariantCulture));
        }

        if (result.Added > TimeSpan.Zero)
        {
            yield return new StatTile(
                Strings.AddedTile,
                DurationText.Compact(result.Added),
                result.Undated > TimeSpan.Zero ? Format.Text(Strings.AddedUndatedPart, DurationText.Compact(result.Undated)) : null);
        }
    }

    private List<ChartBar> ToBars(StatsResult result)
    {
        var bars = result.Buckets
            .Select((b, i) => new ChartBar(Format.BucketLabel(b, result.Period.Kind), Format.Bucket(b), b.Games, b.Software, OpenerOf(b))
            {
                AddedGames = b.AddedGames,
                AddedSoftware = b.AddedSoftware,
                WhileOpen = OpenResult?.Buckets[i].Total,
                IsSoftware = IsSoftware,
            })
            .ToList();
        if (result.Undated > TimeSpan.Zero)
        {
            var games = result.Games - Sum(b => b.Games);
            bars.Add(new ChartBar(Strings.Undated, Strings.Undated, games, result.Undated - games, null)
            {
                AddedGames = games,
                AddedSoftware = result.Undated - games,
                WhileOpen = ShowsBoth ? result.Undated : null,
                IsSoftware = IsSoftware,
            });
        }

        return bars;

        TimeSpan Sum(Func<StatsBucket, TimeSpan> part) => TimeSpan.FromSeconds(result.Buckets.Sum(b => part(b).TotalSeconds));
    }

    private Action? OpenerOf(StatsBucket bucket)
    {
        PeriodKind? kind = bucket.Unit switch
        {
            BucketUnit.Day => PeriodKind.Day,
            BucketUnit.Week => PeriodKind.Week,
            BucketUnit.Month => PeriodKind.Month,
            BucketUnit.Year => PeriodKind.Year,
            _ => null,
        };
        return OpensBars && kind is { } k ? () => Period.Open(k, DateOnly.FromDateTime(bucket.Start)) : null;
    }
}
