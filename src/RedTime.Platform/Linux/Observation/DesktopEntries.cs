using RedTime.Core;

namespace RedTime.Platform.Observation;

/// <summary>Ce que le fichier <c>.desktop</c> d'une app dit d'elle.</summary>
public sealed record DesktopEntry(string Id, string Name, string? Icon, string? Command, string? WindowClass, IReadOnlyList<string> Categories)
{
    public bool IsGame => Categories.Contains("Game");

    /// <summary>Ce qu'on lance dans un terminal n'est pas le terminal.</summary>
    public bool IsTerminal => Categories.Contains("TerminalEmulator");

    public static DesktopEntry? Parse(string id, IEnumerable<string> lines, bool french)
    {
        string? name = null, local = null, icon = null, command = null, windowClass = null;
        string[] categories = [];
        var isMain = false;
        foreach (var line in lines)
        {
            if (line.StartsWith('['))
            {
                // D'autres sections décrivent des actions, avec les mêmes clés.
                if (isMain)
                {
                    break;
                }

                isMain = line.StartsWith("[Desktop Entry]", StringComparison.Ordinal);
                continue;
            }

            if (!isMain || line.StartsWith('#') || line.IndexOf('=', StringComparison.Ordinal) is var at && at < 0)
            {
                continue;
            }

            var value = line[(at + 1)..].Trim();
            switch (line[..at].TrimEnd())
            {
                case "Name":
                    name = value;
                    break;
                case "Name[fr]" when french:
                    local = value;
                    break;
                case "Icon":
                    icon = value;
                    break;
                case "Exec":
                    command = ProgramOf(value);
                    break;
                case "StartupWMClass":
                    windowClass = value;
                    break;
                case "Categories":
                    categories = value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    break;
            }
        }

        return (local ?? name) is { Length: > 0 } shown ? new DesktopEntry(id, shown, icon, command, windowClass, categories) : null;
    }

    /// <summary>« env A=1 "/usr/bin/app" %U » donne « app ».</summary>
    private static string? ProgramOf(string command)
    {
        foreach (var word in command.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var program = word.Trim('"');
            if (program is not "env" && !program.Contains('=', StringComparison.Ordinal))
            {
                return program[(program.LastIndexOf('/') + 1)..];
            }
        }

        return null;
    }
}

/// <summary>
/// Apps installées. Rien n'est gardé en mémoire : les fichiers ne sont lus que la première fois qu'une app inconnue
/// montre une fenêtre.
/// </summary>
/// <param name="folders">Du plus au moins prioritaire. Ceux du système par défaut.</param>
public sealed class DesktopEntries(IReadOnlyList<string>? folders = null)
{
    private readonly IReadOnlyList<string> _folders = folders ?? DefaultFolders();

    /// <param name="appId">Identifiant donné par la fenêtre ou par le bureau.</param>
    /// <param name="program">Nom du programme, si l'identifiant ne donne rien.</param>
    public DesktopEntry? Find(string? appId, string? program)
    {
        if (appId is not null && FindById(appId) is { } exact)
        {
            return exact;
        }

        DesktopEntry? byProgram = null;
        foreach (var file in Files("*.desktop"))
        {
            if (Read(file) is not { } entry)
            {
                continue;
            }

            if (appId is not null
                && (Same(entry.WindowClass, appId) || Same(entry.Id, appId)))
            {
                return entry;
            }

            if (program is not null && Same(entry.Command, program))
            {
                byProgram ??= entry;
            }
        }

        return byProgram;
    }

    public DesktopEntry? FindById(string appId) =>
        appId.Contains('/', StringComparison.Ordinal) ? null : Files($"{appId}.desktop").Select(Read).FirstOrDefault(e => e is not null);

    private static bool Same(string? a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static DesktopEntry? Read(string file)
    {
        try
        {
            return DesktopEntry.Parse(Path.GetFileNameWithoutExtension(file), File.ReadLines(file), Language.IsFrench);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Dossiers de données du bureau, du plus au moins prioritaire.</summary>
    public static IReadOnlyList<string> DataFolders()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var data = Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } own ? own : Path.Combine(home, ".local/share");
        var shared = Environment.GetEnvironmentVariable("XDG_DATA_DIRS") is { Length: > 0 } dirs ? dirs : "/usr/local/share:/usr/share";
        return
        [
            .. shared.Split(':', StringSplitOptions.RemoveEmptyEntries)
                .Prepend(data)
                .Append(Path.Combine(data, "flatpak/exports/share"))
                .Append("/var/lib/flatpak/exports/share")
                .Distinct(),
        ];
    }

    private static List<string> DefaultFolders() =>
        [.. DataFolders().Select(folder => Path.Combine(folder, "applications")).Append("/var/lib/snapd/desktop/applications").Distinct()];

    private IEnumerable<string> Files(string pattern) =>
        _folders.Where(Directory.Exists).SelectMany(folder => Directory.EnumerateFiles(folder, pattern));
}
