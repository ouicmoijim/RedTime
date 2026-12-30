using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.App.Pages;

public enum LibrarySort
{
    Time,
    Recent,
    Name,
}

/// <summary>Ce que montre une carte.</summary>
/// <param name="Total">Temps au premier plan.</param>
/// <param name="Open">Temps ouvert.</param>
public sealed record LibraryItem(TrackedApp App, TimeSpan Total, TimeSpan Open, DateTimeOffset? LastUsed, TimeSpan Added, ImageSource? Image);

/// <summary>Une app de la bibliothèque.</summary>
public sealed class LibraryCard(LibraryItem item) : ObservableModel, IAppItem
{
    private LibraryItem _item = item;

    public long Id => _item.App.Id;

    public long? AppId => Id;

    public string Name => _item.App.Name;

    public bool IsSoftware => _item.App.Kind == AppKind.Software;

    public ImageSource? Image => _item.Image;

    public string Time => DurationText.Compact(_item.Total);

    /// <summary>Une app jamais vue au premier plan, comme uTorrent Web, montre au moins son temps ouvert.</summary>
    public string Used => _item.Total < TimeSpan.FromSeconds(1) && _item.Open > TimeSpan.Zero
        ? Format.Capital(Format.Text(Strings.OpenFor, DurationText.Compact(_item.Open)))
        : Format.Use(_item.LastUsed, _item.Added);

    /// <summary>Une part du total a été ajoutée ou importée : la marque rayée du graphique le dit.</summary>
    public bool HasAdded => _item.Added > TimeSpan.Zero;

    public string AddedPart => Format.Text(Strings.AddedPart, DurationText.Compact(_item.Added));

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public string Spoken => HasAdded ? $"{Name}, {Time}, {AddedPart}, {Used}" : $"{Name}, {Time}, {Used}";

    public void Update(LibraryItem current)
    {
        if (current != _item)
        {
            _item = current;
            NotifyAll();
        }
    }
}

/// <summary>Une rangée de cartes : la liste ne construit que les rangées visibles.</summary>
public sealed class LibraryRow : ObservableModel
{
    public ObservableCollection<LibraryCard> Cards { get; } = [];

    public int Columns { get; private set; }

    public void Update(IReadOnlyList<LibraryItem> items, int columns)
    {
        Cards.Sync(items, c => c.Id, i => i.App.Id, i => new LibraryCard(i), (card, i) => card.Update(i));
        if (columns != Columns)
        {
            Columns = columns;
            NotifyAll();
        }
    }
}

/// <summary>Toutes les apps suivies.</summary>
public sealed class LibraryPage(AppServices services) : Page(services)
{
    // De quoi écrire « 1731 h 29 min » à côté de « Ignorer ».
    private const double CardWidth = 285;
    private const long NoGroup = 0;

    private IReadOnlyList<LibraryItem> _items = [];
    private IReadOnlyList<AppGroup> _groups = [];
    private string _search = string.Empty;
    private AppKind? _kind;
    private LibrarySort _sort;
    private long _groupId = NoGroup;
    private int _columns = 3;

    public override string Name => Strings.NavLibrary;

    public override string Icon => "\uE8F1";

    public ObservableCollection<LibraryRow> Rows { get; } = [];

    public bool HasApps => _items.Count > 0;

    public bool IsEmpty => !HasApps;

    public bool HasNoMatch => HasApps && Rows.Count == 0;

    public string Count { get; private set; } = string.Empty;

    public string Search
    {
        get => _search;
        set
        {
            _search = value;
            Arrange();
        }
    }

    public Choice<int>[] Kinds { get; } =
    [
        new(Strings.KindAll, -1),
        new(Strings.Games, (int)AppKind.Game),
        new(Strings.Software, (int)AppKind.Software),
        new(Strings.EmulatorsTitle, (int)AppKind.Emulator),
    ];

    public int Kind
    {
        get => _kind is { } kind ? (int)kind : -1;
        set
        {
            _kind = value < 0 ? null : (AppKind)value;
            Arrange();
        }
    }

