using System.Globalization;

namespace RedTime.Platform;

/// <summary>Dossier où RedTime garde sa base et ses journaux.</summary>
public sealed class DataFolder
{
    private DataFolder(string path)
    {
        Path = path;
        InstanceId = ComputeInstanceId(path);
    }

    public string Path { get; }

    /// <summary>
    /// Identifie l'instance liée à ce dossier. Une version de développement et la version installée
    /// ont des dossiers différents, donc elles tournent côte à côte sans se gêner.
    /// </summary>
    public string InstanceId { get; }

    public string DatabasePath => System.IO.Path.Combine(Path, "redtime.db");

    public string LogDirectory => System.IO.Path.Combine(Path, "logs");

    /// <summary>Ouvre le dossier demandé, ou celui par défaut, et le crée au besoin.</summary>
    public static DataFolder Open(string? requested)
    {
        var path = requested is null
            ? System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RedTime")
            : System.IO.Path.GetFullPath(requested);

        path = System.IO.Path.TrimEndingDirectorySeparator(path);
        Directory.CreateDirectory(path);
        return new DataFolder(path);
    }

    // FNV-1a : stable d'un lancement à l'autre, contrairement à string.GetHashCode.
    private static string ComputeInstanceId(string path)
    {
        var hash = 14695981039346656037UL;
        foreach (var c in path.ToUpperInvariant())
        {
            hash = (hash ^ c) * 1099511628211UL;
        }

        return hash.ToString("x16", CultureInfo.InvariantCulture);
    }
}
