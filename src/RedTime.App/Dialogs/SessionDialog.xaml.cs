using System.ComponentModel;
using System.Windows;
using RedTime.App.Controls;
using RedTime.Core.Statistics;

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
        _originalStart = TimeInput.Show(group.Span.Start);
        _originalEnd = TimeInput.Show(group.Span.End);
        InitializeComponent();
        Owner = Application.Current.MainWindow;
        AppTitle.Text = group.App.Name;
        StartDay.Value = Format.DayOf(group.Span.Start);
        EndDay.Value = Format.DayOf(group.Span.End);
        StartTime.Text = _originalStart;
        EndTime.Text = _originalEnd;

        var property = DependencyPropertyDescriptor.FromProperty(DateField.ValueProperty, typeof(DateField));
        property.AddValueChanged(StartDay, OnChanged);
        property.AddValueChanged(EndDay, OnChanged);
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
        return dialog.ShowDialog() == true ? dialog._range : null;
    }

    // Une heure laissée telle quelle garde ses secondes.
    private static DateTimeOffset? Read(DateOnly day, string text, string originalText, DateTimeOffset original) =>
        text == originalText && day == Format.DayOf(original) ? original
        : TimeInput.Parse(text) is { } time ? Interval.ToUtc(day.ToDateTime(time), TimeZoneInfo.Local)
        : null;

    private void OnChanged(object? sender, EventArgs e)
    {
        if (Ok is null)
        {
            return;
        }

        var start = Read(StartDay.Value, StartTime.Text, _originalStart, _original.Start);
        var end = Read(EndDay.Value, EndTime.Text, _originalEnd, _original.End);
        _range = null;
        Result.Text = (start, end) switch
        {
            (null, _) or (_, null) => Strings.SessionBadTime,
            var (s, f) when f <= s => Strings.SessionBadOrder,
            var (_, f) when f > DateTimeOffset.UtcNow => Strings.SessionInFuture,
            var (s, f) => Format.Text(Strings.SessionNew, DurationText.Compact((_range = new Interval(s.Value, f.Value)).Value.Duration)),
        };
        Ok.IsEnabled = _range is not null && _range != _original;
        Note.Visibility = _range is { } range && (range.Start < _original.Start || range.End > _original.End)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
}
