using System.Windows.Media;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.App.Pages;

/// <summary>L'app au premier plan, ou une app qui l'était il y a peu, avec son temps d'écran.</summary>
public sealed class NowRow(long appId, Action open) : ObservableModel, IAppItem
{
    /// <summary>Une app laissée de côté plus longtemps que cela n'est plus « en ce moment ».</summary>
    private static readonly TimeSpan s_recent = TimeSpan.FromMinutes(10);

    public long? AppId => appId;

    public string Name { get; private set; } = string.Empty;

    public bool IsSoftware { get; private set; }

    /// <summary>Faux pour une app encore ouverte, mais laissée derrière.</summary>
    public bool IsInFront { get; private set; }

    /// <summary>« Au premier plan », ou « Il y a 3 min ».</summary>
    public string State { get; private set; } = string.Empty;

    /// <summary>« Jeu, ouvert depuis 20 h 10 ».</summary>
    public string Details { get; private set; } = string.Empty;

    /// <summary>Temps au premier plan de toute la session, même commencée hier.</summary>
    public string Stopwatch { get; private set; } = string.Empty;

    public ImageSource? Image { get; private set; }

    public void Open() => open();

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public string Spoken => $"{Name}, {State}, {Details}";

    public static bool IsNow(SessionGroup group, DateTimeOffset now) =>
        group.IsOpen && now - LastInFront(group, now) < s_recent;

    public static DateTimeOffset LastInFront(SessionGroup group, DateTimeOffset now) => group.IsActive
        ? now
        : group.Sessions.SelectMany(s => s.Active).Select(a => a.End).DefaultIfEmpty(DateTimeOffset.MinValue).Max();

    public void Update(SessionGroup group, DateTimeOffset now, ImageSource? image)
    {
        Name = group.App.Name;
        IsSoftware = group.App.Kind == AppKind.Software;
        IsInFront = group.IsActive;
        var ago = now - LastInFront(group, now);
        State = IsInFront ? Strings.InFront
            : ago < TimeSpan.FromMinutes(1) ? Strings.JustNow
            : Format.Text(Strings.TimeAgo, DurationText.Compact(ago));
        Image = image;
        var kind = group switch
        {
            { App.Kind: AppKind.Software } => Strings.KindSoftware,
            { App.Kind: AppKind.Emulator } => Strings.NoGameDetected,
            { HostName: { } host } => Format.Text(Strings.OnHost, Strings.KindGame, host),
            _ => Strings.KindGame,
        };
        Details = $"{kind}, {Format.Text(Strings.OpenSince, Format.Time(group.Span.Start))}";
        Stopwatch = DurationText.Stopwatch(group.ActiveWithin(group.Span));
        NotifyAll();
    }
}
