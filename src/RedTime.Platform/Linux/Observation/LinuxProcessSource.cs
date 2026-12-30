using RedTime.Core.Apps;
using RedTime.Core.Tracking;

namespace RedTime.Platform.Observation;

/// <summary>
/// Processus de l'utilisateur, lus dans <c>/proc</c>. Ceux des autres, et les rouages de Wine et de Steam, ne sont pas
/// montrés au suivi.
/// </summary>
public sealed class LinuxProcessSource(IProcFiles files, WindowList windows, DesktopEntries entries, Func<DateTimeOffset> now) : IProcessSource
{
    // Un script de lancement devient souvent le vrai programme sans changer de numéro. Passé ce délai, c'est fini.
    private static readonly TimeSpan s_settled = TimeSpan.FromMinutes(1);

    // Un cycle est impossible, mais un numéro repris par un autre processus pourrait en donner l'illusion.
    private const int MaxDepth = 32;

    private readonly Dictionary<int, Seen> _seen = [];
    private readonly List<int> _gone = [];
    private int _generation;

    public void List(ProcessVisitor visitor)
    {
        _generation++;
        var sinceBoot = files.SinceBoot;
        foreach (var id in files.Ids())
        {
            if (Look(id, sinceBoot) is not { } seen)
            {
                continue;
            }

            seen.Generation = _generation;
            if (seen.Name is { } name)
            {
                visitor((uint)id, (uint)seen.ParentId, name);
            }
        }

        foreach (var (id, seen) in _seen)
        {
            if (seen.Generation != _generation)
            {
                _gone.Add(id);
            }
        }

        foreach (var id in _gone)
        {
            _seen.Remove(id);
        }

        _gone.Clear();
    }

    public IProcessHandle? Open(uint processId)
    {
        var sinceBoot = files.SinceBoot;
        return Look((int)processId, sinceBoot) is { Name: not null } seen
            ? new LinuxProcess(this, (int)processId, seen, now() - sinceBoot + TimeSpan.FromSeconds((double)seen.StartTicks / ProcStat.TicksPerSecond))
            : null;
    }

    public IReadOnlyList<string> Titles(uint processId)
    {
        List<string>? titles = null;
        foreach (var window in windows.All)
        {
            if (window.IsApp && windows.TitleOf(window) is { Length: > 0 } title && ProcessOf(window) == processId)
            {
                (titles ??= []).Add(title);
            }
        }

        return titles ?? (IReadOnlyList<string>)[];
    }

    public void ListWindows(HashSet<uint> processIds)
    {
        foreach (var window in windows.All)
        {
            if (window.IsApp && ProcessOf(window) is not 0 and var id)
            {
                processIds.Add(id);
            }
        }
    }

