using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;

namespace RedTime.App.Controls;

/// <summary>Image d'une app, ou la première lettre de son nom sur la couleur de son type.</summary>
public sealed class AppIcon : FrameworkElement
{
    public static readonly DependencyProperty ImageProperty = Register<ImageSource?>(nameof(Image), null);
    public static readonly DependencyProperty AppNameProperty = Register(nameof(AppName), string.Empty);
    public static readonly DependencyProperty IsSoftwareProperty = Register(nameof(IsSoftware), false);

    public AppIcon() => RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);

    public ImageSource? Image
    {
        get => (ImageSource?)GetValue(ImageProperty);
        set => SetValue(ImageProperty, value);
    }

    public string AppName
    {
        get => (string)GetValue(AppNameProperty);
        set => SetValue(AppNameProperty, value);
    }

    public bool IsSoftware
    {
        get => (bool)GetValue(IsSoftwareProperty);
        set => SetValue(IsSoftwareProperty, value);
    }

    /// <summary>Ce qui remplace une image manquante.</summary>
    public static string? LetterOf(string name) =>
        name.FirstOrDefault(char.IsLetterOrDigit) is var letter && letter == default ? null : char.ToUpper(letter, CultureInfo.CurrentCulture).ToString();

    // Décoratif : le nom est toujours écrit à côté.
    protected override AutomationPeer? OnCreateAutomationPeer() => null;

    protected override void OnRender(DrawingContext drawingContext)
    {
        var side = Math.Min(ActualWidth, ActualHeight);
        if (side <= 0)
        {
            return;
        }

        var area = new Rect((ActualWidth - side) / 2, (ActualHeight - side) / 2, side, side);
        if (Image is { } image)
        {
            drawingContext.DrawImage(image, area);
            return;
        }

        var radius = side * 0.18;
        drawingContext.DrawRoundedRectangle((Brush)FindResource(IsSoftware ? "Blue" : "Red"), null, area, radius, radius);
        if (LetterOf(AppName) is not { } letter)
        {
            return;
        }

        var text = new FormattedText(
            letter,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface((FontFamily)FindResource("TitleFont"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            side * 0.52,
            (Brush)FindResource("Text"),
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        drawingContext.DrawText(text, new Point(area.X + ((side - text.Width) / 2), area.Y + ((side - text.Height) / 2)));
    }

    private static DependencyProperty Register<T>(string name, T value) => DependencyProperty.Register(
        name, typeof(T), typeof(AppIcon), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));
}
