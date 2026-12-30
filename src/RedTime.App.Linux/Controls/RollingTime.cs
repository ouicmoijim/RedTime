using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using RedTime.Core.Statistics;

namespace RedTime.App.Controls;

/// <summary>Un total qui défile jusqu'à sa valeur quand la page s'ouvre ou que la période change.</summary>
public sealed class RollingTime : TextBlock
{
    public static readonly StyledProperty<TimeSpan> TimeProperty = AvaloniaProperty.Register<RollingTime, TimeSpan>(nameof(Time));

    // Un compteur qui avance de lui-même, minute par minute, n'a pas à défiler.
    private static readonly TimeSpan s_step = TimeSpan.FromMinutes(3);

    private readonly Growth _growth;
    private TimeSpan _from;

    static RollingTime() => TimeProperty.Changed.AddClassHandler<RollingTime>((t, e) => t.OnTime(e.GetOldValue<TimeSpan>()));

    public RollingTime()
    {
        _growth = new Growth(this, Display);
        Display();
        Loaded += (_, _) =>
        {
            _from = TimeSpan.Zero;
            _growth.Play();
        };
    }

    public TimeSpan Time
    {
        get => GetValue(TimeProperty);
        set => SetValue(TimeProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    private void OnTime(TimeSpan old)
    {
        // Un lecteur d'écran lit toujours le vrai total.
        AutomationProperties.SetName(this, DurationText.Compact(Time));
        if (!_growth.IsRunning && IsLoaded && IsEffectivelyVisible && (Time - old).Duration() >= s_step)
        {
            _from = old;
            _growth.Play();
        }

        Display();
    }

    private void Display() => Text = DurationText.Compact(_from + ((Time - _from) * Motion.Ease(_growth.Value)));
}
