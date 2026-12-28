using RedTime.Core.Apps;

namespace RedTime.Core.Tracking;

/// <summary>
/// Les deux horloges, lues ensemble. <paramref name="MonotonicMs"/> avance toujours, même en veille,
/// et ne change pas quand on règle l'heure de l'ordinateur.
/// </summary>
public readonly record struct ClockReading(DateTimeOffset Utc, long MonotonicMs);

/// <summary>État de l'ordinateur à un instant donné.</summary>
public readonly record struct Observation(
    ClockReading Clock,
    IReadOnlyDictionary<long, RunningApp> Running,
    IReadOnlyDictionary<long, DateTimeOffset?> Exits,
    long? ForegroundAppId,
    TimeSpan IdleFor);

public enum TrackerEventType
{
    SessionOpened,
    SessionClosed,
    ActiveOpened,
    ActiveClosed,

    /// <summary>Rien n'a changé, mais les sessions ouvertes doivent être marquées vivantes.</summary>
    Heartbeat,
}

public readonly record struct TrackerEvent(TrackerEventType Type, long AppId, DateTimeOffset Utc);

[Flags]
public enum PauseReasons
{
    None = 0,
    Suspended = 1,
    Locked = 2,
}

/// <summary>
/// Applique les règles de comptage de CLAUDE.md. Aucun accès à Windows, au disque ni à l'horloge :
/// tout vient des observations, ce qui rend chaque règle vérifiable.
/// </summary>
public sealed class TrackerEngine(TimeSpan idleThreshold)
{
    /// <summary>Au-delà, l'ordinateur dormait : le temps écoulé n'a été vu par personne.</summary>
    public static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(30);

    /// <summary>Écart entre les deux horloges à partir duquel l'heure a été changée.</summary>
    public static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(5);

    /// <summary>Avec un relevé au moins toutes les 11 secondes, un plantage coûte moins de 30 secondes.</summary>
    public static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(18);

    // Filet de sécurité si Windows n'annonce jamais la fin d'une veille, par exemple annulée.
    private static readonly TimeSpan s_maxSuspend = TimeSpan.FromSeconds(60);

    private readonly Dictionary<long, Session> _sessions = [];
    private readonly List<long> _closing = [];
    private readonly List<TrackerEvent> _events = [];
    private ClockReading? _last;
    private long _lastHeartbeatMs;
    private long _suspendedAtMs;

    public PauseReasons Paused { get; private set; }

    public bool HasOpenSessions => _sessions.Count > 0;

    /// <returns>Ce qu'il faut enregistrer. La liste est réutilisée à l'appel suivant.</returns>
    public IReadOnlyList<TrackerEvent> Observe(in Observation now)
    {
        _events.Clear();
        var previous = Advance(now.Clock);

        if (Paused.HasFlag(PauseReasons.Suspended)
            && now.Clock.MonotonicMs - _suspendedAtMs > s_maxSuspend.TotalMilliseconds)
        {
            Paused &= ~PauseReasons.Suspended;
        }

        if (Paused == PauseReasons.None)
        {
            CloseEnded(now);
            OpenStarted(now, previous);
            UpdateActive(now, previous);
            Beat(now.Clock);
        }

        return _events;
    }

    /// <summary>Veille ou verrouillage : tout se ferme au début, et reprend à la première observation suivante.</summary>
    public IReadOnlyList<TrackerEvent> SetPaused(PauseReasons reason, bool paused, ClockReading now)
    {
        _events.Clear();
        Advance(now);
        if (paused)
        {
            CloseAll(now.Utc);
            Paused |= reason;
            if (reason.HasFlag(PauseReasons.Suspended))
            {
                _suspendedAtMs = now.MonotonicMs;
            }
        }
        else
        {
            Paused &= ~reason;
        }

        return _events;
    }

    /// <summary>Arrêt de RedTime.</summary>
    public IReadOnlyList<TrackerEvent> Stop(ClockReading now)
    {
        _events.Clear();
        Advance(now);
        CloseAll(now.Utc);
        return _events;
    }

