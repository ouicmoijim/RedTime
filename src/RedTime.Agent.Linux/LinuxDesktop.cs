using RedTime.Core.Tracking;
using RedTime.Platform.Observation;

namespace RedTime.Agent;

/// <summary>Ce que le bureau a annoncé, gardé prêt pour le suivi. Utilisé sur le fil de l'agent.</summary>
internal sealed class LinuxDesktop : IDesktop
{
    // Passé ce délai, une fenêtre sans programme connu le restera : inutile de regarder encore.
    private static readonly TimeSpan s_loadingTime = TimeSpan.FromSeconds(10);

    private readonly IProcFiles _files;
    private readonly LinuxProcessSource _source;
    private TimeSpan _activatedAt;

    public LinuxDesktop(IProcFiles files, DesktopEntries entries)
    {
        _files = files;
        _source = new LinuxProcessSource(files, Windows, entries, () => DateTimeOffset.UtcNow);
        Idle = new IdleState(() => _files.SinceBoot);
        Windows.Activated += () => _activatedAt = _files.SinceBoot;
    }

    public WindowList Windows { get; } = new();

    public IdleState Idle { get; }

    public bool IsLocked { get; set; }

    public bool IsWatching { get; set; }

    public IProcessSource Processes => _source;

    public uint ProcessOf(DesktopWindow window) => _source.ProcessOf(window);

    public uint GetForegroundProcessId(out bool isLoading)
    {
        isLoading = false;
        if (Windows.Active is not { } active)
        {
            return 0;
        }

        var id = _source.ProcessOf(active);
        isLoading = id == 0 && _files.SinceBoot - _activatedAt < s_loadingTime;
        return id;
    }

    public TimeSpan GetIdleTime() => Idle.Elapsed;

    public bool IsDisplayRequired() => IsWatching;

    public bool IsSessionLocked() => IsLocked;

    // L'horloge de .NET s'arrête pendant la veille; celle-ci continue.
    public ClockReading ReadClock() => new(DateTimeOffset.UtcNow, (long)_files.SinceBoot.TotalMilliseconds);
}
