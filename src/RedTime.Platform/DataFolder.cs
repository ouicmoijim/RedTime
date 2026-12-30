using System.Globalization;
using RedTime.Platform.Storage;

namespace RedTime.Platform;

/// <summary>Dossier où RedTime garde sa base et ses journaux.</summary>
public sealed class DataFolder
{
    /// <summary>
    /// Remplace le dossier par défaut. Sert à essayer l'installateur, qui lance RedTime sans argument, loin des
    /// vraies données.
    /// </summary>
    public const string PathVariable = "REDTIME_DATA_DIR";

    // Sous Linux, un nom de dossier s'écrit en minuscules, et « A » et « a » sont deux dossiers différents.
    private static readonly string DefaultPath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        OperatingSystem.IsWindows() ? "RedTime" : "redtime");

    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private DataFolder(string path)
    {
        Path = path;
        InstanceId = ComputeInstanceId(path);
    }

    public string Path { get; }

    /// <summary>Celui de l'utilisateur, et non un dossier d'essai choisi avec <c>--data-dir</c>.</summary>
    public bool IsDefault => string.Equals(Path, DefaultPath, PathComparison);

    /// <summary>
    /// Identifie l'instance liée à ce dossier. Une version de développement et la version installée
    /// ont des dossiers différents, donc elles tournent côte à côte sans se gêner.
    /// </summary>
    public string InstanceId { get; }

    public string DatabasePath => System.IO.Path.Combine(Path, "redtime.db");

    /// <summary>Images des apps, copiées pour rester affichées après leur désinstallation.</summary>
    public string IconDirectory => System.IO.Path.Combine(Path, "icons");

    public string LogDirectory => System.IO.Path.Combine(Path, "logs");

    /// <summary>Ouvre le dossier demandé, ou celui par défaut, et le crée au besoin.</summary>
    public static DataFolder Open(string? requested)
    {
        requested ??= Environment.GetEnvironmentVariable(PathVariable);
        var path = string.IsNullOrWhiteSpace(requested)
            ? DefaultPath
            : System.IO.Path.GetFullPath(requested);

        path = System.IO.Path.TrimEndingDirectorySeparator(path);
        CreatePrivate(path);
        return new DataFolder(path);
    }

    /// <summary>
    /// Supprime tout ce que RedTime a écrit ici, et le dossier s'il est alors vide. Un fichier que RedTime n'a
    /// pas créé reste en place : le dossier a pu être choisi par l'utilisateur.
    /// </summary>
    public void Erase()
    {
        // La base d'abord : si un autre programme la tient ouverte, rien d'autre n'est encore supprimé.
        foreach (var suffix in new[] { "", "-wal", "-shm", "-journal", ".restauration" })
        {
            File.Delete(DatabasePath + suffix);
        }

        foreach (var directory in new[] { Backups.FolderOf(DatabasePath), IconDirectory, LogDirectory })
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        if (!Directory.EnumerateFileSystemEntries(Path).Any())
        {
            Directory.Delete(Path);
        }
    }

    // Les heures de chacun ne regardent que lui. Sous Windows, le dossier de l'utilisateur est déjà protégé.
    internal static void CreatePrivate(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path);
        }
        else
        {
            Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    // FNV-1a : stable d'un lancement à l'autre, contrairement à string.GetHashCode.
    private static string ComputeInstanceId(string path)
    {
        var hash = 14695981039346656037UL;
        foreach (var c in OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path)
        {
            hash = (hash ^ c) * 1099511628211UL;
        }

        return hash.ToString("x16", CultureInfo.InvariantCulture);
    }
}
