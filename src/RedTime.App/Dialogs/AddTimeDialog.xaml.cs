using System.ComponentModel;
using System.Windows;
using RedTime.App.Controls;
using RedTime.App.Pages;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App.Dialogs;

/// <summary>Temps que l'utilisateur sait avoir passé, et que RedTime n'a pas vu.</summary>
public partial class AddTimeDialog : DialogWindow
{
    private const long NewAppId = 0;
    private static readonly TimeSpan s_longest = TimeSpan.FromHours(100_000);

    private readonly AppServices _services;
    private readonly ManualEntry? _entry;
    private ManualTime? _time;

    private AddTimeDialog(AppServices services, long? appId, DateOnly? day, ManualEntry? entry)
    {
        (_services, _entry) = (services, entry);
        InitializeComponent();
        Owner = Application.Current.MainWindow;

        // Le temps d'un émulateur va à ses jeux.
        var apps = services.Apps.List(AppStatus.Tracked)
            .Where(a => a.Kind != AppKind.Emulator)
            .OrderBy(a => a.Name, StringComparer.Create(Format.Culture, ignoreCase: true))
            .Select(a => new Choice<long>(a.Name, a.Id))
            .Append(new(Strings.AddTimeNewApp, NewAppId))
            .ToList();
        Apps.ItemsSource = apps;
        Apps.SelectedItem = apps.Find(a => a.Value == appId) ?? (apps.Count == 1 ? apps[0] : null);
        Kinds.ItemsSource = new Choice<AppKind>[] { new(Strings.KindGame, AppKind.Game), new(Strings.KindSoftware, AppKind.Software) };
        Kinds.SelectedIndex = 0;
        When.ItemsSource = new Choice<ManualDating>[]
        {
            new(Strings.AddTimeExact, ManualDating.Exact),
            new(Strings.AddTimeRange, ManualDating.Range),
            new(Strings.AddTimeUndated, ManualDating.Undated),
        };

        var time = entry?.Time;
        var start = time is { Dating: ManualDating.Exact } ? DateTimeOffset.FromUnixTimeSeconds(time.Start) : (DateTimeOffset?)null;
        When.SelectedValue = time?.Dating ?? (day is null ? ManualDating.Undated : ManualDating.Exact);
        Duration.Text = time is null ? string.Empty : DurationText.Compact(TimeSpan.FromSeconds(time.Seconds));
        Day.Value = start is { } s ? Format.DayOf(s) : day ?? Format.Today;
        Start.Text = start is { } t ? SessionDialog.Input(t) : string.Empty;
        First.Value = time is { Dating: ManualDating.Range } ? time.From : Format.Today.AddMonths(-1);
        Last.Value = time is { Dating: ManualDating.Range } ? time.To : Format.Today;

        var property = DependencyPropertyDescriptor.FromProperty(DateField.ValueProperty, typeof(DateField));
        foreach (var field in new[] { Day, First, Last })
        {
            property.AddValueChanged(field, OnChanged);
        }

        OnChanged(this, EventArgs.Empty);
        Loaded += (_, _) => (Apps.SelectedItem is null ? (UIElement)Apps : Duration).Focus();
    }

    private bool IsNew => Apps.SelectedItem is Choice<long> { Value: NewAppId };

    private string CleanName => AppName.Clean(NewName.Text);

    /// <returns><c>null</c> si l'utilisateur a annulé.</returns>
    public static ManualTime? Ask(AppServices services, long? appId, DateOnly? day, ManualEntry? entry = null)
    {
        var dialog = new AddTimeDialog(services, appId, day, entry);
        if (dialog.ShowDialog() != true)
        {
            return null;
        }

        return dialog.IsNew
            ? dialog._time! with { AppId = services.Apps.FindOrAdd(dialog.CleanName, (AppKind)dialog.Kinds.SelectedValue) }
            : dialog._time;
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        if (Ok is null || When.SelectedValue is not ManualDating dating)
        {
            return;
        }

        NewApp.Visibility = IsNew ? Visibility.Visible : Visibility.Collapsed;
        Exact.Visibility = dating == ManualDating.Exact ? Visibility.Visible : Visibility.Collapsed;
        Range.Visibility = dating == ManualDating.Range ? Visibility.Visible : Visibility.Collapsed;
        (_time, Result.Text) = Read(dating);
        Note.Text = _time is null ? string.Empty : NoteOf(_time);
        Note.Visibility = Note.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Ok.IsEnabled = _time is not null;
    }

