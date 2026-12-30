using System.Diagnostics;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using RedTime.Platform.Storage;

namespace RedTime.App.Controls;

/// <summary>
/// Toutes les animations passent par ici : durées, réglage de l'utilisateur et arrêt des animations permanentes
/// dès que la fenêtre n'est plus devant. Un jeu au premier plan ne partage donc rien avec elles.
/// </summary>
public static class Motion
{
    /// <summary>Une page chasse l'autre.</summary>
    public static readonly TimeSpan Sweep = TimeSpan.FromMilliseconds(420);

    /// <summary>Un graphique monte, une barre s'allonge, un total défile.</summary>
    public static readonly TimeSpan Growth = TimeSpan.FromMilliseconds(650);

    /// <summary>Respire doucement, sans fin : ce que l'élément montre est en cours.</summary>
    public static readonly AttachedProperty<bool> BreathesProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("Breathes", typeof(Motion));

    /// <summary>Fait un tour sur lui-même de temps en temps, sans fin. Demande un <see cref="RotateTransform"/>.</summary>
    public static readonly AttachedProperty<bool> TurnsProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("Turns", typeof(Motion));

    private const double BreathSeconds = 3.6;
    private const double TurnSeconds = 9;
    private const double TurnStart = 1.2;
    private const double TurnEnd = 5.2;

    // Quinze images par seconde suffisent à ces mouvements lents.
    private static readonly TimeSpan s_frame = TimeSpan.FromMilliseconds(66);
    private static readonly HashSet<Control> s_living = [];

    private static DispatcherTimer? s_clock;
    private static AnimationLevel s_level = AnimationLevel.All;
    private static bool s_isWatched;

    static Motion()
    {
        BreathesProperty.Changed.AddClassHandler<Control>((c, _) => Follow(c));
        TurnsProperty.Changed.AddClassHandler<Control>((c, _) => Follow(c));
    }

    /// <summary>Choix de l'utilisateur.</summary>
    public static AnimationLevel Level
    {
        get => s_level;
        set
        {
            s_level = value;
            Update();
        }
    }

    /// <summary>La fenêtre est devant.</summary>
    public static bool IsWatched
    {
        get => s_isWatched;
        set
        {
            s_isWatched = value;
            Update();
        }
    }

    public static bool IsOn => s_level != AnimationLevel.None;

    /// <summary>Attente avant qu'un graphique commence à monter : la page doit d'abord être arrivée.</summary>
    public static TimeSpan Arrival { get; set; }

    /// <summary>La nouvelle page monte par-dessus l'ancienne, ou <c>null</c> sans animations.</summary>
    public static IPageTransition? PageChange => IsOn ? new PageSlide(Sweep, PageSlide.SlideAxis.Vertical)
    {
        SlideInEasing = new Avalonia.Animation.Easings.CubicEaseOut(),
        SlideOutEasing = new Avalonia.Animation.Easings.CubicEaseOut(),
    }
    : null;

    public static bool GetBreathes(Control element) => element.GetValue(BreathesProperty);

    public static void SetBreathes(Control element, bool value) => element.SetValue(BreathesProperty, value);

    public static bool GetTurns(Control element) => element.GetValue(TurnsProperty);

    public static void SetTurns(Control element, bool value) => element.SetValue(TurnsProperty, value);

    /// <summary>Part vite et se pose en douceur.</summary>
    public static double Ease(double progress)
    {
        var left = 1 - Math.Clamp(progress, 0, 1);
        return 1 - (left * left * left);
    }

    private static void Follow(Control element)
    {
        element.AttachedToVisualTree -= OnAttached;
        element.DetachedFromVisualTree -= OnDetached;
        if (GetBreathes(element) || GetTurns(element))
        {
            element.AttachedToVisualTree += OnAttached;
            element.DetachedFromVisualTree += OnDetached;
            if (TopLevel.GetTopLevel(element) is not null)
            {
                s_living.Add(element);
            }
        }
        else
        {
            Rest(element);
        }

        Update();
    }

    private static void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        s_living.Add((Control)sender!);
        Update();
    }

    private static void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        Rest((Control)sender!);
        Update();
    }

    private static void Rest(Control element)
    {
        s_living.Remove(element);
        Pose(element, 1, 0);
    }

    /// <summary>L'horloge ne tourne que si quelqu'un peut voir quelque chose bouger.</summary>
    private static void Update()
    {
        var runs = s_level == AnimationLevel.All && s_isWatched && s_living.Count > 0;
        if (runs == (s_clock is not null))
        {
            return;
        }

        if (runs)
        {
            s_clock = new DispatcherTimer(s_frame, DispatcherPriority.Background, (_, _) => Tick());
            s_clock.Start();
            return;
        }

        s_clock!.Stop();
        s_clock = null;
        foreach (var element in s_living)
        {
            Pose(element, 1, 0);
        }
    }

    private static void Tick()
    {
        // Tous les points respirent ensemble, peu importe quand ils sont apparus.
        var now = Stopwatch.GetElapsedTime(0).TotalSeconds;
        var opacity = 0.65 + (0.35 * Math.Cos(now % BreathSeconds / BreathSeconds * Math.Tau));
        var turn = Math.Clamp(((now % TurnSeconds) - TurnStart) / (TurnEnd - TurnStart), 0, 1);
        var angle = 180 * (1 - Math.Cos(turn * Math.PI));
        foreach (var element in s_living)
        {
            if (element.IsEffectivelyVisible)
            {
                Pose(element, opacity, angle);
            }
        }
    }

    private static void Pose(Control element, double opacity, double angle)
    {
        if (GetTurns(element))
        {
            if (element.RenderTransform is RotateTransform rotation)
            {
                rotation.Angle = angle % 360;
            }
        }
        else
        {
            element.Opacity = opacity;
        }
    }
}

/// <summary>Fait avancer un dessin de 0 à 1, une seule fois. À 1, plus rien ne tourne.</summary>
/// <param name="changed">Redessine.</param>
internal sealed class Growth(Control owner, Action changed)
{
    private TimeSpan? _start;
    private bool _isRunning;

    public double Value { get; private set; } = 1;

    public bool IsRunning => _isRunning;

    public void Play()
    {
        if (!Motion.IsOn || TopLevel.GetTopLevel(owner) is not { } window)
        {
            return;
        }

        (Value, _start) = (0, null);
        if (!_isRunning)
        {
            _isRunning = true;
            window.RequestAnimationFrame(Step);
        }

        changed();
    }

    private void Step(TimeSpan now)
    {
        _start ??= now + Motion.Arrival;
        Value = Math.Clamp((now - _start.Value) / Motion.Growth, 0, 1);
        if (Value < 1 && TopLevel.GetTopLevel(owner) is { } window)
        {
            window.RequestAnimationFrame(Step);
        }
        else
        {
            (Value, _isRunning) = (1, false);
        }

        changed();
    }
}
