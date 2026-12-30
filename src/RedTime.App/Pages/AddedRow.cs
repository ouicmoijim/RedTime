using System.Windows.Media;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App.Pages;

/// <summary>Du temps ajouté, sur le journal ou sur une fiche.</summary>
/// <param name="AppName">Montré sur le journal, ou <c>null</c> sur la fiche de l'app.</param>
/// <param name="Shown">Part comprise dans le jour affiché.</param>
public sealed record AddedRow(ManualEntry Entry, string? AppName, ImageSource? Image, bool IsSoftware, TimeSpan Shown, Corrections Corrections) : IAppItem
{
    public long? AppId => AppName is null ? null : Entry.Time.AppId;

    public string Name => AppName ?? string.Empty;

    public bool HasApp => AppName is not null;

    public string Title => AppName ?? When;

    public string Details => AppName is null ? string.Empty : When;

    public bool HasDetails => Details.Length > 0;

    public string Time => DurationText.Compact(Shown);

    public string Source => Entry.IsSteam ? Strings.AddedFromSteam : Strings.AddedTag;

    /// <summary>Un import se refait : il ne se modifie pas à la main.</summary>
    public bool CanEdit => !Entry.IsSteam;

    public string Spoken => $"{Title}, {When}, {Source}, {Time}";

    private string When
    {
        get
        {
            var time = Entry.Time;
            if (time.Dating == ManualDating.Range)
            {
                return Format.Text(Strings.AddedRange, Format.Range(time.From, time.To));
            }

            if (time.Dating == ManualDating.Undated)
            {
                return Strings.Undated;
            }

            var start = DateTimeOffset.FromUnixTimeSeconds(time.Start);
            var hours = $"{Format.Time(start)} – {Format.Time(start.AddSeconds(time.Seconds))}";
            return AppName is null ? $"{Format.RelativeDay(Format.DayOf(start))}, {hours}" : hours;
        }
    }
}
