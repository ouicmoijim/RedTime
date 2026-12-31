using System.Windows.Media;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.App.Pages;

/// <summary>L'app au premier plan, ou une app qui l'était avant elle, avec son temps d'écran.</summary>
public sealed class NowRow(long appId, Action open) : ObservableModel, IAppItem
{
    /// <summary>Une app laissée de côté plus longtemps que cela n'est plus « en ce moment ».</summary>
    private static readonly TimeSpan s_recent = TimeSpan.FromMinutes(10);

    // Au-delà, « Hier » en dit plus que « Il y a 19 h 40 ».
    private static readonly TimeSpan s_sameDay = TimeSpan.FromHours(12);

    private TimeSpan _counted;
    private DateTimeOffset _readAt;

    public long? AppId => appId;

    public string Name { get; private set; } = string.Empty;

    public bool IsSoftware { get; private set; }

    /// <summary>Faux pour une app encore ouverte, mais laissée derrière.</summary>
    public bool IsInFront { get; private set; }

    /// <summary>« Au premier plan », « Il y a 3 min » ou « Hier ».</summary>
    public string State { get; private set; } = string.Empty;

    /// <summary>« Jeu, ouvert depuis 20 h 10 », ou « Jeu, ouvert de 20 h 10 à 22 h 05 ».</summary>
    public string Details { get; private set; } = string.Empty;

    /// <summary>Temps au premier plan de toute la session, même commencée hier.</summary>
    public string Stopwatch { get; private set; } = string.Empty;

    public ImageSource? Image { get; private set; }

    public void Open() => open();

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public string Spoken => $"{Name}, {State}, {Details}";

    public static bool IsNow(SessionGroup group, DateTimeOffset now) =>
        group.IsOpen && now - group.LastInFront(now) < s_recent;

    public void Update(SessionGroup group, DateTimeOffset now, ImageSource? image)
    {
        Name = group.App.Name;
        IsSoftware = group.App.Kind == AppKind.Software;
        IsInFront = group.IsActive;
        var last = group.LastInFront(now);
        var ago = now - last;
        State = IsInFront ? Strings.InFront
            : ago < TimeSpan.FromMinutes(1) ? Strings.JustNow
            : ago < s_sameDay ? Format.Text(Strings.TimeAgo, DurationText.Compact(ago))
            : Format.RelativeDay(Format.DayOf(last));
        Image = image;
        var kind = group switch
        {
            { App.Kind: AppKind.Software } => Strings.KindSoftware,
            { App.Kind: AppKind.Emulator } => Strings.NoGameDetected,
            { HostName: { } host } => Format.Text(Strings.OnHost, Strings.KindGame, host),
            _ => Strings.KindGame,
        };
        var (start, end) = (Format.Time(group.Span.Start), Format.Time(group.Span.End));
        Details = $"{kind}, {(group.IsOpen ? Format.Text(Strings.OpenSince, start) : Format.Text(Strings.OpenBetween, start, end))}";
        (_counted, _readAt) = (group.ActiveWithin(group.Span), now);
        Stopwatch = DurationText.Stopwatch(_counted);
        NotifyAll();
    }

    /// <summary>Fait avancer le compteur entre deux lectures de la base.</summary>
    public void Advance(DateTimeOffset now)
    {
        if (IsInFront)
        {
            Stopwatch = DurationText.Stopwatch(_counted + (now - _readAt));
            NotifyAll();
        }
    }
}
