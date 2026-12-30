using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using RedTime.Core.Statistics;

namespace RedTime.App.Controls;

/// <summary>Un total qui défile jusqu'à sa valeur quand la page s'ouvre ou que la période change.</summary>
public sealed class RollingTime : TextBlock
{
    public static readonly DependencyProperty TimeProperty = DependencyProperty.Register(
        nameof(Time), typeof(TimeSpan), typeof(RollingTime), new PropertyMetadata(TimeSpan.Zero, (d, e) => ((RollingTime)d).OnTime((TimeSpan)e.OldValue)));

    private static readonly DependencyProperty s_progressProperty = DependencyProperty.Register(
        "Progress", typeof(double), typeof(RollingTime), new PropertyMetadata(1.0, (d, _) => ((RollingTime)d).Display()));

    // Un compteur qui avance de lui-même, minute par minute, n'a pas à défiler.
    private static readonly TimeSpan s_step = TimeSpan.FromMinutes(3);

    private TimeSpan _from;

    public RollingTime()
    {
        Display();
        Loaded += (_, _) =>
        {
            if (Motion.IsOn)
            {
                Roll(TimeSpan.Zero);
            }
        };
    }

    public TimeSpan Time
    {
        get => (TimeSpan)GetValue(TimeProperty);
        set => SetValue(TimeProperty, value);
    }

    private TimeSpan Shown => _from + ((Time - _from) * Motion.Ease((double)GetValue(s_progressProperty)));

    private void OnTime(TimeSpan old)
    {
        // Un lecteur d'écran lit toujours le vrai total.
        AutomationProperties.SetName(this, DurationText.Compact(Time));
        var isRolling = (double)GetValue(s_progressProperty) < 1;
        if (!isRolling && IsLoaded && IsVisible && Motion.IsOn && (Time - old).Duration() >= s_step)
        {
            Roll(old);
        }
        else
        {
            Display();
        }
    }

    private void Roll(TimeSpan from)
    {
        _from = from;
        Motion.Play(this, s_progressProperty, Motion.Growth, Motion.Arrival);
    }

    private void Display() => Text = DurationText.Compact(Shown);
}
