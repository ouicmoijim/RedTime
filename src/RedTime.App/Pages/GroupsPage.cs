using System.Collections.ObjectModel;
using System.Windows;
using RedTime.App.Dialogs;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.App.Pages;

/// <summary>Récapitulatif d'un groupe pour la période choisie.</summary>
public sealed class GroupCard(long id, Action open) : ObservableModel
{
    public long Id => id;

    public string Name { get; private set; } = string.Empty;

    public string Time { get; private set; } = string.Empty;

    /// <summary>« 42 %, 6 apps ».</summary>
    public string Details { get; private set; } = string.Empty;

    /// <summary>Longueurs de la barre, de 0 à 1.</summary>
    public double Games { get; private set; }

    public double Software { get; private set; }

    /// <summary>« Celeste 4 h 10 », et les deux suivantes.</summary>
    public IReadOnlyList<string> Top { get; private set; } = [];

    public string Note { get; private set; } = string.Empty;

    public void Open() => open();

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public string Spoken => $"{Name}, {Time}, {Details}. {string.Join(", ", Top)}{Note}";

    public void Update(GroupTotal group, TimeSpan total, TimeSpan longest)
    {
        Name = group.Group.Name;
        Time = DurationText.Compact(group.Time);
        var count = RankRow.AppCount(group.Group.AppIds.Count);
        Details = group.Time > TimeSpan.Zero && total > TimeSpan.Zero ? $"{Format.Percent(group.Time / total)}, {count}" : count;
        Games = longest > TimeSpan.Zero ? group.Games / longest : 0;
        Software = longest > TimeSpan.Zero ? group.Software / longest : 0;
        Top = [.. group.Apps.Take(3).Select(a => $"{a.App.Name}, {DurationText.Compact(a.Time)}")];
        Note = Top.Count > 0 ? string.Empty
            : group.Group.AppIds.Count == 0 ? Strings.GroupNoApp
            : Strings.GroupNoTime;
        NotifyAll();
    }
}

/// <summary>Un groupe tout prêt, avec les apps que RedTime reconnaît.</summary>
public sealed record GroupSuggestion(string Name, IReadOnlyList<long> AppIds, bool AddsGames)
{
    /// <summary>Change dès que ses apps changent.</summary>
    public string Key => $"{Name}|{string.Join(',', AppIds)}";

    public string Details => RankRow.AppCount(AppIds.Count);

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public string Spoken => $"{Name}, {Details}";
}

/// <summary>Les groupes de l'utilisateur et leur récapitulatif.</summary>
public sealed class GroupsPage(AppServices services) : Page(services)
{
    public override string Name => Strings.NavGroups;

    public override string Icon => "\uE8B7";

    public PeriodModel Period => Services.Period;

    public ObservableCollection<GroupCard> Groups { get; } = [];

    public ObservableCollection<GroupSuggestion> Suggestions { get; } = [];

    public bool HasGroups => Groups.Count > 0;

    public bool IsEmpty => !HasGroups;

    public bool HasSuggestions => Suggestions.Count > 0;

    /// <returns>Le nouveau groupe, ou <c>null</c> si l'utilisateur a annulé.</returns>
    public static long? AskNew(AppServices services, IReadOnlyList<long> appIds)
    {
        long? id = null;
        NameDialog.Ask(Strings.GroupNew, Strings.GroupName, string.Empty, Strings.GroupCreate, name =>
        {
            id = services.Groups.Create(name, appIds);
            return id is null ? Strings.GroupNameTaken : null;
        });
        return id;
    }

    public void New()
    {
        if (AskNew(Services, []) is { } id)
        {
            Services.NotifyChanged();
            Services.Navigator.OpenGroup(id);
        }
    }

    public void Accept(GroupSuggestion suggestion)
    {
        if (Services.Groups.Create(suggestion.Name, suggestion.AppIds) is { } id)
        {
            Services.Groups.SetAddsGames(id, suggestion.AddsGames);
        }

        Services.NotifyChanged();
    }

    public override void Refresh()
    {
        Period.Refresh();
        var result = Services.Compute(Period.Current);
        var totals = result.By(Services.Groups.All());
        Groups.Sync(
            totals,
            c => c.Id,
            g => g.Group.Id,
            g => new GroupCard(g.Group.Id, () => Services.Navigator.OpenGroup(g.Group.Id)),
            (card, g) => card.Update(g, result.Total, totals[0].Time));
        Suggestions.Sync(Suggest(totals), s => s.Key, s => s.Key, s => s);
        NotifyAll();
    }

    protected override FrameworkElement CreateView() => new GroupsView { DataContext = this };

    private List<GroupSuggestion> Suggest(IReadOnlyList<GroupTotal> existing)
    {
        var apps = Services.Apps.List(AppStatus.Tracked);
        var topics = Services.Apps.Topics();
        var names = existing.Select(g => g.Group.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. new[]
        {
            new GroupSuggestion(Strings.GroupGaming, [.. apps.Where(a => a.Kind != AppKind.Software).Select(a => a.Id)], true),
            About(Strings.GroupPhoto, AppTopic.Photo, AppTopic.Design),
            About(Strings.GroupArt, AppTopic.Design, AppTopic.Modeling),
            About(Strings.GroupSchool, AppTopic.Office, AppTopic.Science),
            About(Strings.GroupCode, AppTopic.Code),
            About(Strings.GroupMedia, AppTopic.Music, AppTopic.Video),
            About(Strings.GroupAi, AppTopic.Ai),
        }.Where(s => !names.Contains(s.Name))];

        GroupSuggestion About(string name, params AppTopic[] wanted) => new(
            name,
            [.. apps.Where(a => topics.TryGetValue(a.Id, out var topic) && wanted.Contains(topic)).Select(a => a.Id)],
            false);
    }
}
