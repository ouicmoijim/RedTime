using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using RedTime.App.Controls;
using RedTime.Core.Statistics;

namespace RedTime.App.Pages;

/// <summary>
/// Une année en une page : total, mois par mois, moments marquants et apps les plus utilisées. S'enregistre en
/// image, dans un fichier que l'utilisateur choisit et partage lui-même.
/// </summary>
public sealed class YearPage(AppServices services) : Page(services)
{
    private const int TopApps = 5;

    private int? _year;
    private int _firstYear = Format.Today.Year;
    private bool? _software;

    public override string Name => Strings.NavYear;

    public override string Icon => "\uE734";

    /// <summary>En janvier, l'année qui vient de finir intéresse plus que celle qui commence.</summary>
    public int Year => _year ?? (Format.Today.Month == 1 && _firstYear < Format.Today.Year ? Format.Today.Year - 1 : Format.Today.Year);

    public string Title => Format.Text(Strings.YearTitle, Year);

    /// <summary>Sur l'image, l'utilisateur parle de lui.</summary>
    public string CardTitle => Format.Text(Strings.YearCardTitle, Year);

    /// <summary>
    /// « Jeux seulement, jusqu'au 29 décembre » : une image partagée doit dire ce qu'elle ne montre pas. Vide pour
    /// une année finie et complète.
    /// </summary>
    public string CardDetail => Format.Capital(string.Join(", ", new[]
    {
        _software switch { null => string.Empty, false => Strings.YearOnlyGames, true => Strings.YearOnlySoftware },
        Year == Format.Today.Year ? Format.Text(Strings.YearSoFar, Format.LongDay(Format.Today)) : string.Empty,
    }.Where(t => t.Length > 0)));

    public bool CanGoPrevious => Year > _firstYear;

    public bool CanGoNext => Year < Format.Today.Year;

    public Choice<int>[] Kinds { get; } =
    [
        new(Strings.KindAll, 0),
        new(Strings.Games, 1),
        new(Strings.Software, 2),
    ];

    public int Kind
    {
        get => _software switch { null => 0, false => 1, true => 2 };
        set
        {
            _software = value switch { 1 => false, 2 => true, _ => null };
            Refresh();
        }
    }

    public string Total { get; private set; } = string.Empty;

    public string Comparison { get; private set; } = string.Empty;

    public ObservableCollection<StatTile> Tiles { get; } = [];

    public IReadOnlyList<ChartBar> Bars { get; private set; } = [];

    public ObservableCollection<RankRow> Top { get; } = [];

    public bool HasLegend { get; private set; }

    public bool HasAdded { get; private set; }

    public bool HasData { get; private set; }

    public bool IsEmpty => !HasData;

    public string EmptyTitle => Format.Text(Strings.YearEmpty, Year);

    public void Move(int years)
    {
        _year = Math.Clamp(Year + years, _firstYear, Format.Today.Year);
        Refresh();
    }

    public override void Refresh()
    {
        _firstYear = Math.Min(Services.Stats.FirstDay(TimeZoneInfo.Local)?.Year ?? Format.Today.Year, Format.Today.Year);
        var result = Services.Compute(
            Period.Containing(PeriodKind.Year, new DateOnly(Year, 1, 1)), new StatsFilter(Software: _software));
        HasData = result.Total > TimeSpan.Zero;
        Total = DurationText.Compact(result.Total);
        Comparison = StatsModel.Compare(result);
        HasLegend = result.Games > TimeSpan.Zero && result.Software > TimeSpan.Zero;
        HasAdded = result.Added > TimeSpan.Zero;
        Bars = [.. result.Buckets.Select(b => new ChartBar(Format.BucketLabel(b, PeriodKind.Year), Format.Bucket(b), b.Games, b.Software, null)
        {
            AddedGames = b.AddedGames,
            AddedSoftware = b.AddedSoftware,
        })];
        Tiles.Sync([.. ToTiles(result)], t => t, t => t, t => t);
        RankRow.Update(Top, [.. result.Apps.Take(TopApps)], result.Total, Services);
        NotifyAll();
    }

    /// <summary>Demande où enregistrer l'image. Rien n'est envoyé nulle part.</summary>
    public void SaveImage()
    {
        var dialog = new SaveFileDialog
        {
            FileName = $"RedTime {Year}",
            Filter = $"{Strings.YearImageKind} (*.png)|*.png",
            AddExtension = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        if (dialog.ShowDialog(Application.Current.MainWindow) != true)
        {
            return;
        }

        try
        {
            YearCard.Save(this, dialog.FileName);
            Services.Corrections.Tell(Format.Text(Strings.YearSaved, Path.GetFileName(dialog.FileName)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Services.Corrections.Tell(Strings.YearSaveFailed);
        }
    }

    protected override FrameworkElement CreateView() => new YearView { DataContext = this };

    private static IEnumerable<StatTile> ToTiles(StatsResult result)
    {
        if (result.Busiest is { } month)
        {
            yield return new StatTile(Strings.BusiestMonth, Format.Month(month.Start), DurationText.Compact(month.Total));
        }

        if (result.Longest is { } longest)
        {
            yield return new StatTile(
                Strings.Longest,
                DurationText.Compact(longest.Time),
                $"{Format.DayOfYear(Format.DayOf(longest.Start))}, {longest.App.Name}");
        }

        if (result.StreakStart is { } first)
        {
            yield return new StatTile(
                Strings.LongestStreak,
                result.Streak == 1 ? Strings.OneDay : Format.Text(Strings.ManyDays, result.Streak),
                result.Streak == 1
                    ? Format.DayOfYear(first)
                    : Format.Text(Strings.DayToDay, Format.DayOfYear(first), Format.DayOfYear(first.AddDays(result.Streak - 1))));
        }

        yield return new StatTile(
            Strings.AppsUsed,
            result.Apps.Count.ToString("N0", Format.Culture),
            result.Sessions == 1 ? Strings.OneSession : Format.Text(Strings.ManySessions, result.Sessions.ToString("N0", Format.Culture)));
    }
}
