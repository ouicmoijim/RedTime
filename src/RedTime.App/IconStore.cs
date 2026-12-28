using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using RedTime.Platform.Storage;

namespace RedTime.App;

/// <summary>
/// Image de chaque app : celle choisie par l'utilisateur, sinon l'icône de son programme. Une copie reste
/// dans le dossier de données, pour qu'un jeu désinstallé garde son image.
/// </summary>
public sealed partial class IconStore(string dataFolder, AppEditor apps)
{
    private const int Size = 64;
    private const int CustomSize = 128;

    private readonly string _folder = Path.Combine(dataFolder, "icons");
    private readonly Dictionary<long, (string Source, ImageSource? Image)> _images = [];
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private IReadOnlyDictionary<long, (string? IconFile, string? ExePath)>? _sources;
    private Task _queue = Task.CompletedTask;
    private int _pending;

    /// <summary>Des images demandées sont prêtes.</summary>
    public event Action? Loaded;

    /// <summary>Relit où sont les programmes. Les images déjà lues restent.</summary>
    public void Refresh() => _sources = null;

    public bool HasCustom(long appId) => Sources.TryGetValue(appId, out var source) && source.IconFile is not null;

    /// <returns><c>null</c> si l'app n'a pas d'image, ou si elle n'est pas encore prête.</returns>
    public ImageSource? Get(long appId)
    {
        if (!Sources.TryGetValue(appId, out var source) || (source.IconFile ?? source.ExePath) is not { } wanted)
        {
            return null;
        }

        if (_images.TryGetValue(appId, out var known) && known.Source == wanted)
        {
            return known.Image;
        }

        // L'ancienne image reste à l'écran pendant la lecture de la nouvelle.
        _images[appId] = (wanted, known.Image);
        _pending++;
        _queue = _queue.ContinueWith(
            _ =>
            {
                var image = source.IconFile is { } file
                    ? Read(Path.Combine(_folder, Path.GetFileName(file)))
                    : FromProgram(appId, source.ExePath!);
                _dispatcher.BeginInvoke(DispatcherPriority.Background, () => Finish(appId, wanted, image));
            },
            TaskScheduler.Default);
        return known.Image;
    }

    /// <returns>Faux si le fichier n'est pas une image lisible.</returns>
    public bool SetCustom(long appId, string path)
    {
        try
        {
            var frame = BitmapFrame.Create(new Uri(path), BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            var side = Math.Min(frame.PixelWidth, frame.PixelHeight);
            var square = new CroppedBitmap(
                frame, new Int32Rect((frame.PixelWidth - side) / 2, (frame.PixelHeight - side) / 2, side, side));
            var scale = Math.Min(1, (double)CustomSize / side);
            var name = $"{appId}-custom.png";
            Write(new TransformedBitmap(square, new ScaleTransform(scale, scale)), Path.Combine(_folder, name));
            apps.SetIcon(appId, name);
            Forget(appId);
            return true;
        }
        catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException or COMException
            or UnauthorizedAccessException or ArgumentException or OverflowException)
        {
            return false;
        }
    }

    public void ResetCustom(long appId)
    {
        apps.SetIcon(appId, null);
        Forget(appId);
        try
        {
            File.Delete(Path.Combine(_folder, $"{appId}-custom.png"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // L'image n'est plus utilisée : la garder ne gêne pas.
        }
    }

    private IReadOnlyDictionary<long, (string? IconFile, string? ExePath)> Sources => _sources ??= apps.IconSources();

    private void Forget(long appId)
    {
        _images.Remove(appId);
        Refresh();
    }

    private void Finish(long appId, string source, ImageSource? image)
    {
        if (_images.TryGetValue(appId, out var current) && current.Source == source)
        {
            _images[appId] = (source, image);
        }

        if (--_pending == 0)
        {
            Loaded?.Invoke();
        }
    }

    private BitmapSource? FromProgram(long appId, string program)
    {
        var copy = Path.Combine(_folder, $"{appId}.png");
        try
        {
            if (!File.Exists(program) || (File.Exists(copy) && File.GetLastWriteTimeUtc(copy) >= File.GetLastWriteTimeUtc(program)))
            {
                return Read(copy);
            }

            if (Extract(program) is { } icon)
            {
                Write(icon, copy);
                return icon;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or COMException)
        {
            // Une image manquante est remplacée par la première lettre du nom.
        }

        return Read(copy);
    }

    private static BitmapImage? Read(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException or COMException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void Write(BitmapSource image, string path)
    {
        Directory.CreateDirectory(_folder);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private static BitmapSource? Extract(string program)
    {
        if (PrivateExtractIcons(program, 0, Size, Size, out var icon, out _, 1, 0) is 0 or uint.MaxValue || icon == 0)
        {
            return null;
        }

        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        finally
        {
            DestroyIcon(icon);
        }
    }

    // Lit les ressources du fichier, sans lancer le programme.
    [LibraryImport("user32.dll", EntryPoint = "PrivateExtractIconsW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint PrivateExtractIcons(
        string file, int index, int width, int height, out nint icon, out uint iconId, uint count, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint icon);
}