    /// <summary>
    /// Processus d'une fenêtre. Un programme enfermé dans un Flatpak annonce parfois le numéro qu'il a à l'intérieur :
    /// il ne correspond à rien dehors, et l'identifiant de l'app sert alors à le retrouver.
    /// </summary>
    public uint ProcessOf(DesktopWindow window)
    {
        if (window.ProcessId > 0 && Look(window.ProcessId, files.SinceBoot) is { Name: { } program })
        {
            return program.StartsWith("gamescope", StringComparison.Ordinal) ? InsideOf(window.ProcessId) : (uint)window.ProcessId;
        }

        if (window.AppId.Length > 0)
        {
            foreach (var (id, seen) in _seen)
            {
                if (seen.Name is { } name
                    && (string.Equals(seen.Unit?.AppId, window.AppId, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(name, window.AppId, StringComparison.OrdinalIgnoreCase)))
                {
                    return (uint)id;
                }
            }
        }

        return 0;
    }

    /// <summary>Gamescope montre un jeu dans sa propre fenêtre : c'est le jeu qui compte.</summary>
    private uint InsideOf(int gamescope)
    {
        var (best, bestStart) = (gamescope, 0L);
        foreach (var (id, seen) in _seen)
        {
            if (seen.Name is { } name && seen.StartTicks > bestStart
                && !Presets.IsNeverTracked(name) && (seen.IsWine || !Presets.IsLaunchHelper(name)) && Descends(seen, gamescope))
            {
                (best, bestStart) = (id, seen.StartTicks);
            }
        }

        return (uint)best;
    }

    private bool Descends(Seen process, int ancestor)
    {
        var parent = process.ParentId;
        for (var depth = 0; depth < MaxDepth && parent > 1; depth++)
        {
            if (parent == ancestor)
            {
                return true;
            }

            parent = _seen.GetValueOrDefault(parent)?.ParentId ?? 0;
        }

        return false;
    }

    /// <summary>Examine un processus, ou reprend ce qu'on sait déjà de lui.</summary>
    private Seen? Look(int id, TimeSpan sinceBoot)
    {
        if (_seen.TryGetValue(id, out var known) && known.IsSettled)
        {
            return known;
        }

        if (ProcStat.Parse(files.Stat(id)) is not { HasEnded: false } stat)
        {
            return null;
        }

        var program = files.Program(id);
        var isSettled = sinceBoot - TimeSpan.FromSeconds((double)stat.StartTicks / ProcStat.TicksPerSecond) > s_settled;
        if (known is not null && known.StartTicks == stat.StartTicks && known.Program == program)
        {
            known.ParentId = stat.ParentId;
            known.IsSettled = isSettled;
            return known;
        }

        var seen = Identify(id, program, stat);
        seen.IsSettled = isSettled;
        seen.Generation = _generation;
        return _seen[id] = seen;
    }

    private Seen Identify(int id, string? program, ProcStat stat)
    {
        var seen = new Seen { Program = program, ParentId = stat.ParentId, StartTicks = stat.StartTicks };
        if (program is null)
        {
            return seen;
        }

        // Le programme a été mis à jour pendant qu'il tourne.
        const string Deleted = " (deleted)";
        var path = program.EndsWith(Deleted, StringComparison.Ordinal) ? program[..^Deleted.Length] : program;
        var name = path[(path.LastIndexOf('/') + 1)..];
        if (WineProgram.IsLoader(name))
        {
            if (WineProgram.Parse(files.CommandLine(id), files.WorkingFolder(id)) is { } windowsProgram)
            {
                (seen.Name, seen.Path, seen.IsWine) = (windowsProgram.Name, windowsProgram.Path, true);
            }

            return seen;
        }

        // L'app de musique REAPER porte le même nom que ce programme de Steam.
        if (name == "reaper" && files.CommandLine(id) is var arguments && arguments.Contains("SteamLaunch"))
        {
            seen.LaunchedAppId = SteamAppIdIn(arguments);
            return seen;
        }

        if (IsPlumbing(path))
        {
            return seen;
        }

        seen.Name = name;
        seen.Unit = UnitName.Parse(files.Cgroup(id));

        // Une AppImage est montée dans un dossier qui change à chaque lancement : ce chemin ne veut rien dire.
        seen.Path = path.StartsWith("/tmp/.mount_", StringComparison.Ordinal) ? null : path;
        return seen;
    }

    // « reaper SteamLaunch AppId=374320 -- … » : l'ancêtre de tout ce que Steam lance pour un jeu.
    private static int? SteamAppIdIn(string[] commandLine)
    {
        const string Key = "AppId=";
        foreach (var argument in commandLine.AsSpan(0, Math.Min(8, commandLine.Length)))
        {
            if (argument.StartsWith(Key, StringComparison.Ordinal))
            {
                return int.TryParse(argument.AsSpan(Key.Length), out var id) && id > 0 ? id : null;
            }
        }

        return null;
    }

    // Proton et les bibliothèques de Steam sont rangés parmi les jeux, sans en être.
    private static bool IsPlumbing(string path) =>
        path.EndsWith("/wineserver", StringComparison.Ordinal)
        || path.Contains("/steamapps/common/Proton", StringComparison.OrdinalIgnoreCase)
        || path.Contains("/steamapps/common/SteamLinuxRuntime", StringComparison.OrdinalIgnoreCase)
        || path.Contains("/compatibilitytools.d/", StringComparison.OrdinalIgnoreCase);

    /// <summary>Le jeu que Steam a lancé, si ce processus en fait partie.</summary>
    private int? SteamAppIdOf(Seen process)
    {
        if (!process.IsWine && Presets.IsLaunchHelper(process.Name!))
        {
            return null;
        }

        var parent = process.ParentId;
        for (var depth = 0; depth < MaxDepth && _seen.TryGetValue(parent, out var ancestor); depth++)
        {
            if (ancestor.LaunchedAppId is { } id)
            {
                return id;
            }

            parent = ancestor.ParentId;
        }

        return null;
    }

    /// <summary>Identité donnée par le système, quand le nom du programme ne suffit pas à reconnaître l'app.</summary>
    private string? AppIdOf(int id, Seen process)
    {
        if (process.IsWine)
        {
            return null;
        }

        if (Presets.IsGenericName(process.Name!))
        {
            if (windows.AppIdOf(id) is { } shown)
            {
                return shown;
            }

            // Java fait tourner Minecraft depuis son lanceur : sans fenêtre, on ne sait pas encore lequel des deux c'est.
            return process.Unit is { } unit
                && !process.Name!.StartsWith("java", StringComparison.Ordinal)
                && (unit.IsSandboxed || entries.FindById(unit.AppId)?.IsTerminal != true)
                    ? unit.AppId
                    : null;
        }

        // Un jeu lancé par un Flatpak comme Lutris n'est pas Lutris : lui seul est installé dans /app ou /usr.
        return process.Unit is { IsSandboxed: true } sandbox
            && (process.Path is null
                || process.Path.StartsWith("/app/", StringComparison.Ordinal)
                || process.Path.StartsWith("/usr/", StringComparison.Ordinal)
                || process.Path.StartsWith("/snap/", StringComparison.Ordinal))
                ? sandbox.AppId
                : null;
    }

    /// <summary>Ce qu'on sait d'un processus. Sans <see cref="Name"/>, il n'est montré à personne.</summary>
    private sealed class Seen
    {
        public string? Program { get; init; }

        public long StartTicks { get; init; }

        public int ParentId { get; set; }

        public string? Name { get; set; }

        public string? Path { get; set; }

        public bool IsWine { get; set; }

        public UnitName? Unit { get; set; }

        /// <summary>Pour <c>reaper</c> : le jeu qu'il surveille.</summary>
        public int? LaunchedAppId { get; set; }

        public bool IsSettled { get; set; }

        public int Generation { get; set; }
    }

    private sealed class LinuxProcess(LinuxProcessSource source, int id, Seen seen, DateTimeOffset startedUtc) : IProcessHandle
    {
        private readonly string? _appId = source.AppIdOf(id, seen);
        private DesktopEntry? _entry;
        private bool _isEntryRead;
        private DateTimeOffset? _exitedUtc;

        public string? Path => seen.Path;

        public string? PackageFamilyName => _appId;

        public int? SteamAppId { get; } = source.SteamAppIdOf(seen);

        public string? Description => Entry?.Name;

        public bool LooksLikeGame => Entry?.IsGame == true || (seen.Path is { } path && GameFolder.LooksLikeGame(path));

        public DateTimeOffset? StartedUtc => startedUtc;

        // Linux ne garde pas l'heure de fin : c'est celle où l'on constate que le processus a disparu.
        public DateTimeOffset? ExitedUtc =>
            _exitedUtc ??= ProcStat.Parse(source.Files.Stat(id)) is { HasEnded: false } stat && stat.StartTicks == seen.StartTicks
                ? null
                : source.Now();

        private DesktopEntry? Entry
        {
            get
            {
                if (!_isEntryRead)
                {
                    _isEntryRead = true;
                    _entry = source.Entries.Find(source.Windows.AppIdOf(id) ?? _appId ?? seen.Unit?.AppId, seen.Name);
                }

                return _entry;
            }
        }

        public void Dispose()
        {
        }
    }

    private IProcFiles Files => files;

    private WindowList Windows => windows;

    private DesktopEntries Entries => entries;

    private DateTimeOffset Now() => now();
}
