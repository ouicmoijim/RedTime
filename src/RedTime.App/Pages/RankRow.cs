using System.Collections.ObjectModel;
using System.Windows.Media;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.App.Pages;

/// <summary>Une app ou un groupe, avec son temps et sa part.</summary>
public sealed class RankRow(string key, Action open) : ObservableModel
{
    public string Key => key;

    public string Name { get; private set; } = string.Empty;

    public string Time { get; private set; } = string.Empty;

    public string Details { get; private set; } = string.Empty;

    /// <summary>Longueurs de la barre, de 0 à 1.</summary>
    public double Games { get; private set; }

    public double Software { get; private set; }

    public bool IsSoftware { get; private set; }

    public bool IsApp { get; private set; }

    public ImageSource? Image { get; private set; }

    public void Open() => open();

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public string Spoken => $"{Name}, {Time}, {Details}";

    public static void Update(
        ObservableCollection<RankRow> rows, IReadOnlyList<AppTotal> apps, TimeSpan total, AppServices services) =>
        rows.Sync(
            apps,
            r => r.Key,
            a => $"a{a.App.Id}",
            a => new RankRow($"a{a.App.Id}", () => services.Navigator.OpenApp(a.App.Id)),
            (row, a) => row.Show(a, apps[0].Time, total, services.Icons.Get(a.App.Id)));

    public static void Update(
        ObservableCollection<RankRow> rows, IReadOnlyList<GroupTotal> groups, TimeSpan total, AppServices services) =>
        rows.Sync(
            groups,
            r => r.Key,
            g => $"g{g.Group.Id}",
            g => new RankRow($"g{g.Group.Id}", () => services.Navigator.OpenGroup(g.Group.Id)),
            (row, g) => row.Show(g, groups[0].Time, total));

    private void Show(AppTotal app, TimeSpan longest, TimeSpan total, ImageSource? image)
    {
        (Name, IsApp, IsSoftware, Image) = (app.App.Name, true, app.IsSoftware, image);
        var kind = app.App.Kind switch
        {
            AppKind.Emulator => Strings.NoGameDetected,
            _ when app.Sessions == 1 => Strings.OneSession,
            _ => Format.Text(Strings.ManySessions, app.Sessions),
        };
        Show(app.Time, kind, app.IsSoftware ? TimeSpan.Zero : app.Time, longest, total);
    }

    private void Show(GroupTotal group, TimeSpan longest, TimeSpan total)
    {
        Name = group.Group.Name;
        Show(group.Time, AppCount(group.Group.AppIds.Count), group.Games, longest, total);
    }

    private void Show(TimeSpan time, string details, TimeSpan games, TimeSpan longest, TimeSpan total)
    {
        Time = DurationText.Compact(time);
        Details = total > TimeSpan.Zero ? $"{Format.Percent(time / total)}, {details}" : details;
        Games = longest > TimeSpan.Zero ? games / longest : 0;
        Software = longest > TimeSpan.Zero ? (time - games) / longest : 0;
        NotifyAll();
    }

    public static string AppCount(int count) =>
        count switch
        {
            0 => Strings.NoApp,
            1 => Strings.OneApp,
            _ => Format.Text(Strings.ManyApps, count),
        };
}
