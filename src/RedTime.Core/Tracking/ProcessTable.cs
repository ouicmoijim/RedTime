using RedTime.Core.Apps;

namespace RedTime.Core.Tracking;

/// <summary>Reçoit un processus de la liste de Windows. Le nom n'est valide que pendant l'appel.</summary>
public delegate void ProcessVisitor(uint processId, uint parentId, ReadOnlySpan<char> exeName);

public interface IProcessSource
{
    void List(ProcessVisitor visitor);

    /// <returns><c>null</c> si Windows refuse l'accès, par exemple pour un jeu protégé.</returns>
    IProcessHandle? Open(uint processId);
}

/// <summary>
/// Accès en lecture à un processus. Tant qu'il est ouvert, Windows ne réutilise pas le numéro du
/// processus et garde son heure de fin exacte.
/// </summary>
public interface IProcessHandle : IDisposable
{
    string? Path { get; }

    string? PackageFamilyName { get; }

    DateTimeOffset? StartedUtc { get; }

    /// <summary><c>null</c> tant que le processus tourne.</summary>
    DateTimeOffset? ExitedUtc { get; }
}

/// <summary>Une app ouverte. <paramref name="StartedUtc"/> est l'heure de son plus ancien processus.</summary>
public sealed record RunningApp(TrackedApp App, DateTimeOffset? StartedUtc);

/// <summary>
/// Suit les processus d'un relevé à l'autre. Chaque processus n'est examiné qu'à son apparition,
/// et seuls ceux des apps suivies restent ouverts.
/// </summary>
public sealed class ProcessTable : IDisposable
{
    private readonly IProcessSource _source;
    private readonly AppResolver _resolver;
    private readonly ProcessVisitor _visit;
    private readonly Dictionary<uint, Entry> _entries = [];
    private readonly List<uint> _gone = [];
    private readonly Dictionary<long, RunningApp> _running = [];
    private readonly Dictionary<long, DateTimeOffset?> _exits = [];
    private int _generation;
    private Exception? _failure;

    public ProcessTable(IProcessSource source, AppResolver resolver)
    {
        _source = source;
        _resolver = resolver;
        _visit = Visit;
    }

    /// <summary>Apps suivies actuellement ouvertes.</summary>
    public IReadOnlyDictionary<long, RunningApp> Running => _running;

    /// <summary>Apps fermées depuis le relevé précédent, avec l'heure exacte si Windows la donne.</summary>
    public IReadOnlyDictionary<long, DateTimeOffset?> Exits => _exits;

    public bool Contains(uint processId) => _entries.ContainsKey(processId);

    public TrackedApp? AppOf(uint processId) => _entries.GetValueOrDefault(processId)?.App;

    /// <summary>Relit toute la liste des processus.</summary>
    public void Scan()
    {
        _generation++;
        _failure = null;
        _source.List(_visit);
        Settle(scanned: true);

        if (_failure is not null)
        {
            // Le processus en cause sera réexaminé au prochain relevé.
            throw new InvalidOperationException("Un processus n'a pas pu être identifié.", _failure);
        }
    }

    /// <summary>Vérifie seulement si les apps suivies sont encore ouvertes. Presque gratuit.</summary>
    public void Refresh() => Settle(scanned: false);

    public void Dispose()
    {
        foreach (var entry in _entries.Values)
        {
            entry.Handle?.Dispose();
        }

        _entries.Clear();
    }

    private void Visit(uint processId, uint parentId, ReadOnlySpan<char> exeName)
    {
        if (_entries.TryGetValue(processId, out var known))
        {
            if (known.ParentId == parentId && exeName.SequenceEqual(known.ExeName))
            {
                known.Generation = _generation;
                return;
            }

            // Même numéro, autre programme : l'ancien s'est terminé entre deux relevés.
            Remove(processId, known);
        }

        try
        {
            _entries[processId] = Examine(processId, parentId, exeName.ToString());
        }
        catch (Exception e)
        {
            _failure = e;
        }
    }

    private Entry Examine(uint processId, uint parentId, string exeName)
    {
        var handle = _source.Open(processId);
        try
        {
            var app = _resolver.Resolve(new ProcessDetails(exeName, handle?.Path, handle?.PackageFamilyName));
            var entry = new Entry(parentId, exeName, app, handle?.StartedUtc) { Generation = _generation };
            if (app is not null)
            {
                entry.Handle = handle;
                handle = null;
            }

            return entry;
        }
        finally
        {
            handle?.Dispose();
        }
    }

    private void Settle(bool scanned)
    {
        foreach (var (processId, entry) in _entries)
        {
            var missing = scanned && entry.Generation != _generation;

            // Windows peut encore lister un processus terminé tant que nous le gardons ouvert.
            if (missing || entry.Handle?.ExitedUtc is not null)
            {
                _gone.Add(processId);
            }
        }

        foreach (var processId in _gone)
        {
            Remove(processId, _entries[processId]);
        }

        _gone.Clear();

        _running.Clear();
        foreach (var entry in _entries.Values)
        {
            if (entry.App is not { } app)
            {
                continue;
            }

            if (!_running.TryGetValue(app.Id, out var running) || entry.StartedUtc < running.StartedUtc)
            {
                _running[app.Id] = new RunningApp(app, entry.StartedUtc);
            }
        }
    }

    private void Remove(uint processId, Entry entry)
    {
        _entries.Remove(processId);
        if (entry.App is { } app)
        {
            // Plusieurs processus : l'app se ferme avec le dernier.
            var exited = entry.Handle?.ExitedUtc;
            if (!_exits.TryGetValue(app.Id, out var previous) || previous is null || exited > previous)
            {
                _exits[app.Id] = exited;
            }
        }

        entry.Handle?.Dispose();
    }

    /// <summary>À appeler une fois les fermetures prises en compte.</summary>
    public void ClearExits() => _exits.Clear();

    private sealed class Entry(uint parentId, string exeName, TrackedApp? app, DateTimeOffset? startedUtc)
    {
        public uint ParentId => parentId;

        public string ExeName => exeName;

        public TrackedApp? App => app;

        public DateTimeOffset? StartedUtc => startedUtc;

        public IProcessHandle? Handle { get; set; }

        public int Generation { get; set; }
    }
}
