namespace RedTime.Agent;

/// <summary>
/// Dernier geste au clavier ou à la souris. Le bureau n'en donne pas l'heure : il dit seulement quand rien n'a bougé
/// depuis <see cref="Delay"/>, puis quand ça recommence.
/// </summary>
internal sealed class IdleState(Func<TimeSpan> clock)
{
    /// <summary>Plus court que la plus courte pause réglable.</summary>
    public static readonly TimeSpan Delay = TimeSpan.FromSeconds(30);

    private TimeSpan _lastInput = clock();

    public bool IsIdle { get; private set; }

    public TimeSpan Elapsed
    {
        get
        {
            var elapsed = clock() - _lastInput;

            // Sans annonce, il y a forcément eu un geste depuis moins longtemps que le délai.
            return IsIdle || elapsed < Delay ? elapsed : Delay;
        }
    }

    public void OnIdle()
    {
        IsIdle = true;
        _lastInput = clock() - Delay;
    }

    public void OnInput()
    {
        IsIdle = false;
        _lastInput = clock();
    }
}
