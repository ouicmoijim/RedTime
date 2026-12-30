using RedTime.Core.Apps;

namespace RedTime.Core.Tracking;

/// <summary>Reçoit un processus de la liste du système. Le nom n'est valide que pendant l'appel.</summary>
public delegate void ProcessVisitor(uint processId, uint parentId, ReadOnlySpan<char> exeName);

public interface IProcessSource
{
    void List(ProcessVisitor visitor);

    /// <returns><c>null</c> si le système refuse l'accès, par exemple pour un jeu protégé.</returns>
    IProcessHandle? Open(uint processId);

    /// <summary>Titres des fenêtres visibles. Demandé seulement pour les émulateurs, et jamais enregistré.</summary>
    IReadOnlyList<string> Titles(uint processId);

    /// <summary>
    /// Ajoute les processus qui ont une vraie fenêtre, comme celles de la barre des tâches. Une fenêtre
    /// réduite ou sur un autre bureau en est une; le bureau de Windows et les menus n'en sont pas.
    /// </summary>
    void ListWindows(HashSet<uint> processIds);
}

/// <summary>
/// Accès en lecture à un processus, qui ne le confond jamais avec un autre du même numéro. Windows garde en plus
/// son heure de fin exacte.
/// </summary>
public interface IProcessHandle : IDisposable
{
    string? Path { get; }

    /// <inheritdoc cref="ProcessDetails" path="/param[@name='PackageFamilyName']"/>
    string? PackageFamilyName { get; }

    /// <inheritdoc cref="ProcessDetails.SteamAppId"/>
    int? SteamAppId => null;

    /// <summary>Nom lisible écrit dans le programme, s'il y en a un.</summary>
    string? Description { get; }

    /// <summary>Les fichiers posés à côté du programme sont ceux d'un jeu.</summary>
    bool LooksLikeGame { get; }

    DateTimeOffset? StartedUtc { get; }

    /// <summary><c>null</c> tant que le processus tourne.</summary>
    DateTimeOffset? ExitedUtc { get; }
}

/// <summary>
/// Une app ouverte. <paramref name="StartedUtc"/> est l'heure de son plus ancien processus, et
/// <paramref name="HostId"/> l'émulateur où tourne le jeu.
/// </summary>
public sealed record RunningApp(TrackedApp App, DateTimeOffset? StartedUtc, long? HostId = null);

/// <summary>
/// Suit les processus d'un relevé à l'autre. Chaque processus n'est examiné qu'à son apparition,
/// et seuls ceux des apps suivies restent ouverts. Un émulateur est remplacé par le jeu qu'il montre.
/// </summary>
public sealed class ProcessTable : IDisposable
{
    private readonly IProcessSource _source;
    private readonly IAppCatalog _catalog;
    private readonly AppResolver _resolver;
    private readonly ProcessVisitor _visit;
    private readonly Dictionary<uint, Entry> _entries = [];
    private readonly HashSet<uint> _windowed = [];
    private readonly List<uint> _gone = [];
    private readonly Dictionary<long, RunningApp> _running = [];
    private readonly Dictionary<long, DateTimeOffset?> _exits = [];
    private int _generation;
    private Exception? _failure;

    public ProcessTable(IProcessSource source, IAppCatalog catalog, AppResolver resolver)
    {
        _source = source;
        _catalog = catalog;
        _resolver = resolver;
        _visit = Visit;
    }

    /// <summary>Apps suivies actuellement ouvertes.</summary>
    public IReadOnlyDictionary<long, RunningApp> Running => _running;

    /// <summary>Apps fermées depuis le relevé précédent, avec l'heure exacte si Windows la donne.</summary>
    public IReadOnlyDictionary<long, DateTimeOffset?> Exits => _exits;

    /// <summary>Émulateurs ouverts, dont le titre est à surveiller.</summary>
    public IEnumerable<uint> Emulators => _entries.Where(e => e.Value.Watch is not null).Select(e => e.Key);

    /// <summary>Un émulateur vient de changer de jeu : regarder de nouveau après ce délai pour le confirmer.</summary>
    public TimeSpan? SettlesIn { get; private set; }

    public bool Contains(uint processId) => _entries.ContainsKey(processId);

    public TrackedApp? AppOf(uint processId) => _entries.GetValueOrDefault(processId)?.Shown;

    /// <summary>Relit toute la liste des processus.</summary>
    public void Scan(ClockReading now)
    {
        _generation++;
        _source.List(_visit);
        Settle(now, scanned: true);
    }

    /// <summary>Vérifie seulement si les apps suivies sont encore ouvertes, et le titre des émulateurs.</summary>
    public void Refresh(ClockReading now) => Settle(now, scanned: false);

    /// <summary>Le catalogue a changé : chaque processus sera réexaminé au prochain relevé.</summary>
    public void Invalidate()
    {
        foreach (var entry in _entries.Values)
        {
            entry.IsStale = true;
        }
    }

