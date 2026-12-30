namespace RedTime.Agent;

/// <summary>
/// Fil unique de l'agent. Tout ce qui touche au suivi y passe, dans l'ordre. Entre deux événements, il dort.
/// </summary>
internal sealed class AgentLoop : IDisposable
{
    private readonly Lock _lock = new();
    private readonly Queue<Action> _queue = new();
    private readonly SemaphoreSlim _wake = new(0);
    private readonly List<Timer> _timers = [];
    private readonly Action<Exception> _failed;
    private bool _quit;

    /// <param name="failed">Une action a échoué. Les suivantes continuent.</param>
    public AgentLoop(Action<Exception> failed) => _failed = failed;

    /// <summary>Depuis n'importe quel fil.</summary>
    public void Post(Action action)
    {
        lock (_lock)
        {
            _queue.Enqueue(action);
        }

        try
        {
            _wake.Release();
        }
        catch (ObjectDisposedException)
        {
            // Une annonce arrivée pendant l'arrêt : plus personne ne l'attend.
        }
    }

    public void Dispose() => _wake.Dispose();

    public void Quit() => Post(() => _quit = true);

    /// <summary>Arrêté au départ. À utiliser sur le fil de l'agent.</summary>
    public Timer CreateTimer(Action action)
    {
        var timer = new Timer(action);
        _timers.Add(timer);
        return timer;
    }

    public void Run()
    {
        while (!_quit)
        {
            _wake.Wait(NextDelay());
            while (!_quit && Take() is { } action)
            {
                Invoke(action);
            }

            foreach (var timer in _timers)
            {
                if (!_quit && timer.TakeIfDue())
                {
                    Invoke(timer.Action);
                }
            }
        }
    }

    private Action? Take()
    {
        lock (_lock)
        {
            return _queue.TryDequeue(out var action) ? action : null;
        }
    }

    private void Invoke(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            _failed(e);
        }
    }

    private int NextDelay()
    {
        var due = long.MaxValue;
        foreach (var timer in _timers)
        {
            due = Math.Min(due, timer.Due ?? long.MaxValue);
        }

        return due == long.MaxValue ? Timeout.Infinite : (int)Math.Clamp(due - Environment.TickCount64, 0, int.MaxValue);
    }

    /// <summary>Un réveil, une seule fois.</summary>
    internal sealed class Timer(Action action)
    {
        public Action Action => action;

        public long? Due { get; private set; }

        /// <summary>Un réveil déjà prévu plus tôt reste : des demandes répétées ne peuvent pas le repousser.</summary>
        public void StartIn(TimeSpan delay)
        {
            var due = Environment.TickCount64 + (long)Math.Max(0, delay.TotalMilliseconds);
            Due = Due is { } planned && planned <= due ? planned : due;
        }

        public bool TakeIfDue()
        {
            if (Due is not { } due || due > Environment.TickCount64)
            {
                return false;
            }

            Due = null;
            return true;
        }
    }
}
