using System.Windows.Media;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.App.Pages;

/// <summary>Une app ouverte, avec son compteur.</summary>
public sealed class NowRow(long appId, Action open) : ObservableModel, IAppItem
{
    /// <summary>Un logiciel laissé de côté plus longtemps que cela n'est plus « en ce moment ».</summary>
    private static readonly TimeSpan s_recent = TimeSpan.FromMinutes(10);

    public long? AppId => appId;

    public string Name { get; private set; } = string.Empty;

    public bool IsSoftware { get; private set; }

    /// <summary>Faux pour un logiciel ouvert mais laissé de côté.</summary>
    public bool IsCounting { get; private set; }

    public string State => IsCounting ? Strings.LegendRunning : Strings.StatePaused;

    /// <summary>« Jeu, ouvert depuis 20 h 10 ».</summary>
    public string Details { get; private set; } = string.Empty;

    /// <summary>Compteur de toute la session, même commencée hier.</summary>
    public string Stopwatch { get; private set; } = string.Empty;

    public ImageSource? Image { get; private set; }

    public void Open() => open();

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public string Spoken => $"{Name}, {State}, {Details}";

    public static bool IsNow(SessionGroup group, DateTimeOffset now) =>
        group.IsOpen
        && (group.IsCounting || group.Sessions.Any(s => s.Active.Any(a => now - a.End < s_recent)));

    public void Update(SessionGroup group, ImageSource? image)
    {
        Name = group.App.Name;
        IsSoftware = group.App.Kind == AppKind.Software;
        IsCounting = group.IsCounting;
        Image = image;
        var kind = group switch
        {
            { App.Kind: AppKind.Software } => Strings.KindSoftware,
            { App.Kind: AppKind.Emulator } => Strings.NoGameDetected,
            { HostName: { } host } => Format.Text(Strings.OnHost, Strings.KindGame, host),
            _ => Strings.KindGame,
        };
        Details = $"{kind}, {Format.Text(Strings.OpenSince, Format.Time(group.Span.Start))}";
        Stopwatch = DurationText.Stopwatch(group.CountedWithin(group.Span));
        NotifyAll();
    }
}