    public Choice<LibrarySort>[] Sorts { get; } =
    [
        new(Strings.SortTime, LibrarySort.Time),
        new(Strings.SortRecent, LibrarySort.Recent),
        new(Strings.SortName, LibrarySort.Name),
    ];

    public LibrarySort Sort
    {
        get => _sort;
        set
        {
            _sort = value;
            Arrange();
        }
    }

    public IReadOnlyList<Choice<long>> GroupChoices { get; private set; } = [];

    public bool HasGroups => GroupChoices.Count > 1;

    public Choice<long>? Group
    {
        get => GroupChoices.FirstOrDefault(c => c.Value == _groupId);
        set
        {
            if (value is not null && value.Value != _groupId)
            {
                _groupId = value.Value;
                Arrange();
            }
        }
    }

    public void AddTime() => Services.Corrections.AddTime();

    public void ImportSteam() => Services.Corrections.ImportSteam();

    public void Open(LibraryCard card) => Services.Navigator.OpenApp(card.Id);

    /// <summary>La fenêtre a changé de largeur.</summary>
    public void Fit(double width)
    {
        var columns = Math.Max(1, (int)(width / CardWidth));
        if (columns != _columns)
        {
            _columns = columns;
            Arrange();
        }
    }

    public override void Refresh()
    {
        var totals = Services.Compute(Services.AllTime()).Apps.ToDictionary(a => a.App.Id);
        var opened = Services.Compute(Services.AllTime(), mode: CountingMode.Open).Apps.ToDictionary(a => a.App.Id);
        _items = [.. Services.Apps.List(AppStatus.Tracked).Select(app =>
        {
            var total = totals.GetValueOrDefault(app.Id);
            var open = opened.GetValueOrDefault(app.Id);
            return new LibraryItem(
                app,
                total?.Time ?? TimeSpan.Zero,
                open?.Time ?? TimeSpan.Zero,
                total?.LastUsed ?? open?.LastUsed,
                total?.Added ?? TimeSpan.Zero,
                Services.Icons.Get(app.Id));
        }).OrderBy(i => i.App.Name, StringComparer.Create(Format.Culture, ignoreCase: true))];
        _groups = Services.Groups.All();
        IReadOnlyList<Choice<long>> choices =
            [new(Strings.AllGroups, NoGroup), .. _groups.Select(g => new Choice<long>(g.Name, g.Id))];
        if (!choices.SequenceEqual(GroupChoices))
        {
            GroupChoices = choices;
        }

        Arrange();
    }

    protected override FrameworkElement CreateView() => new LibraryView { DataContext = this };

    private void Arrange()
    {
        var group = _groups.FirstOrDefault(g => g.Id == _groupId);
        _groupId = group?.Id ?? NoGroup;
        var search = _search.Trim();
        var shown = _items.Where(c =>
            (_kind is null || c.App.Kind == _kind)
            && group?.AppIds.Contains(c.App.Id) != false
            && Contains(c.App.Name, search));
        shown = _sort switch
        {
            LibrarySort.Time => shown.OrderByDescending(c => c.Total).ThenByDescending(c => c.Open),
            LibrarySort.Recent => shown.OrderByDescending(c => c.LastUsed ?? DateTimeOffset.MinValue),
            _ => shown,
        };

        // La liste de départ est déjà par nom, et ces tris gardent l'ordre des égalités.
        var cards = shown.ToList();
        Count = RankRow.AppCount(cards.Count);
        var rows = cards.Chunk(_columns).ToList();
        for (var i = 0; i < rows.Count; i++)
        {
            if (i >= Rows.Count)
            {
                Rows.Add(new LibraryRow());
            }

            Rows[i].Update(rows[i], _columns);
        }

        while (Rows.Count > rows.Count)
        {
            Rows.RemoveAt(Rows.Count - 1);
        }

        NotifyAll();
    }

    /// <summary>« pokemon » trouve « Pokémon ».</summary>
    public static bool Contains(string name, string search) =>
        Format.Culture.CompareInfo.IndexOf(
            name, search, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
}
