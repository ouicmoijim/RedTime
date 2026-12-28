using System.ComponentModel;
using System.Globalization;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.App.Pages;

/// <summary>Une session affichée.</summary>
public sealed class SessionRow(SessionGroup group) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public (long AppId, DateTimeOffset Start) Key { get; } = KeyOf(group);

    public string Name { get; } = group.App.Name;

    public bool IsSoftware { get; } = group.App.Kind == AppKind.Software;

    /// <summary>Faux pour un logiciel ouvert mais laissé de côté.</summary>
    public bool IsCounting { get; private set; }

    public string State => IsCounting ? Strings.LegendRunning : Strings.StatePaused;

    /// <summary>« Jeu, ouvert depuis 20 h 10 ».</summary>
    public string Details { get; private set; } = string.Empty;

    /// <summary>« 20 h 10 – 22 h 24 ».</summary>
    public string Period { get; private set; } = string.Empty;

    /// <summary>Compteur de toute la session, même commencée hier.</summary>
    public string Stopwatch { get; private set; } = string.Empty;

    public string Open { get; private set; } = string.Empty;

    public string Active { get; private set; } = string.Empty;

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public string Description => $"{Name}, {Period}, {Strings.ColumnOpen} {Open}, {Strings.ColumnActive} {Active}";

    public static (long AppId, DateTimeOffset Start) KeyOf(SessionGroup group) => (group.App.Id, group.Span.Start);

    public void Update(SessionGroup group, Interval day)
    {
        var start = Time(group.Span.Start);
        IsCounting = group.IsOpen && (!IsSoftware || group.IsActive);
        Details = $"{(IsSoftware ? Strings.KindSoftware : Strings.KindGame)}, {Strings.OpenSince} {start}";
        Period = $"{start} – {(group.IsOpen ? Strings.Ongoing : Time(group.Span.End))}";
        Stopwatch = DurationText.Stopwatch(group.CountedWithin(group.Span));
        Open = DurationText.Compact(group.OpenWithin(day));
        Active = DurationText.Compact(group.ActiveWithin(day));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    private static string Time(DateTimeOffset utc)
    {
        var local = utc.ToLocalTime();
        return string.Create(CultureInfo.InvariantCulture, $"{local.Hour} h {local.Minute:00}");
    }
}
