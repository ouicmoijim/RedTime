using Avalonia.Controls;
using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia;
using RedTime.App.Controls;
using RedTime.Core.Statistics;
using RedTime.Core;

namespace RedTime.App.Dialogs;

/// <summary>Nouvelles heures d'une session.</summary>
public partial class SessionDialog : DialogWindow
{
    private readonly Interval _original;
    private readonly string _originalStart;
    private readonly string _originalEnd;
    private Interval? _range;

    private SessionDialog(SessionGroup group)
    {
        _original = group.Span;
        _originalStart = Input(group.Span.Start);
        _originalEnd = Input(group.Span.End);
        InitializeComponent();
        AppTitle.Text = group.App.Name;
        StartDay.Value = Format.DayOf(group.Span.Start);
        EndDay.Value = Format.DayOf(group.Span.End);
        StartTime.Text = _originalStart;
        EndTime.Text = _originalEnd;

        StartDay.Changed += OnChanged;
        EndDay.Changed += OnChanged;
        OnChanged(this, EventArgs.Empty);
        Loaded += (_, _) =>
        {
            EndTime.Focus();
            EndTime.SelectAll();
        };
    }

    /// <returns><c>null</c> si l'utilisateur a annulé.</returns>
    public static Interval? Ask(SessionGroup group)
    {
        var dialog = new SessionDialog(group);
        return dialog.Ask() ? dialog._range : null;
    }

    /// <summary>Accepte « 20:10 », « 20 h 10 », « 20h » et « 8:10 PM ».</summary>
    public static TimeOnly? ParseTime(string text)
    {
        var match = TimePattern().Match(text);
        if (!match.Success)
        {
            return null;
        }

        var hour = int.Parse(match.Groups["hour"].ValueSpan, CultureInfo.InvariantCulture);
        var minute = match.Groups["minute"] is { Success: true } m ? int.Parse(m.ValueSpan, CultureInfo.InvariantCulture) : 0;
        if (match.Groups["half"] is { Success: true } half)
        {
            if (hour is < 1 or > 12)
            {
                return null;
            }

            hour = (hour % 12) + (char.ToUpperInvariant(half.ValueSpan[0]) == 'P' ? 12 : 0);
        }

        return hour < 24 && minute < 60 ? new TimeOnly(hour, minute) : null;
    }

    [GeneratedRegex(@"^\s*(?<hour>\d{1,2})(\s*[:hH]\s*(?<minute>\d{2})?)?\s*(?<half>[aApP])?\.?[mM]?\.?\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex TimePattern();

    internal static string Input(DateTimeOffset utc) =>
        utc.LocalDateTime.ToString(Core.Language.IsFrench ? "HH:mm" : "h:mm tt", CultureInfo.InvariantCulture);

    // Une heure laissée telle quelle garde ses secondes.
    private static DateTimeOffset? Read(DateOnly day, string text, string originalText, DateTimeOffset original) =>
        text == originalText && day == Format.DayOf(original) ? original
        : ParseTime(text) is { } time ? Interval.ToUtc(day.ToDateTime(time), TimeZoneInfo.Local)
        : null;

    private void OnText(object? sender, TextChangedEventArgs e) => OnChanged(sender, e);

    private void OnChanged(object? sender, EventArgs e)
    {
        if (Ok is null)
        {
            return;
        }

        var start = Read(StartDay.Value, StartTime.Text ?? string.Empty, _originalStart, _original.Start);
        var end = Read(EndDay.Value, EndTime.Text ?? string.Empty, _originalEnd, _original.End);
        _range = null;
        Result.Text = (start, end) switch
        {
            (null, _) or (_, null) => Strings.SessionBadTime,
            var (s, f) when f <= s => Strings.SessionBadOrder,
            var (_, f) when f > DateTimeOffset.UtcNow => Strings.SessionInFuture,
            var (s, f) => Format.Text(Strings.SessionNew, DurationText.Compact((_range = new Interval(s.Value, f.Value)).Value.Duration)),
        };
        Ok.IsEnabled = _range is not null && _range != _original;
        Note.IsVisible = _range is { } range && (range.Start < _original.Start || range.End > _original.End);
    }

    private void OnOk(object? sender, RoutedEventArgs e) => DialogResult = true;
}
