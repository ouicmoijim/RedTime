using RedTime.Core.Apps;
using RedTime.Core.Tracking;

namespace RedTime.Tests.Tracking;

/// <summary>Liste de processus simulée. Compte les examens, pour vérifier qu'ils restent rares.</summary>
internal sealed class FakeProcesses : IProcessSource
{
    private readonly Dictionary<uint, Process> _processes = [];

    public int OpenCalls { get; private set; }

    public int OpenHandles { get; private set; }

    public Dictionary<string, string> Descriptions { get; } = [];

    /// <summary>Windows liste encore quelques instants un processus terminé si quelqu'un le garde ouvert.</summary>
    public bool ListExited { get; set; }

    public void Start(uint id, string exe, string? path = null, string? package = null, bool isProtected = false, DateTimeOffset? at = null, uint parent = 1) =>
        _processes[id] = new Process(this, exe, path, package, isProtected, at ?? Simulation.Origin, parent);

    /// <summary>Titres des fenêtres visibles d'un processus.</summary>
    public Dictionary<uint, string[]> Windows { get; } = [];

    public IReadOnlyList<string> Titles(uint processId) => Windows.GetValueOrDefault(processId) ?? [];

    public void ListWindows(HashSet<uint> processIds) =>
        processIds.UnionWith(Windows.Where(w => w.Value.Length > 0 && _processes[w.Key].ExitedUtc is null).Select(w => w.Key));

    /// <summary>Programmes posés à côté de fichiers de jeu.</summary>
    public HashSet<string> Games { get; } = [];

    public void Kill(uint id, DateTimeOffset? at = null) => _processes[id].ExitedUtc = at ?? Simulation.Origin.AddMinutes(1);

    public void List(ProcessVisitor visitor)
    {
        foreach (var (id, process) in _processes)
        {
            if (process.ExitedUtc is null || ListExited)
            {
                visitor(id, process.Parent, process.Exe);
            }
        }
    }

    public IProcessHandle? Open(uint processId)
    {
        OpenCalls++;
        var process = _processes[processId];
        if (process.IsProtected)
        {
            return null;
        }

        OpenHandles++;
        return process;
    }

    private sealed class Process(FakeProcesses owner, string exe, string? path, string? package, bool isProtected, DateTimeOffset started, uint parent) : IProcessHandle
    {
        public string Exe => exe;

        public uint Parent => parent;

        public bool IsProtected => isProtected;

        public string? Path => path;

        public string? PackageFamilyName => package;

        public string? Description => owner.Descriptions.GetValueOrDefault(exe);

        public bool LooksLikeGame => owner.Games.Contains(exe);

        public DateTimeOffset? StartedUtc => started;

        public DateTimeOffset? ExitedUtc { get; set; }

        public void Dispose() => owner.OpenHandles--;
    }
}

internal sealed class FakeCatalog : IAppCatalog
{
    private readonly List<(TrackedApp App, AppDefinition Definition)> _apps = [];

    public IEnumerable<TrackedApp> Apps => _apps.Select(a => a.App);

    public IReadOnlyList<AppMatcher> MatchersOf(TrackedApp app) => _apps.Single(a => a.App.Id == app.Id).Definition.Matchers;

    /// <summary>L'utilisateur change une app.</summary>
    public void Change(TrackedApp app) =>
        _apps[_apps.FindIndex(a => a.App.Id == app.Id)] = (app, _apps.Single(a => a.App.Id == app.Id).Definition);

    public TrackedApp FindOrAddGame(string name) =>
        Apps.FirstOrDefault(a => a.Kind == AppKind.Game && a.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? Add(new AppDefinition(AppKind.Game, name, null, []));

    public IReadOnlyList<string> TitlePatterns(long emulatorId) =>
        _apps.Single(a => a.App.Id == emulatorId).Definition.TitlePatterns;

    public Dictionary<long, string> Paths { get; } = [];

    public void NotePath(long appId, string path) => Paths.Add(appId, path);

    public bool Fails { get; set; }

    public TrackedApp? Find(MatcherType type, string value) => _apps
        .FirstOrDefault(a => a.Definition.Matchers.Any(m => m.Type == type && m.Value.Equals(value, StringComparison.OrdinalIgnoreCase)))
        .App;

    public TrackedApp? FindSteam(int steamAppId) => _apps.FirstOrDefault(a => a.App.SteamAppId == steamAppId).App;

    public TrackedApp Add(AppDefinition definition)
    {
        if (Fails)
        {
            throw new InvalidOperationException("base occupée");
        }

        var app = new TrackedApp(_apps.Count + 1, definition.Kind, definition.Name, AppStatus.Tracked, definition.SteamAppId);
        _apps.Add((app, definition));
        return app;
    }
}

internal sealed class FakeSteam : ISteamLibrary
{
    private readonly Dictionary<string, SteamGame> _games = new(StringComparer.OrdinalIgnoreCase);

    public void Install(string path, int appId, string name) => _games[path] = new SteamGame(appId, name);

    public SteamGame? FindByExecutable(string path) => _games.GetValueOrDefault(path);
}
