using System.Globalization;
using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;
using RedTime.Core.Tracking;
using RedTime.Platform;
using RedTime.Platform.Observation;
using RedTime.Platform.Steam;
using RedTime.Platform.Storage;

namespace RedTime.Agent;

/// <summary>
/// Relie l'observation de Windows, le moteur de comptage et la base. Tout se passe sur le fil de la
/// fenêtre de l'agent, réveillé par des événements.
/// </summary>
internal sealed class TrackingService : IDisposable
{
    private const string IdleThresholdKey = "idle_threshold_seconds";
    private const int DefaultIdleThreshold = 5 * 60;

    private readonly string _instanceId;
    private readonly ErrorLog _log;
    private readonly ProcessTable _processes;
    private readonly TrackerEngine _engine;
    private readonly SessionRecorder _recorder;
    private bool _scanFailed;
    private bool _saveFailed;
    private bool _stopped;

    public TrackingService(SqliteConnection connection, SettingsStore settings, string instanceId, ErrorLog log)
    {
        _instanceId = instanceId;
        _log = log;
        _processes = new ProcessTable(
            new WindowsProcessSource(), new AppResolver(new AppCatalog(connection), new SteamLibrary()));
        _engine = new TrackerEngine(ReadIdleThreshold(settings));
        _recorder = new SessionRecorder(connection);
        _recorder.Recover();
    }

    public void Start() => ObserveAll();

    /// <summary>Relevé complet, à intervalle régulier : voit aussi les apps ouvertes en arrière-plan.</summary>
    public void ObserveAll()
    {
        if (_stopped)
        {
            return;
        }

        // Rattrape un verrouillage déjà en place au démarrage, ou une annonce manquée.
        var locked = UserActivity.IsSessionLocked();
        if (locked != _engine.Paused.HasFlag(PauseReasons.Locked))
        {
            Save(_engine.SetPaused(PauseReasons.Locked, locked, ReadClock()));
        }

        Observe(UserActivity.GetForegroundProcessId(out _), scan: true);
    }

    /// <summary>L'utilisateur a changé de fenêtre. La liste complète n'est relue que pour un programme inconnu.</summary>
    /// <returns>Vrai s'il faut regarder de nouveau dans un instant : l'app est en train de s'afficher.</returns>
    public bool ObserveForeground()
    {
        if (_stopped)
        {
            return false;
        }

        var processId = UserActivity.GetForegroundProcessId(out var isLoading);
        Observe(processId, scan: processId != 0 && !_processes.Contains(processId));
        return isLoading;
    }

    public void SetPaused(PauseReasons reason, bool paused)
    {
        if (_stopped)
        {
            return;
        }

        Save(_engine.SetPaused(reason, paused, ReadClock()));
        if (!paused)
        {
            ObserveAll();
        }
    }

    /// <summary>Ferme et enregistre toutes les sessions.</summary>
    public void Stop()
    {
        if (_stopped)
        {
            return;
        }

        Save(_engine.Stop(ReadClock()));
        _stopped = true;
    }

    public void Dispose()
    {
        Stop();
        _processes.Dispose();
    }

    private void Observe(uint foregroundProcessId, bool scan)
    {
        if (scan)
        {
            TryScan();
        }
        else
        {
            _processes.Refresh();
        }

        Save(_engine.Observe(new Observation(
            ReadClock(),
            _processes.Running,
            _processes.Exits,
            _processes.AppOf(foregroundProcessId)?.Id,
            UserActivity.GetIdleTime())));
        _processes.ClearExits();
    }

    private void TryScan()
    {
        try
        {
            _processes.Scan();
            _scanFailed = false;
        }
        catch (Exception e)
        {
            // Une seule entrée au journal par panne, pas une toutes les 10 secondes.
            if (!_scanFailed)
            {
                _log.Write("Relevé des processus incomplet", e);
                _scanFailed = true;
            }
        }
    }

    private void Save(IReadOnlyList<TrackerEvent> events)
    {
        _recorder.Enqueue(events);
        try
        {
            _recorder.Flush();
            _saveFailed = false;
        }
        catch (SqliteException e)
        {
            // Les événements restent en attente : le prochain relevé réessaiera.
            if (!_saveFailed)
            {
                _log.Write("Enregistrement remis à plus tard", e);
                _saveFailed = true;
            }

            return;
        }

        foreach (var e in events)
        {
            if (e.Type != TrackerEventType.Heartbeat)
            {
                InstanceSignal.Send(InstanceRole.Ui, _instanceId, InstanceCommand.DataChanged);
                break;
            }
        }
    }

    private static ClockReading ReadClock() => new(DateTimeOffset.UtcNow, Environment.TickCount64);

    private static TimeSpan ReadIdleThreshold(SettingsStore settings) => TimeSpan.FromSeconds(
        int.TryParse(settings.Get(IdleThresholdKey), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
        && seconds > 0
            ? seconds
            : DefaultIdleThreshold);
}
