using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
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

    /// <summary>Le fond rouge passe d'un choix à l'autre.</summary>
    public static readonly TimeSpan Glide = TimeSpan.FromMilliseconds(240);

    /// <summary>Respire doucement, sans fin : ce que l'élément montre est en cours.</summary>
    public static readonly DependencyProperty BreathesProperty = Register("Breathes", Breathe);

    /// <summary>Fait un tour sur lui-même de temps en temps, sans fin. Demande un <see cref="RotateTransform"/>.</summary>
    public static readonly DependencyProperty TurnsProperty = Register("Turns", Turn);

    /// <summary>Monte du bas quand il apparaît.</summary>
    public static readonly DependencyProperty RisesProperty = DependencyProperty.RegisterAttached(
        "Rises", typeof(bool), typeof(Motion), new PropertyMetadata(false, (d, _) => ((UIElement)d).IsVisibleChanged += OnRise));

    private static readonly DependencyProperty s_loopProperty = DependencyProperty.RegisterAttached("Loop", typeof(Loop), typeof(Motion));

    private const int BreathMilliseconds = 3600;
    private const int TurnMilliseconds = 9000;

    private static AnimationLevel s_level = AnimationLevel.All;
    private static bool s_isWatched;

    private static event Action? Changed;

    /// <summary>Choix de l'utilisateur.</summary>
    public static AnimationLevel Level
    {
        get => s_level;
        set
        {
            s_level = value;
            Changed?.Invoke();
        }
    }

    /// <summary>La fenêtre est devant.</summary>
    public static bool IsWatched
    {
        get => s_isWatched;
        set
        {
            if (s_isWatched != value)
            {
                s_isWatched = value;
                Changed?.Invoke();
            }
        }
    }

    public static bool IsOn => s_level != AnimationLevel.None;

    /// <summary>Attente avant qu'un graphique commence à monter : la page doit d'abord être arrivée.</summary>
    public static TimeSpan Arrival { get; set; }

    public static bool GetBreathes(DependencyObject element) => (bool)element.GetValue(BreathesProperty);

    public static void SetBreathes(DependencyObject element, bool value) => element.SetValue(BreathesProperty, value);

    public static bool GetTurns(DependencyObject element) => (bool)element.GetValue(TurnsProperty);

    public static void SetTurns(DependencyObject element, bool value) => element.SetValue(TurnsProperty, value);

    public static bool GetRises(DependencyObject element) => (bool)element.GetValue(RisesProperty);

    public static void SetRises(DependencyObject element, bool value) => element.SetValue(RisesProperty, value);

    /// <summary>De 0 à 1, puis plus rien : la propriété reprend sa valeur de base, qui doit être 1.</summary>
    public static void Play(UIElement element, DependencyProperty progress, TimeSpan duration, TimeSpan delay)
    {
        var steps = new DoubleAnimationUsingKeyFrames
        {
            KeyFrames =
            [
                new DiscreteDoubleKeyFrame(0, TimeSpan.Zero),
                new LinearDoubleKeyFrame(0, delay),
                new LinearDoubleKeyFrame(1, delay + duration),
            ],
            FillBehavior = FillBehavior.Stop,
        };
        steps.Freeze();
        element.BeginAnimation(progress, steps);
    }

    /// <summary>Fait glisser de côté ce que <paramref name="shift"/> déplace, depuis l'endroit où il se trouve.</summary>
    /// <param name="done">Appelé à l'arrivée.</param>
    public static void Slide(TranslateTransform shift, double to, Action done)
    {
        var from = shift.X;
        shift.X = to;
        if (!IsOn || from == to)
        {
            shift.BeginAnimation(TranslateTransform.XProperty, null);
            done();
            return;
        }

        var slide = new DoubleAnimation(from, to, Glide)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop,
        };
        slide.Completed += (_, _) => done();
        shift.BeginAnimation(TranslateTransform.XProperty, slide);
    }

    /// <summary>Part vite et se pose en douceur.</summary>
    public static double Ease(double progress)
    {
        var left = 1 - Math.Clamp(progress, 0, 1);
        return 1 - (left * left * left);
    }

    private static void OnRise(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true && IsOn)
        {
            var shift = new TranslateTransform();
            ((UIElement)sender).RenderTransform = shift;
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(50, 0, Glide)
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop,
            });
        }
    }

    private static void Breathe(FrameworkElement element, bool runs)
    {
        if (!runs)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            return;
        }

        var breath = new DoubleAnimation(1, 0.3, TimeSpan.FromMilliseconds(BreathMilliseconds / 2.0))
        {
            AutoReverse = true,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },

            // Tous les points respirent ensemble, peu importe quand ils sont apparus.
            BeginTime = TimeSpan.FromMilliseconds(-(Environment.TickCount64 % BreathMilliseconds)),
        };
        Start(element, UIElement.OpacityProperty, breath, frames: 15);
    }

    private static void Turn(FrameworkElement element, bool runs)
    {
        if (element.RenderTransform is not RotateTransform { IsFrozen: false } rotation)
        {
            return;
        }

        if (!runs)
        {
            rotation.BeginAnimation(RotateTransform.AngleProperty, null);
            return;
        }

        var turn = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(TurnMilliseconds),
            KeyFrames =
            [
                new DiscreteDoubleKeyFrame(0, TimeSpan.Zero),
                new LinearDoubleKeyFrame(0, TimeSpan.FromSeconds(1.2)),
                new EasingDoubleKeyFrame(360, TimeSpan.FromSeconds(5.2), new SineEase { EasingMode = EasingMode.EaseInOut }),
            ],
        };
        Start(rotation, RotateTransform.AngleProperty, turn, frames: 30);
    }

    private static void Start(IAnimatable target, DependencyProperty property, AnimationTimeline animation, int frames)
    {
        animation.RepeatBehavior = RepeatBehavior.Forever;
        Timeline.SetDesiredFrameRate(animation, frames);
        animation.Freeze();
        target.BeginAnimation(property, animation);
    }

    private static DependencyProperty Register(string name, Action<FrameworkElement, bool> run) => DependencyProperty.RegisterAttached(
        name,
        typeof(bool),
        typeof(Motion),
        new PropertyMetadata(false, (d, e) =>
        {
            var element = (FrameworkElement)d;
            if (element.GetValue(s_loopProperty) is not Loop loop)
            {
                element.SetValue(s_loopProperty, loop = new Loop(element, run));
            }

            loop.IsWanted = (bool)e.NewValue;
        }));

    /// <summary>Une animation sans fin, qui ne tourne que si quelqu'un peut la voir.</summary>
    private sealed class Loop
    {
        private readonly FrameworkElement _element;
        private readonly Action<FrameworkElement, bool> _run;
        private bool _isWanted;
        private bool _isRunning;

        public Loop(FrameworkElement element, Action<FrameworkElement, bool> run)
        {
            (_element, _run) = (element, run);
            element.Loaded += (_, _) =>
            {
                Changed -= Update;
                Changed += Update;
                Update();
            };
            element.Unloaded += (_, _) =>
            {
                Changed -= Update;
                Update();
            };
            element.IsVisibleChanged += (_, _) => Update();
            if (element.IsLoaded)
            {
                Changed += Update;
            }
        }

        public bool IsWanted
        {
            set
            {
                _isWanted = value;
                Update();
            }
        }

        private void Update()
        {
            var runs = _isWanted && s_level == AnimationLevel.All && s_isWatched && _element is { IsLoaded: true, IsVisible: true };
            if (runs != _isRunning)
            {
                _isRunning = runs;
                _run(_element, runs);
            }
        }
    }
}