    /// <returns>Le temps à enregistrer, ou <c>null</c> avec ce qui manque.</returns>
    private (ManualTime? Time, string Message) Read(ManualDating dating)
    {
        if (Apps.SelectedItem is not Choice<long> app || (IsNew && CleanName.Length == 0))
        {
            return (null, IsNew ? Strings.AddTimeNoName : Strings.AddTimeNoApp);
        }

        if (DurationText.Parse(Duration.Text) is not { } duration || duration < TimeSpan.FromSeconds(1))
        {
            return (null, Strings.AddTimeNoDuration);
        }

        if (duration > s_longest)
        {
            return (null, Strings.AddTimeTooLong);
        }

        // Une durée laissée telle quelle garde ses secondes.
        var seconds = _entry is { } old && Duration.Text == DurationText.Compact(TimeSpan.FromSeconds(old.Time.Seconds))
            ? old.Time.Seconds
            : (long)duration.TotalSeconds;
        var time = new ManualTime(app.Value, dating, seconds);
        var text = DurationText.Compact(duration);
        switch (dating)
        {
            case ManualDating.Exact:
                if (SessionDialog.ParseTime(Start.Text) is not { } hour)
                {
                    return (null, Strings.AddTimeNoStart);
                }

                var start = Interval.ToUtc(Day.Value.ToDateTime(hour), TimeZoneInfo.Local);
                if (duration > TimeSpan.FromHours(24))
                {
                    return (null, Strings.AddTimeOverDay);
                }

                return start + duration > DateTimeOffset.UtcNow
                    ? (null, Strings.SessionInFuture)
                    : (time with { Start = start.ToUnixTimeSeconds() },
                        Format.Text(Strings.AddTimeResultExact, text, Format.RelativeDay(Day.Value), Format.Time(start), Format.Time(start + duration)));

            case ManualDating.Range:
                var days = Last.Value.DayNumber - First.Value.DayNumber + 1;
                if (days < 1 || Last.Value > Format.Today)
                {
                    return (null, days < 1 ? Strings.AddTimeBadRange : Strings.AddTimeRangeInFuture);
                }

                return duration.TotalDays > days
                    ? (null, Strings.AddTimeRangeTooShort)
                    : (time with { From = First.Value, To = Last.Value },
                        Format.Text(Strings.AddTimeResultRange, text, DurationText.Compact(duration / days)));

            default:
                return (time, Format.Text(Strings.AddTimeResultUndated, text));
        }
    }

    /// <summary>Prévient d'un temps qui risque de compter deux fois.</summary>
    private string NoteOf(ManualTime time)
    {
        if (time.AppId == NewAppId)
        {
            return string.Empty;
        }

        if (time.Dating != ManualDating.Exact)
        {
            return _services.Entries.List(time.AppId).Any(e => e.IsSteam) ? Strings.AddTimeHasSteam : string.Empty;
        }

        var start = DateTimeOffset.FromUnixTimeSeconds(time.Start);
        var range = new Interval(start, start.AddSeconds(time.Seconds));
        var known = _services.Sessions.Load(range, DateTimeOffset.UtcNow, _services.Settings.GetCountingRules(), time.AppId)
            .Sum(s => s.CountedWithin(range).TotalSeconds);
        return known >= 60 ? Format.Text(Strings.AddTimeOverlap, DurationText.Compact(TimeSpan.FromSeconds(known))) : string.Empty;
    }

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
}
