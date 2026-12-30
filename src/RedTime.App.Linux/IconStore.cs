using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using RedTime.Platform.Storage;

namespace RedTime.App;

/// <summary>
/// Image de chaque app : celle choisie par l'utilisateur, sinon celle de son lanceur. Une copie reste dans le
/// dossier de données, pour qu'un jeu désinstallé garde son image.
/// </summary>
public sealed class IconStore(string folder, AppEditor apps)
{
    private const int CustomSize = 128;

    private readonly Dictionary<long, (string Source, Bitmap? Image)> _images = [];
    private readonly Lazy<Platform.Observation.IconFiles> _files = new(() => new Platform.Observation.IconFiles());
    private IReadOnlyDictionary<long, (string? IconFile, string? ExePath)>? _sources;
    private Task _queue = Task.CompletedTask;
    private int _pending;

    /// <summary>Des images demandées sont prêtes.</summary>
    public event Action? Loaded;

    private IReadOnlyDictionary<long, (string? IconFile, string? ExePath)> Sources => _sources ??= apps.IconSources();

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
        var package = source.IconFile is null ? apps.PackageOf(appId) : null;
        _queue = _queue.ContinueWith(
            _ =>
            {
                var image = source.IconFile is { } file
                    ? Read(Path.Combine(folder, Path.GetFileName(file)))
                    : FromProgram(appId, source.ExePath!, package);
                Dispatcher.UIThread.Post(() => Finish(appId, wanted, image), DispatcherPriority.Background);
            },
            TaskScheduler.Default);
        return known.Image;
    }

    /// <returns>Faux si le fichier n'est pas une image lisible.</returns>
    public bool SetCustom(long appId, string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            using var image = new Bitmap(file);
            var (width, height) = (image.PixelSize.Width, image.PixelSize.Height);
            var side = Math.Min(width, height);
            var size = Math.Min(CustomSize, side);
            using var square = new RenderTargetBitmap(new PixelSize(size, size));
            using (var drawing = square.CreateDrawingContext())
            {
                drawing.DrawImage(image, new Rect((width - side) / 2, (height - side) / 2, side, side), new Rect(0, 0, size, size));
            }

            Directory.CreateDirectory(folder);
            var name = $"{appId}-custom.png";
            square.Save(Path.Combine(folder, name), PngBitmapEncoderOptions.Default);
            apps.SetIcon(appId, name);
            Forget(appId);
            return true;
        }
        catch (Exception e) when (e is IOException or NotSupportedException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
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
            File.Delete(Path.Combine(folder, $"{appId}-custom.png"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // L'image n'est plus utilisée : la garder ne gêne pas.
        }
    }

    private void Forget(long appId)
    {
        _images.Remove(appId);
        Refresh();
    }

    private void Finish(long appId, string source, Bitmap? image)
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

    private Bitmap? FromProgram(long appId, string program, string? package)
    {
        var copy = Path.Combine(folder, $"{appId}.png");
        try
        {
            if (_files.Value.Find(program, package) is { } file && (!File.Exists(copy) || File.GetLastWriteTimeUtc(copy) < File.GetLastWriteTimeUtc(file)))
            {
                Directory.CreateDirectory(folder);
                File.Copy(file, copy, overwrite: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Une image manquante est remplacée par la première lettre du nom.
        }

        return Read(copy);
    }

    private static Bitmap? Read(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return new Bitmap(path);
        }
        catch (Exception e) when (e is IOException or NotSupportedException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}
