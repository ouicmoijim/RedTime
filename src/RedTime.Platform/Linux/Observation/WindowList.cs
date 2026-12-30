namespace RedTime.Platform.Observation;

/// <summary>Une fenêtre annoncée par le bureau.</summary>
/// <param name="Id">Numéro choisi par le bureau.</param>
/// <param name="ProcessId">0 si le bureau ne le connaît pas.</param>
/// <param name="AppId">Identifiant de l'app, souvent le nom de son fichier <c>.desktop</c>. Peut être vide.</param>
/// <param name="IsApp">Une vraie fenêtre, comme celles de la barre des tâches : ni menu, ni panneau, ni boîte de dialogue.</param>
public sealed record DesktopWindow(string Id, int ProcessId, string AppId, bool IsApp = true);

/// <summary>
/// Fenêtres ouvertes, tenues à jour par ce que le bureau annonce. Utilisée sur un seul fil. Le titre n'est gardé que
/// pour un émulateur, le temps que sa fenêtre existe.
/// </summary>
public sealed class WindowList
{
    private readonly Dictionary<string, DesktopWindow> _windows = [];
    private readonly Dictionary<string, string> _titles = [];
    private string? _active;

    /// <summary>L'utilisateur a changé de fenêtre.</summary>
    public event Action? Activated;

    /// <summary>Une fenêtre vient de s'ouvrir ou de se fermer. Son programme se termine peut-être dans un instant.</summary>
    public event Action? Changed;

    public event Action? TitleChanged;

    public DesktopWindow? Active => _active is { } id ? _windows.GetValueOrDefault(id) : null;

    public IEnumerable<DesktopWindow> All => _windows.Values;

    public void Add(DesktopWindow window)
    {
        if (_windows.GetValueOrDefault(window.Id) != window)
        {
            _windows[window.Id] = window;
            Changed?.Invoke();
        }
    }

    public void Remove(string id)
    {
        _titles.Remove(id);
        if (_windows.Remove(id))
        {
            Changed?.Invoke();
        }
    }

    /// <param name="id"><c>null</c> si rien n'est devant, ou si c'est le bureau lui-même.</param>
    public void Activate(string? id)
    {
        if (_active != id)
        {
            _active = id;
            Activated?.Invoke();
        }
    }

    public void SetTitle(string id, string title)
    {
        if (_windows.ContainsKey(id) && _titles.GetValueOrDefault(id) != title)
        {
            _titles[id] = title;
            TitleChanged?.Invoke();
        }
    }

    /// <summary>Le bureau a donné la liste complète.</summary>
    public void Replace(IReadOnlyCollection<DesktopWindow> windows, string? active)
    {
        foreach (var id in _windows.Keys.Except(windows.Select(w => w.Id)).ToList())
        {
            Remove(id);
        }

        foreach (var window in windows)
        {
            Add(window);
        }

        Activate(active);
    }

    /// <summary>Le bureau s'est arrêté : plus rien de ce qu'on sait n'est vrai.</summary>
    public void Clear() => Replace([], null);

    /// <summary>Identifiant d'app de la première fenêtre d'un processus.</summary>
    public string? AppIdOf(int processId)
    {
        foreach (var window in _windows.Values)
        {
            if (window.ProcessId == processId && window.AppId.Length > 0)
            {
                return window.AppId;
            }
        }

        return null;
    }

    public string? TitleOf(DesktopWindow window) => _titles.GetValueOrDefault(window.Id);
}
