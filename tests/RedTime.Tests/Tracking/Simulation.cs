using RedTime.Core.Apps;
using RedTime.Core.Tracking;

namespace RedTime.Tests.Tracking;

/// <summary>
/// Ordinateur simulé : horloges, apps ouvertes, fenêtre au premier plan et inactivité.
/// Observe toutes les 10 secondes, comme l'agent.
/// </summary>
internal sealed class Simulation
{
    public static readonly DateTimeOffset Origin = new(2026, 12, 28, 20, 0, 0, TimeSpan.Zero);

    public static readonly TrackedApp Game = new(1, AppKind.Game, "Jeu", AppStatus.Tracked, null);
    public static readonly TrackedApp Software = new(2, AppKind.Software, "Logiciel", AppStatus.Tracked, null);

    private readonly TrackerEngine _engine = new() { IdleThreshold = TimeSpan.FromMinutes(5) };
    private readonly Dictionary<long, RunningApp> _running = [];
    private readonly Dictionary<long, DateTimeOffset?> _exits = [];
    private DateTimeOffset _utc = Origin;
    private long _monotonicMs = 1_000_000;
    private DateTimeOffset _lastInput = Origin;
    private bool _userPresent = true;
    private bool _isWatching;
    private long? _foreground;

    public Simulation() => Observe();

    public List<TrackerEvent> Events { get; } = [];

    /// <summary>Secondes depuis le début de la simulation.</summary>
    public double Now => (_utc - Origin).TotalSeconds;

    /// <summary>Événements lisibles, sans les battements : « SessionOpened 1 @30 ».</summary>
    public IEnumerable<string> Log => Events
        .Where(e => e.Type != TrackerEventType.Heartbeat)
        .Select(e => $"{e.Type} {e.AppId} @{(e.Utc - Origin).TotalSeconds:0}");

    public Simulation Open(TrackedApp app, bool foreground = true)
    {
        _running[app.Id] = new RunningApp(app, _utc);
        return foreground ? Focus(app) : this;
    }

    /// <summary>L'app est déjà lancée depuis un moment quand RedTime la reconnaît.</summary>
    public Simulation OpenSince(TrackedApp app, double startedAt)
    {
        _running[app.Id] = new RunningApp(app, Origin.AddSeconds(startedAt));
        return Observe();
    }

    public Simulation Close(TrackedApp app, bool exactTime = true)
    {
        _running.Remove(app.Id);
        _exits[app.Id] = exactTime ? _utc : null;
        return this;
    }

    public Simulation Focus(TrackedApp? app)
    {
        _foreground = app?.Id;
        return Observe();
    }

    /// <summary>Le réglage « Pause sans clavier ni souris », ou <c>null</c> pour « Jamais ».</summary>
    public Simulation IdleAfter(TimeSpan? threshold)
    {
        _engine.IdleThreshold = threshold;
        return this;
    }

    public Simulation UserLeaves()
    {
        _userPresent = false;
        _lastInput = _utc;
        return this;
    }

    public Simulation UserReturns()
    {
        _userPresent = true;
        return this;
    }

    /// <summary>Une vidéo garde l'écran allumé.</summary>
    public Simulation Video(bool plays)
    {
        _isWatching = plays;
        return Observe();
    }

    /// <summary>Le temps passe et l'agent observe normalement.</summary>
    public Simulation Run(double seconds)
    {
        var end = Now + seconds;
        while (Now < end)
        {
            Elapse(Math.Min(10, end - Now));
            Observe();
        }

        return this;
    }

    /// <summary>Le temps passe sans que l'agent soit réveillé.</summary>
    public Simulation Elapse(double seconds)
    {
        _utc = _utc.AddSeconds(seconds);
        _monotonicMs += (long)(seconds * 1000);
        if (_userPresent)
        {
            _lastInput = _utc;
        }

        return this;
    }

    public Simulation ChangeSystemClock(double seconds)
    {
        _utc = _utc.AddSeconds(seconds);
        _lastInput = _lastInput.AddSeconds(seconds);
        return this;
    }

    public Simulation Pause(PauseReasons reason) => Record(_engine.SetPaused(reason, true, Clock));

    public Simulation Resume(PauseReasons reason) => Record(_engine.SetPaused(reason, false, Clock));

    public Simulation Stop() => Record(_engine.Stop(Clock));

    public Simulation Observe()
    {
        Record(_engine.Observe(new Observation(Clock, _running, _exits, _foreground, _utc - _lastInput, _isWatching)));
        _exits.Clear();
        return this;
    }

    /// <summary>Total compté, en secondes, une fois tout fermé.</summary>
    public (double Open, double Active) Totals(TrackedApp app)
    {
        double open = 0, active = 0;
        foreach (var e in Events.Where(e => e.AppId == app.Id))
        {
            var at = (e.Utc - Origin).TotalSeconds;
            switch (e.Type)
            {
                case TrackerEventType.SessionOpened: open -= at; break;
                case TrackerEventType.SessionClosed: open += at; break;
                case TrackerEventType.ActiveOpened: active -= at; break;
                case TrackerEventType.ActiveClosed: active += at; break;
            }
        }

        return (open, active);
    }

    private ClockReading Clock => new(_utc, _monotonicMs);

    private Simulation Record(IReadOnlyList<TrackerEvent> events)
    {
        Events.AddRange(events);
        return this;
    }
}
