using RedTime.Core.Apps;
using RedTime.Core.Tracking;

namespace RedTime.Tests.Tracking;

/// <summary>Liste de processus simulée. Compte les examens, pour vérifier qu'ils restent rares.</summary>
internal sealed class FakeProcesses : IProcessSource
{
    private readonly Dictionary<uint, Process> _processes = [];

    public int OpenCalls { get; private set; }

    public int OpenHandles { get; private set; }

    /// <summary>Windows liste encore quelques instants un processus terminé si quelqu'un le garde ouvert.</summary>
    public bool ListExited { get; set; }

    public void Start(uint id, string exe, string? path = null, string? package = null, bool isProtected = false, DateTimeOffset? at = null, uint parent = 1) =>
        _processes[id] = new Process(this, exe, path, package, isProtected, at ?? Simulation.Origin, parent);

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

        public DateTimeOffset? StartedUtc => started;

        public DateTimeOffset? ExitedUtc { get; set; }

        public void Dispose() => owner.OpenHandles--;
    }
}

internal sealed class FakeCatalog : IAppCatalog
{
    private readonly List<(TrackedApp App, IReadOnlyList<AppMatcher> Matchers)> _apps = [];

    public IEnumerable<TrackedApp> Apps => _apps.Select(a => a.App);

    public bool Fails { get; set; }

    public TrackedApp? Find(MatcherType type, string value) => _apps
        .FirstOrDefault(a => a.Matchers.Any(m => m.Type == type && m.Value.Equals(value, StringComparison.OrdinalIgnoreCase)))
        .App;

    public TrackedApp? FindSteam(int steamAppId) => _apps.FirstOrDefault(a => a.App.SteamAppId == steamAppId).App;

    public TrackedApp Add(AppDefinition definition) => Add(definition, AppStatus.Tracked);

    public TrackedApp Add(AppDefinition definition, AppStatus status)
    {
        if (Fails)
        {
            throw new InvalidOperationException("base occupée");
        }

        var app = new TrackedApp(_apps.Count + 1, definition.Kind, definition.Name, status, definition.SteamAppId);
        _apps.Add((app, definition.Matchers));
        return app;
    }
}

internal sealed class FakeSteam : ISteamLibrary
{
    private readonly Dictionary<string, SteamGame> _games = new(StringComparer.OrdinalIgnoreCase);

    public void Install(string path, int appId, string name) => _games[path] = new SteamGame(appId, name);

    public SteamGame? FindByExecutable(string path) => _games.GetValueOrDefault(path);
}
