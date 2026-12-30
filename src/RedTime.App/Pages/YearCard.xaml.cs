using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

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
        Arrange();

        // Hors de l'écran, les listes ne se remplissent qu'une fois les liaisons faites.
        card.Dispatcher.Invoke(Arrange, DispatcherPriority.Loaded);

        var image = new RenderTargetBitmap(
            (int)size.Width * Scale, (int)size.Height * Scale, 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        image.Render(card);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));

        // Le fichier n'est touché qu'une fois l'image prête.
        using var png = new MemoryStream();
        encoder.Save(png);
        File.WriteAllBytes(path, png.ToArray());

        void Arrange()
        {
            card.Measure(size);
            card.Arrange(new Rect(size));
            card.UpdateLayout();
        }
    }
}