    /// <summary>
    /// Toute app inconnue qui montre une fenêtre entre au catalogue et compte aussitôt. À appeler après un
    /// relevé, sauf pendant une pause.
    /// </summary>
    /// <param name="foregroundId">Processus de la fenêtre au premier plan, ou 0.</param>
    public void Discover(uint foregroundId, ClockReading now)
    {
        // Zéro : aucune fenêtre devant. C'est aussi le numéro du processus inactif de Windows.
        var found = foregroundId != 0 && TryDiscover(foregroundId, now);
        foreach (var processId in _windowed)
        {
            found |= TryDiscover(processId, now);
        }

        if (found)
        {
            CollectRunning();
        }

        NotePath(foregroundId);
    }

    /// <summary>À appeler une fois les fermetures prises en compte.</summary>
    public void ClearExits() => _exits.Clear();

    public void Dispose()
    {
        foreach (var entry in _entries.Values)
        {
            entry.Handle?.Dispose();
        }

        _entries.Clear();
    }

    // Le programme qui a montré une fenêtre est celui qui porte l'icône de l'app.
    private void NotePath(uint processId)
    {
        if (_entries.TryGetValue(processId, out var entry) && entry is { App: { } app, IsPathNoted: false })
        {
            if (entry.Handle?.Path is { } path)
            {
                _catalog.NotePath(app.Id, path);
            }

            entry.IsPathNoted = true;
        }
    }

    private void Visit(uint processId, uint parentId, ReadOnlySpan<char> exeName)
    {
        if (_entries.TryGetValue(processId, out var known))
        {
            if (known.ParentId == parentId && exeName.SequenceEqual(known.ExeName))
            {
                known.Generation = _generation;
                if (known.IsStale)
                {
                    TryIdentify(processId, known);
                }

                return;
            }

            // Même numéro, autre programme : l'ancien s'est terminé entre deux relevés.
            Remove(processId, known);
        }

        var entry = new Entry(parentId, exeName.ToString()) { Generation = _generation, IsStale = true };
        _entries[processId] = entry;
        TryIdentify(processId, entry);
    }

    // Un échec, par exemple une base occupée, ne doit pas empêcher de suivre les autres processus.
    private void TryIdentify(uint processId, Entry entry)
    {
        try
        {
            Identify(processId, entry);
        }
        catch (Exception e)
        {
            _failure = e;
        }
    }

    private void Identify(uint processId, Entry entry)
    {
        var handle = entry.Handle ?? _source.Open(processId);
        try
        {
            entry.StartedUtc ??= handle?.StartedUtc;
            var details = DetailsOf(entry, handle);
            entry.NeedsWindow = Presets.NeedsWindow(details);
            Assign(entry, _resolver.Resolve(details), handle);
            entry.IsStale = false;
            entry.IsDismissed = false;
        }
        finally
        {
            if (entry.Handle != handle)
            {
                handle?.Dispose();
            }
        }
    }

    /// <returns>Vrai si une app vient d'être ajoutée.</returns>
    private bool TryDiscover(uint processId, ClockReading now)
    {
        if (!_entries.TryGetValue(processId, out var entry) || entry is not { App: null, IsDismissed: false, IsStale: false })
        {
            return false;
        }

        var handle = _source.Open(processId);
        try
        {
            var details = DetailsOf(entry, handle);
            Assign(entry, _resolver.Discover(details, handle?.Description, handle?.LooksLikeGame == true), handle);
            FollowWindow(processId, entry, now);
            entry.IsDismissed = entry.App is null;
            return entry.App is not null;
        }
        finally
        {
            if (entry.Handle != handle)
            {
                handle?.Dispose();
            }
        }
    }

    private static ProcessDetails DetailsOf(Entry entry, IProcessHandle? handle) =>
        new(entry.ExeName, handle?.Path, handle?.PackageFamilyName) { SteamAppId = handle?.SteamAppId };

    private void Assign(Entry entry, TrackedApp? app, IProcessHandle? handle)
    {
        var isEmulator = app?.Kind == AppKind.Emulator;
        if (app?.Id != entry.App?.Id || isEmulator != (entry.Watch is not null))
        {
            // Déjà compté pour une autre app : le nouveau classement commence maintenant.
            var start = entry.App is null ? entry.StartedUtc : null;
            if (entry.Shown is { } previous)
            {
                AddExit(previous, null);
            }

            entry.Watch = isEmulator ? new EmulatorWatch(start) : null;
            entry.Shown = isEmulator || entry.NeedsWindow ? null : app;
            entry.ShownSince = start;
        }
        else if (!isEmulator && entry.Shown is not null)
        {
            // Même app, mais l'utilisateur a pu changer son type ou son nom.
            entry.Shown = app;
        }

        entry.IsPathNoted &= app?.Id == entry.App?.Id;
        entry.App = app;
        entry.Parser = isEmulator ? new TitleParser(app!, _catalog.TitlePatterns(app!.Id)) : null;
        entry.IsShownStale = isEmulator;
        entry.Handle = app is null ? null : handle;
    }