    /// <summary>
    /// Compare le temps écoulé sur les deux horloges, et ferme tout si l'une des deux a sauté.
    /// </summary>
    /// <returns>Heure à partir de laquelle le temps a été observé sans interruption.</returns>
    private DateTimeOffset Advance(ClockReading now)
    {
        if (_last is not { } last)
        {
            _last = now;
            _lastHeartbeatMs = now.MonotonicMs;
            return now.Utc;
        }

        _last = now;
        var elapsed = TimeSpan.FromMilliseconds(now.MonotonicMs - last.MonotonicMs);
        if (elapsed > MaxGap)
        {
            CloseAll(last.Utc);
            Paused &= ~PauseReasons.Suspended;
            return now.Utc;
        }

        if ((now.Utc - last.Utc - elapsed).Duration() > ClockTolerance)
        {
            CloseAll(last.Utc + elapsed);
            return now.Utc;
        }

        return last.Utc;
    }

    private void CloseEnded(in Observation now)
    {
        foreach (var appId in _sessions.Keys)
        {
            if (!now.Running.ContainsKey(appId))
            {
                _closing.Add(appId);
            }
        }

        foreach (var appId in _closing)
        {
            Close(appId, Earliest(now.Exits.GetValueOrDefault(appId), now.Clock.Utc));
        }

        _closing.Clear();
    }

    private void OpenStarted(in Observation now, DateTimeOffset previous)
    {
        foreach (var (appId, running) in now.Running)
        {
            if (_sessions.ContainsKey(appId))
            {
                continue;
            }

            // L'heure de lancement est exacte, mais rien ne compte avant la dernière observation :
            // RedTime ou l'ordinateur ne tournait peut-être pas.
            var start = Latest(Earliest(running.StartedUtc, now.Clock.Utc), previous);
            _sessions.Add(appId, new Session(running.App.Kind, start));
            Emit(TrackerEventType.SessionOpened, appId, start);
        }
    }

    private void UpdateActive(in Observation now, DateTimeOffset previous)
    {
        foreach (var (appId, session) in _sessions)
        {
            var inForeground = now.ForegroundAppId == appId;

            // Jamais d'inactivité pour un jeu : Windows ne voit pas les manettes.
            var idle = session.Kind == AppKind.Software && now.IdleFor >= idleThreshold;
            var lastInput = now.Clock.Utc - now.IdleFor;

            if (inForeground && !idle)
            {
                if (session.ActiveSince is null)
                {
                    // Retour après une pause : compter depuis le premier geste, pas depuis ce relevé.
                    var start = session.WasIdle ? Latest(lastInput, previous) : now.Clock.Utc;
                    session.ActiveSince = Latest(start, session.Start);
                    Emit(TrackerEventType.ActiveOpened, appId, session.ActiveSince.Value);
                }
            }
            else if (session.ActiveSince is { } since)
            {
                // Une pause commence au dernier geste, pas au moment où on la constate.
                var end = inForeground ? Latest(lastInput, since) : now.Clock.Utc;
                session.ActiveSince = null;
                Emit(TrackerEventType.ActiveClosed, appId, end);
            }

            session.WasIdle = inForeground && idle;
        }
    }

    private void Beat(ClockReading now)
    {
        if (_sessions.Count == 0)
        {
            _lastHeartbeatMs = now.MonotonicMs;
            return;
        }

        if (now.MonotonicMs - _lastHeartbeatMs >= HeartbeatInterval.TotalMilliseconds)
        {
            _lastHeartbeatMs = now.MonotonicMs;
            Emit(TrackerEventType.Heartbeat, 0, now.Utc);
        }
    }

    private void CloseAll(DateTimeOffset utc)
    {
        _closing.AddRange(_sessions.Keys);
        foreach (var appId in _closing)
        {
            Close(appId, utc);
        }

        _closing.Clear();
    }

    private void Close(long appId, DateTimeOffset utc)
    {
        _sessions.Remove(appId, out var session);
        var end = Latest(utc, session!.ActiveSince ?? session.Start);
        if (session.ActiveSince is not null)
        {
            Emit(TrackerEventType.ActiveClosed, appId, end);
        }

        Emit(TrackerEventType.SessionClosed, appId, end);
    }

    private void Emit(TrackerEventType type, long appId, DateTimeOffset utc) => _events.Add(new(type, appId, utc));

    private static DateTimeOffset Latest(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;

    private static DateTimeOffset Earliest(DateTimeOffset? a, DateTimeOffset b) => a is { } value && value < b ? value : b;

    private sealed class Session(AppKind kind, DateTimeOffset start)
    {
        public AppKind Kind => kind;

        public DateTimeOffset Start => start;

        public DateTimeOffset? ActiveSince { get; set; }

        public bool WasIdle { get; set; }
    }
}
