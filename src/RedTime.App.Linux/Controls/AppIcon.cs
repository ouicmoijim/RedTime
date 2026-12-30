using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace RedTime.App.Controls;

/// <summary>Image d'une app, ou la première lettre de son nom sur la couleur de son type.</summary>
public sealed class AppIcon : Control
{
    public static readonly StyledProperty<IImage?> ImageProperty = AvaloniaProperty.Register<AppIcon, IImage?>(nameof(Image));
    public static readonly StyledProperty<string> AppNameProperty = AvaloniaProperty.Register<AppIcon, string>(nameof(AppName), string.Empty);
    public static readonly StyledProperty<bool> IsSoftwareProperty = AvaloniaProperty.Register<AppIcon, bool>(nameof(IsSoftware));

    static AppIcon() => AffectsRender<AppIcon>(ImageProperty, AppNameProperty, IsSoftwareProperty);

    public AppIcon() => RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);

    public IImage? Image
    {
        get => GetValue(ImageProperty);
        set => SetValue(ImageProperty, value);
    }

    public string AppName
    {
        get => GetValue(AppNameProperty);
        set => SetValue(AppNameProperty, value);
    }

    public bool IsSoftware
    {
        get => GetValue(IsSoftwareProperty);
        set => SetValue(IsSoftwareProperty, value);
    }

    /// <summary>Ce qui remplace une image manquante.</summary>
    public static string? LetterOf(string name) =>
        name.FirstOrDefault(char.IsLetterOrDigit) is var letter && letter == default ? null : char.ToUpper(letter, CultureInfo.CurrentCulture).ToString();

    public override void Render(DrawingContext context)
    {
        var side = Math.Min(Bounds.Width, Bounds.Height);
        if (side <= 0)
        {
            // Une liste peut lui refuser toute place. Avalonia n'accepte pas un texte de taille nulle.
            return;
        }

        var area = new Rect((Bounds.Width - side) / 2, (Bounds.Height - side) / 2, side, side);
        if (Image is { } image)
        {
            context.DrawImage(image, area);
            return;
        }

        var radius = side * 0.18;
        context.DrawRectangle(Look.Brush(IsSoftware ? "Blue" : "Red"), null, area, radius, radius);
        if (LetterOf(AppName) is { } letter)
        {
            var text = new FormattedText(
                letter, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Look.Font(bold: true), side * 0.52, Look.Brush("Text"));
            context.DrawText(text, new Point(area.X + ((side - text.Width) / 2), area.Y + ((side - text.Height) / 2)));
        }
    }
}
