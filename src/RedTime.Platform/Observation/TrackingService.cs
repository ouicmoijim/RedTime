using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;
using RedTime.Core.Tracking;
using RedTime.Platform.Steam;
using RedTime.Platform.Storage;

namespace RedTime.Platform.Observation;

/// <summary>
/// Relie l'observation du système, le moteur de comptage et la base. Tout se passe sur un seul fil, celui de
/// l'agent, réveillé par des événements.
/// </summary>
public sealed class TrackingService : IDisposable
{
    private readonly IDesktop _desktop;
    private readonly SqliteConnection _connection;
    private readonly DataFolder _folder;
    private readonly ErrorLog _log;
    private readonly SettingsStore _settings;
    private readonly AppCatalog _catalog;
    private readonly ProcessTable _processes;
    private readonly TrackerEngine _engine;
    private readonly SessionRecorder _recorder;
    private bool _scanFailed;
    private bool _saveFailed;
    private DateOnly _backupDay;
    private bool _stopped;

    public TrackingService(
        IDesktop desktop, SqliteConnection connection, SettingsStore settings, DataFolder folder, ErrorLog log)
    {
        _desktop = desktop;
        _connection = connection;
        _folder = folder;
        _log = log;
        _settings = settings;
        _settings.ApplyLanguage();
        _catalog = new AppCatalog(connection);
        _processes = new ProcessTable(desktop.Processes, _catalog, new AppResolver(_catalog, new SteamLibrary()));
        _engine = new TrackerEngine { IdleThreshold = settings.GetIdleThreshold() };
        _recorder = new SessionRecorder(connection);
        _recorder.Recover();
        _recorder.ApplyChoices();

        // Une pause oubliée ferait perdre des jours : elle ne survit pas à un redémarrage.
        if (_settings.IsPaused())
        {
            _settings.SetPaused(false);
        }
    }

    /// <summary>L'utilisateur a suspendu le suivi.</summary>
    public bool IsPaused => _engine.Paused.HasFlag(PauseReasons.User);

    /// <summary>Émulateurs ouverts, dont le titre est à surveiller.</summary>
    public IEnumerable<uint> Emulators => _processes.Emulators;

    /// <summary>Ce processus a déjà été examiné.</summary>
    public bool Knows(uint processId) => _processes.Contains(processId);

    /// <summary>Un émulateur change de jeu : délai avant de regarder de nouveau, pour le confirmer.</summary>
    public TimeSpan? SettlesIn => _processes.SettlesIn;

    public void Start() => ObserveAll();

    /// <summary>Relevé complet, à intervalle régulier : voit aussi les apps ouvertes en arrière-plan.</summary>
    public void ObserveAll()
    {
        if (_stopped)
        {
            return;
        }

        // Rattrape un verrouillage déjà en place au démarrage, ou une annonce manquée.
        var locked = _desktop.IsSessionLocked();
        if (locked != _engine.Paused.HasFlag(PauseReasons.Locked))
        {
            Save(_engine.SetPaused(PauseReasons.Locked, locked, ReadClock()));
        }

        Observe(_desktop.GetForegroundProcessId(out _), scan: true);
        BackUp();
    }

    /// <summary>Suspend ou reprend le suivi, depuis le menu de l'icône.</summary>
    public void TogglePause()
    {
        _settings.SetPaused(!IsPaused);
        ReloadConfig();
        InstanceSignal.Send(InstanceRole.Ui, _folder.InstanceId, InstanceCommand.DataChanged);
    }

    /// <summary>L'utilisateur a changé de fenêtre. La liste complète n'est relue que pour un programme inconnu.</summary>
    /// <returns>Vrai s'il faut regarder de nouveau dans un instant : l'app est en train de s'afficher.</returns>
    public bool ObserveForeground()
    {
        if (_stopped)
        {
            return false;
        }

        var processId = _desktop.GetForegroundProcessId(out var isLoading);
        Observe(processId, scan: processId != 0 && !_processes.Contains(processId));
        return isLoading;
    }

    /// <summary>L'utilisateur a changé un réglage ou une app.</summary>
    public void ReloadConfig()
    {
        if (_stopped)
        {
            return;
        }

        try
        {
            _catalog.Reload();
            _engine.IdleThreshold = _settings.GetIdleThreshold();
            _settings.ApplyLanguage();
            if (_settings.IsPaused() != IsPaused)
            {
                Save(_engine.SetPaused(PauseReasons.User, !IsPaused, ReadClock()));
            }
        }
        catch (SqliteException e)
        {
            _log.Write("Réglages non relus", e);
            return;
        }

        _processes.Invalidate();
        ObserveAll();

        if (!_recorder.HasPending)
        {
            _recorder.ApplyChoices();
        }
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

        // Une app fermée depuis le dernier relevé doit garder sa propre heure de fin.
        ObserveForeground();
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
        var clock = ReadClock();
        TryUpdate(foregroundProcessId, clock, scan);

        Save(_engine.Observe(new Core.Tracking.Observation(
            clock,
            _processes.Running,
            _processes.Exits,
            _processes.AppOf(foregroundProcessId)?.Id,
            _desktop.GetIdleTime(),
            _desktop.IsDisplayRequired())));
        _processes.ClearExits();
    }

    private void TryUpdate(uint foregroundProcessId, ClockReading clock, bool scan)
    {
        try
        {
            if (scan)
            {
                _processes.Scan(clock);
            }
            else
            {
                _processes.Refresh(clock);
            }

            if (_engine.Paused == PauseReasons.None)
            {
                _processes.Discover(foregroundProcessId, clock);
            }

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
                InstanceSignal.Send(InstanceRole.Ui, _folder.InstanceId, InstanceCommand.DataChanged);
                break;
            }
        }
    }

    /// <summary>Une copie par jour. Un échec n'est pas réessayé avant le lendemain, ou le prochain démarrage.</summary>
    private void BackUp()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (today == _backupDay)
        {
            return;
        }

        _backupDay = today;
        try
        {
            Backups.MakeDaily(_connection, _folder.DatabasePath, today);
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException)
        {
            _log.Write("Sauvegarde du jour impossible", e);
        }
    }

    private ClockReading ReadClock() => _desktop.ReadClock();
}
