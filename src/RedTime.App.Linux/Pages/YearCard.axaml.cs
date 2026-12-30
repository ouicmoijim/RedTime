using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace RedTime.App.Pages;

public partial class YearCard : UserControl
{
    // Deux points par point : l'image reste nette sur un téléphone.
    private const int Scale = 2;

    public YearCard() => InitializeComponent();

    /// <summary>Dessine le bilan et l'enregistre en PNG de 1200 sur 1500 points.</summary>
    public static void Save(YearPage year, string path)
    {
        var card = new YearCard { DataContext = year };
        var size = new Size(card.Width, card.Height);

        // Posée dans une fenêtre jamais montrée, pour avoir le thème et les polices.
        var frame = new Window { Content = card, SizeToContent = SizeToContent.WidthAndHeight };
        frame.Measure(size);
        frame.Arrange(new Rect(size));
        Dispatcher.UIThread.RunJobs(DispatcherPriority.Loaded);
        card.Measure(size);
        card.Arrange(new Rect(size));

        using var image = new RenderTargetBitmap(new PixelSize((int)size.Width * Scale, (int)size.Height * Scale), new Vector(96 * Scale, 96 * Scale));
        image.Render(card);

        // Le fichier n'est touché qu'une fois l'image prête.
        using var png = new MemoryStream();
        image.Save(png, PngBitmapEncoderOptions.Default);
        File.WriteAllBytes(path, png.ToArray());
    }
}
