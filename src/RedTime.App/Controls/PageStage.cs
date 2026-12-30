using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace RedTime.App.Controls;

/// <summary>D'où vient la page qui arrive.</summary>
public enum PageMove
{
    /// <summary>Une section du menu : elle monte et chasse l'autre vers le haut.</summary>
    Up,

    /// <summary>Une fiche ouverte depuis une page : elle vient de la droite.</summary>
    Deeper,

    /// <summary>Le retour à la page d'avant, par la gauche.</summary>
    Back,
}

/// <summary>
/// Montre une page. Quand elle change, l'ancienne sort pendant que la nouvelle entre. L'ancienne n'est plus qu'une
/// image : elle ne réagit plus, et un lecteur d'écran ne la voit pas.
/// </summary>
public sealed class PageStage : Decorator
{
    // Les graphiques démarrent un peu avant que la page soit tout à fait posée : les deux gestes s'enchaînent.
    private static readonly TimeSpan s_overlap = TimeSpan.FromMilliseconds(130);

    private readonly TranslateTransform _leaving = new();
    private readonly TranslateTransform _arriving = new();
    private ImageSource? _picture;
    private int _moves;

    public PageStage() => ClipToBounds = true;

    /// <param name="change">Met la nouvelle page en place.</param>
    public void Show(Action change, PageMove move)
    {
        if (!Motion.IsOn || !IsLoaded || !IsVisible || ActualWidth < 1 || ActualHeight < 1)
        {
            change();
            return;
        }

        // Une page changée en plein mouvement repart de ce qui est à l'écran.
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var picture = new RenderTargetBitmap(
            (int)Math.Ceiling(ActualWidth * scale), (int)Math.Ceiling(ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        picture.Render(this);
        picture.Freeze();
        _picture = picture;

        var (property, from) = move switch
        {
            PageMove.Up => (TranslateTransform.YProperty, ActualHeight),
            PageMove.Deeper => (TranslateTransform.XProperty, ActualWidth),
            _ => (TranslateTransform.XProperty, -ActualWidth),
        };
        Stop();
        _arriving.SetValue(property, from);
        Child.RenderTransform = _arriving;

        // Une page de texte serait redessinée à chaque image. Déplacer son image ne coûte presque rien.
        Child.CacheMode = new BitmapCache(scale) { SnapsToDevicePixels = true, EnableClearType = true };
        InvalidateVisual();
        Motion.Arrival = Motion.Sweep - s_overlap;
        change();

        // Une fois la page mise en place : ce travail ne fait pas sauter le début du mouvement.
        var current = ++_moves;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            Motion.Arrival = TimeSpan.Zero;
            if (current != _moves)
            {
                return;
            }

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var arrive = new DoubleAnimation(from, 0, Motion.Sweep) { EasingFunction = ease };
            arrive.Completed += (_, _) =>
            {
                if (current == _moves)
                {
                    Settle();
                }
            };
            _leaving.BeginAnimation(property, new DoubleAnimation(0, -from, Motion.Sweep) { EasingFunction = ease });
            _arriving.BeginAnimation(property, arrive);
        });
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (_picture is { } picture)
        {
            drawingContext.PushTransform(_leaving);
            drawingContext.DrawImage(picture, new Rect(0, 0, picture.Width, picture.Height));
            drawingContext.Pop();
        }
    }

    private void Stop()
    {
        foreach (var shift in new[] { _leaving, _arriving })
        {
            foreach (var property in new[] { TranslateTransform.XProperty, TranslateTransform.YProperty })
            {
                shift.BeginAnimation(property, null);
                shift.SetValue(property, 0.0);
            }
        }
    }

    private void Settle()
    {
        Stop();
        _picture = null;
        Child.RenderTransform = Transform.Identity;
        Child.CacheMode = null;
        InvalidateVisual();
    }
}