    private void Settle(ClockReading now, bool scanned)
    {
        SettlesIn = null;
        _windowed.Clear();
        _source.ListWindows(_windowed);
        foreach (var (processId, entry) in _entries)
        {
            var missing = scanned && entry.Generation != _generation;

            // Windows peut encore lister un processus terminé tant que nous le gardons ouvert.
            if (missing || entry.Handle?.ExitedUtc is not null)
            {
                _gone.Add(processId);
            }
            else if (entry.Watch is not null)
            {
                TryReadEmulator(processId, entry, now);
                if (entry.Watch.SettlesIn(now) is { } delay && !(delay >= SettlesIn))
                {
                    SettlesIn = delay;
                }
            }
            else
            {
                FollowWindow(processId, entry, now);
            }
        }

        foreach (var processId in _gone)
        {
            Remove(processId, _entries[processId]);
        }

        _gone.Clear();
        CollectRunning();

        if (_failure is { } failure)
        {
            // Ce qui a échoué est encore marqué, et sera retenté au prochain relevé.
            _failure = null;
            throw new InvalidOperationException("Un processus n'a pas pu être identifié.", failure);
        }
    }

    /// <summary>L'app n'est ouverte que tant qu'elle a une fenêtre.</summary>
    private void FollowWindow(uint processId, Entry entry, ClockReading now)
    {
        if (entry is not { App: { } app, NeedsWindow: true, Watch: null }
            || _windowed.Contains(processId) == entry.Shown is not null)
        {
            return;
        }

        if (entry.Shown is not null)
        {
            AddExit(app, null);
            entry.Shown = null;
        }
        else
        {
            // Son programme tourne peut-être depuis le démarrage de Windows.
            entry.Shown = app;
            entry.ShownSince = now.Utc;
        }
    }

    private void TryReadEmulator(uint processId, Entry entry, ClockReading now)
    {
        try
        {
            ReadEmulator(processId, entry, now);
        }
        catch (Exception e)
        {
            _failure = e;
        }
    }

    private void ReadEmulator(uint processId, Entry entry, ClockReading now)
    {
        var watch = entry.Watch!;
        var before = watch.Content;
        watch.Observe(entry.Parser!.Read(_source.Titles(processId), entry.Handle?.Path), now);
        entry.HasNewContent |= watch.Content != before;
        if (watch.Content is not { } content || !(entry.HasNewContent || entry.IsShownStale))
        {
            return;
        }

        var app = content.Game is { } game ? _catalog.FindOrAddGame(game) : entry.App!;
        var shown = app.Status == AppStatus.Ignored ? null : app;
        if (shown?.Id != entry.Shown?.Id)
        {
            if (entry.Shown is { } previous)
            {
                AddExit(previous, entry.HasNewContent ? watch.SinceUtc : null);
            }

            entry.ShownSince = entry.HasNewContent ? watch.SinceUtc : null;
        }

        entry.Shown = shown;
        entry.HasNewContent = false;
        entry.IsShownStale = false;
    }

    private void CollectRunning()
    {
        _running.Clear();
        foreach (var entry in _entries.Values)
        {
            if (entry.Shown is not { } app)
            {
                continue;
            }

            if (!_running.TryGetValue(app.Id, out var running) || entry.ShownSince < running.StartedUtc)
            {
                var host = app.Id == entry.App?.Id ? null : entry.App?.Id;
                _running[app.Id] = new RunningApp(app, entry.ShownSince, host);
            }
        }
    }

    private void Remove(uint processId, Entry entry)
    {
        _entries.Remove(processId);
        if (entry.Shown is { } app)
        {
            AddExit(app, entry.Handle?.ExitedUtc);
        }

        entry.Handle?.Dispose();
    }

    // Plusieurs processus : l'app se ferme avec le dernier.
    private void AddExit(TrackedApp app, DateTimeOffset? utc)
    {
        if (!_exits.TryGetValue(app.Id, out var previous) || previous is null || utc > previous)
        {
            _exits[app.Id] = utc;
        }
    }

    private sealed class Entry(uint parentId, string exeName)
    {
        public uint ParentId => parentId;

        public string ExeName => exeName;

        /// <summary>L'app du processus. Pour un émulateur, c'est l'émulateur lui-même.</summary>
        public TrackedApp? App { get; set; }

        /// <summary>L'app qui reçoit le temps : le jeu montré par l'émulateur, ou <see cref="App"/>.</summary>
        public TrackedApp? Shown { get; set; }

        public DateTimeOffset? ShownSince { get; set; }

        public DateTimeOffset? StartedUtc { get; set; }

        public IProcessHandle? Handle { get; set; }

        public EmulatorWatch? Watch { get; set; }

        public TitleParser? Parser { get; set; }

        /// <summary>Le jeu a changé, mais n'est pas encore relié à une app.</summary>
        public bool HasNewContent { get; set; }

        /// <summary>Même jeu, mais le catalogue a changé.</summary>
        public bool IsShownStale { get; set; }

        public int Generation { get; set; }

        public bool IsStale { get; set; }

        /// <summary>Le chemin du programme est déjà connu du catalogue.</summary>
        public bool IsPathNoted { get; set; }

        /// <summary>Déjà examinée : ignorée, ou pas une app.</summary>
        public bool IsDismissed { get; set; }

        /// <summary>Voir <see cref="Presets.NeedsWindow"/>.</summary>
        public bool NeedsWindow { get; set; }
    }
}
