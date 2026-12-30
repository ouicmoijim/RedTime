using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

/// <summary>Apps que l'utilisateur ne veut pas compter. Chacune peut revenir avec son temps.</summary>
public sealed class IgnoredPage(AppServices services) : Page(services)
{
    public override string Name => Strings.NavIgnored;

    public override string Icon => "\uED1A";

    public ObservableCollection<IgnoredRow> Apps { get; } = [];

    public bool HasApps => Apps.Count > 0;

    public bool IsEmpty => !HasApps;

    public override void Refresh()
    {
        Apps.Sync(
            [.. Services.Apps.Ignored().Select(a => new IgnoredRow(a, Services.Icons.Get(a.App.Id)))],
            r => r,
            r => r,
            r => r);
        NotifyAll();
    }

    public void BringBack(IgnoredRow row) => Services.Corrections.Keep(row.Ignored.App.Id);

    protected override FrameworkElement CreateView() => new IgnoredView { DataContext = this };
}

public sealed record IgnoredRow(IgnoredApp Ignored, ImageSource? Image) : IAppItem
{
    public long? AppId => Ignored.App.Id;

    public string Name => Ignored.App.Name;

    public bool IsSoftware => Ignored.App.Kind == AppKind.Software;

    public string Details =>
        Ignored.Open > TimeSpan.Zero
            ? Format.Text(Strings.IgnoredKept, DurationText.Compact(Ignored.Active), DurationText.Compact(Ignored.Open))
            : string.Empty;

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public string Spoken => $"{Strings.CountAgain}, {Name}";

    public override string ToString() => $"{Name}, {Details}";
}
