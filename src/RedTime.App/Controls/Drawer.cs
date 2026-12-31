using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace RedTime.App.Controls;

/// <summary>
/// Menu rangé hors de la fenêtre, à gauche. Il glisse par-dessus la page quand la souris approche du bord, et se
/// range dès qu'elle s'éloigne. Ouvert par son bouton, il reste jusqu'à un choix, un clic à côté ou Échap.
/// </summary>
public sealed class Drawer : Border
{
    /// <summary>Largeur, au bord de la fenêtre, où l'approche de la souris ouvre le menu.</summary>
    public const double EdgeWidth = 60;

    /// <summary>Le bouton du menu. Il reprend le focus du clavier quand le menu se range.</summary>
    public static readonly DependencyProperty OpenerProperty =
        DependencyProperty.Register(nameof(Opener), typeof(UIElement), typeof(Drawer));

    // Une souris qui ne fait que passer, vers un autre écran par exemple, ne doit rien ouvrir.
    private static readonly TimeSpan s_openDelay = TimeSpan.FromMilliseconds(110);
    private static readonly TimeSpan s_closeDelay = TimeSpan.FromMilliseconds(280);

    private readonly TranslateTransform _shift = new();
    private readonly DispatcherTimer _delay;

    // Faux juste après un choix : la souris est encore près du bord, mais l'utilisateur a fini.
    private bool _isArmed = true;

    public Drawer()
    {
        Visibility = Visibility.Collapsed;
        HorizontalAlignment = HorizontalAlignment.Left;
        RenderTransform = _shift;
        _delay = new DispatcherTimer(DispatcherPriority.Input);
        _delay.Tick += (_, _) => OnDelay();
    }

    public UIElement? Opener
    {
        get => (UIElement?)GetValue(OpenerProperty);
        set => SetValue(OpenerProperty, value);
    }

    public bool IsOpen { get; private set; }

    /// <summary>Ouvert par son bouton : l'éloignement de la souris ne le range pas.</summary>
    public bool IsPinned { get; private set; }

    /// <summary>Un menu ouvert depuis celui-ci le garde en place.</summary>
    public bool IsHeld
    {
        get;
        set
        {
            field = value;
            if (value)
            {
                // Un menu qui s'ouvre prend la souris : le tiroir l'a déjà vue partir et s'apprêtait à se fermer.
                _delay.Stop();
            }
        }
    }

    /// <summary>Le bouton : ouvre pour de bon, ou garde ce que l'approche de la souris a déjà ouvert, ou range.</summary>
    public void Toggle()
    {
        if (IsPinned)
        {
            Close();
            return;
        }

        IsPinned = true;
        Open();
    }

    public void Close()
    {
        _delay.Stop();
        IsPinned = false;
        _isArmed = false;
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        if (IsKeyboardFocusWithin)
        {
            Opener?.Focus();
        }

        // Ce qui est en train de partir ne se clique plus.
        IsHitTestVisible = false;
        Slide(-ActualWidth, () => Visibility = Visibility.Collapsed);
    }

    /// <summary>La souris a bougé.</summary>
    /// <param name="at">Sa place dans la fenêtre, ou <c>null</c> si elle vient d'en sortir.</param>
    public void OnPointer(Point? at)
    {
        var isNear = at is { } point && point.X < (IsOpen ? ActualWidth : EdgeWidth);
        _isArmed |= !isNear;

        // Un bouton enfoncé : l'utilisateur fait défiler ou sélectionne, il ne cherche pas le menu.
        var changes = IsOpen ? !isNear && !IsPinned && !IsHeld : isNear && _isArmed && Mouse.LeftButton == MouseButtonState.Released;
        if (!changes)
        {
            _delay.Stop();
        }
        else if (!_delay.IsEnabled)
        {
            _delay.Interval = IsOpen ? s_closeDelay : s_openDelay;
            _delay.Start();
        }
    }

    private void OnDelay()
    {
        _delay.Stop();
        if (IsOpen)
        {
            Close();

            // La souris est déjà loin : son prochain passage compte.
            _isArmed = true;
        }
        else
        {
            Open();
        }
    }

    private void Open()
    {
        _delay.Stop();
        if (IsOpen)
        {
            return;
        }

        IsOpen = true;
        IsHitTestVisible = true;
        if (Visibility != Visibility.Visible)
        {
            _shift.X = -Width;
            Visibility = Visibility.Visible;
        }

        Slide(0, null);
    }

    private void Slide(double to, Action? done)
    {
        // Comme pour une page : déplacer une image du menu coûte moins que redessiner son texte.
        CacheMode = new BitmapCache(VisualTreeHelper.GetDpi(this).DpiScaleX) { SnapsToDevicePixels = true, EnableClearType = true };
        var wasOpen = IsOpen;
        Motion.Slide(_shift, to, () =>
        {
            if (wasOpen == IsOpen)
            {
                CacheMode = null;
                done?.Invoke();
            }
        });
    }
}
