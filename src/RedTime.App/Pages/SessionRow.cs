using System.Windows.Media;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.App.Pages;

/// <summary>Une session du journal ou d'une fiche.</summary>
public sealed class SessionRow(SessionGroup group, Corrections corrections, Action? openApp) : ObservableModel
{
    /// <summary>Ce que montre la ligne. Lu aussi par la fenêtre de correction.</summary>
    public SessionGroup Group { get; private set; } = group;

    /// <summary>L'app sur le journal, le jour sur une fiche.</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>« 20 h 10 – 22 h 24, sur Fritchii ».</summary>
    public string Period { get; private set; } = string.Empty;

    /// <summary>Temps au premier plan.</summary>
    public string Time { get; private set; } = string.Empty;

    public bool IsSoftware => Group.App.Kind == AppKind.Software;

    public string AppName => Group.App.Name;

    public ImageSource? Image { get; private set; }

    /// <summary>Le journal montre l'icône et mène à la fiche.</summary>
    public bool HasApp => openApp is not null;

    /// <summary>Seul l'agent touche à une session en cours.</summary>
    public bool CanEdit => !Group.IsOpen;

    public bool IsSuspicious => Group.IsSuspicious;

    public bool IsChecked => Group.Sessions.All(s => s.IsChecked);

    public void Open() => openApp?.Invoke();

    public void Edit() => corrections.Edit(Group);

    public void Delete() => corrections.Delete(Group);

    public void Confirm() => corrections.Confirm(Group);

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public override string ToString() => $"{Title}, {Period}, {Strings.InFront} {Time}";

    public static (long AppId, DateTimeOffset Start) KeyOf(SessionGroup group) => (group.App.Id, group.Span.Start);

    public static (long AppId, DateTimeOffset Start) KeyOf(SessionRow row) => KeyOf(row.Group);

    /// <param name="range">Seul le temps compris dedans est affiché.</param>
    /// <param name="day">Jour du journal, ou <c>null</c> pour écrire la date de chaque session.</param>
    public void Update(SessionGroup current, Interval range, DateOnly? day, ImageSource? image)
    {
        Group = current;
        Image = image;
        var (start, end) = (current.Span.Start, current.Span.End);
        Title = day is null ? Format.RelativeDay(Format.DayOf(start)) : current.App.Name;
        Period = $"{Moment(start, day ?? Format.DayOf(start))} – "
            + (current.IsOpen ? Strings.Ongoing : Moment(end, day ?? Format.DayOf(start)));
        if (current.HostName is { } host)
        {
            Period = Format.Text(Strings.PeriodOnHost, Period, host);
        }

        Time = DurationText.Compact(current.ActiveWithin(range));
        Period += $", {Format.Text(Strings.OpenFor, DurationText.Compact(current.OpenWithin(range)))}";
        NotifyAll();
    }

    // Une session qui passe minuit écrit aussi la date de l'autre jour.
    private static string Moment(DateTimeOffset time, DateOnly day) => Format.DayOf(time) == day
        ? Format.Time(time)
        : $"{Format.ShortDay(Format.DayOf(time))}, {Format.Time(time)}";
}
