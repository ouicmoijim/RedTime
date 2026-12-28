using System.Globalization;
using System.Text;

namespace RedTime.Platform;

/// <summary>
/// Journal d'erreurs local. Le fichier n'est ouvert qu'au moment d'écrire, et sa taille est bornée.
/// </summary>
public sealed class ErrorLog(string directory, string name, long maxBytes = 256 * 1024)
{
    private const int KeptFiles = 3;
    private readonly Lock _gate = new();

    public string FilePath { get; } = Path.Combine(directory, name + ".log");

    /// <summary>N'échoue jamais : un journal impossible à écrire ne doit pas arrêter le suivi.</summary>
    public void Write(string context, Exception? exception = null)
    {
        var entry = new StringBuilder()
            .Append(DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture))
            .Append(' ')
            .AppendLine(context);
        if (exception is not null)
        {
            entry.AppendLine(exception.ToString());
        }

        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(directory);
                RotateIfFull();
                File.AppendAllText(FilePath, entry.ToString());
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private void RotateIfFull()
    {
        var current = new FileInfo(FilePath);
        if (!current.Exists || current.Length < maxBytes)
        {
            return;
        }

        for (var i = KeptFiles - 1; i >= 1; i--)
        {
            var source = i == 1 ? FilePath : Archive(i - 1);
            if (File.Exists(source))
            {
                File.Move(source, Archive(i), overwrite: true);
            }
        }
    }

    private string Archive(int index) => Path.Combine(directory, $"{name}.{index}.log");
}
