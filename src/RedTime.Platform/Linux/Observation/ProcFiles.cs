using System.IO.Enumeration;
using System.Runtime.InteropServices;
using System.Text;

namespace RedTime.Platform.Observation;

/// <summary>Ce que RedTime lit dans <c>/proc</c>. Les tests le remplacent par de faux processus.</summary>
public interface IProcFiles
{
    IEnumerable<int> Ids();

    /// <returns>Le programme, ou <c>null</c> pour un processus du système ou d'un autre utilisateur.</returns>
    string? Program(int processId);

    /// <summary>Dossier de travail.</summary>
    string? WorkingFolder(int processId);

    /// <returns><c>null</c> si le processus n'existe plus.</returns>
    string? Stat(int processId);

    string? Cgroup(int processId);

    /// <summary>
    /// Ligne de commande. Elle peut contenir un mot de passe : la demander seulement quand il le faut, et n'en rien
    /// garder d'autre que ce qu'on y cherche.
    /// </summary>
    string[] CommandLine(int processId);

    /// <summary>Temps écoulé depuis le démarrage de l'ordinateur, veille comprise.</summary>
    TimeSpan SinceBoot { get; }
}

/// <summary>Le vrai <c>/proc</c>. N'ouvre jamais <c>environ</c> ni <c>mem</c>.</summary>
public sealed unsafe partial class ProcFiles : IProcFiles
{
    private const int BootTime = 7;

    private static readonly EnumerationOptions s_folders = new() { AttributesToSkip = 0, IgnoreInaccessible = true };

    public TimeSpan SinceBoot
    {
        get
        {
            Timespec now;
            return ClockGetTime(BootTime, &now) == 0
                ? TimeSpan.FromSeconds(now.Seconds) + TimeSpan.FromMicroseconds(now.Nanoseconds / 1000)
                : TimeSpan.FromMilliseconds(Environment.TickCount64);
        }
    }

    // Aucun texte n'est créé pour les centaines d'entrées : seulement leur numéro.
    public IEnumerable<int> Ids() => new FileSystemEnumerable<int>("/proc", (ref FileSystemEntry e) => Number(e.FileName), s_folders)
    {
        ShouldIncludePredicate = (ref FileSystemEntry e) => Number(e.FileName) > 0,
    };

    public string? Program(int processId) => Target($"/proc/{processId}/exe\0");

    public string? WorkingFolder(int processId) => Target($"/proc/{processId}/cwd\0");

    private static string? Target(string link)
    {
        Span<byte> buffer = stackalloc byte[4096];
        fixed (byte* path = Encoding.UTF8.GetBytes(link))
        fixed (byte* target = buffer)
        {
            var length = ReadLink(path, target, buffer.Length);
            return length > 0 ? Encoding.UTF8.GetString(buffer[..(int)length]) : null;
        }
    }

    public string? Stat(int processId) => Read(processId, "stat");

    public string? Cgroup(int processId) => Read(processId, "cgroup");

    public string[] CommandLine(int processId) => Read(processId, "cmdline")?.Split('\0', StringSplitOptions.RemoveEmptyEntries) ?? [];

    private static int Number(ReadOnlySpan<char> name) =>
        int.TryParse(name, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id) ? id : 0;

    // Ces fichiers annoncent une taille nulle : lire jusqu'à remplir le tampon, ou jusqu'à la fin.
    private static string? Read(int processId, string name)
    {
        try
        {
            using var file = File.OpenHandle($"/proc/{processId}/{name}");
            Span<byte> buffer = stackalloc byte[8192];
            var length = 0;
            while (length < buffer.Length && RandomAccess.Read(file, buffer[length..], length) is > 0 and var read)
            {
                length += read;
            }

            return Encoding.UTF8.GetString(buffer[..length]);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    [LibraryImport("libc", EntryPoint = "readlink")]
    private static partial nint ReadLink(byte* path, byte* target, nint size);

    [LibraryImport("libc", EntryPoint = "clock_gettime")]
    private static partial int ClockGetTime(int clock, Timespec* time);

    [StructLayout(LayoutKind.Sequential)]
    private struct Timespec
    {
        public nint Seconds;
        public nint Nanoseconds;
    }
}

/// <summary>Le peu qui nous intéresse dans <c>/proc/&lt;pid&gt;/stat</c>.</summary>
/// <param name="StartTicks">Heure de début, en centièmes de seconde depuis le démarrage de l'ordinateur.</param>
internal readonly record struct ProcStat(int ParentId, long StartTicks, bool HasEnded)
{
    /// <summary>Linux compte toujours en centièmes de seconde pour les programmes, quel que soit son propre réglage.</summary>
    public const int TicksPerSecond = 100;

    /// <summary><c>1234 (nom (du) programme) S 1 …</c> : le nom peut contenir des espaces et des parenthèses.</summary>
    public static ProcStat? Parse(string? text)
    {
        if (text is null || text.LastIndexOf(')') is var end && end < 0)
        {
            return null;
        }

        var fields = text[(end + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return fields.Length > 19 && int.TryParse(fields[1], out var parent) && long.TryParse(fields[19], out var start)
            ? new ProcStat(parent, start, fields[0] is "Z" or "X")
            : null;
    }
}
