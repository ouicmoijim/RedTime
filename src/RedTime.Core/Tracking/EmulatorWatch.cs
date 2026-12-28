using RedTime.Core.Apps;

namespace RedTime.Core.Tracking;

/// <summary>
/// Suit ce qu'affiche un émulateur. Un nouveau contenu doit tenir 5 secondes avant de compter, puis il
/// compte depuis sa première apparition : un titre qui change pendant un chargement ne crée rien.
/// </summary>
internal sealed class EmulatorWatch(DateTimeOffset? startedUtc)
{
    public static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(5);

    private EmulatorContent? _candidate;
    private ClockReading _candidateSince;

    /// <summary><c>null</c> tant que rien n'a tenu assez longtemps.</summary>
    public EmulatorContent? Content { get; private set; }

    /// <summary>Le premier contenu compte depuis le lancement : le chargement fait partie du jeu.</summary>
    public DateTimeOffset? SinceUtc { get; private set; } = startedUtc;

    /// <summary>Temps restant avant de confirmer un changement, ou <c>null</c> si rien n'attend.</summary>
    public TimeSpan? SettlesIn(ClockReading now) => _candidate is null
        ? null
        : SettleTime - TimeSpan.FromMilliseconds(now.MonotonicMs - _candidateSince.MonotonicMs);

    /// <param name="seen"><c>null</c> si l'émulateur n'a aucune fenêtre.</param>
    public void Observe(EmulatorContent? seen, ClockReading now)
    {
        if (seen is null || Same(seen, Content))
        {
            _candidate = null;
            return;
        }

        if (!Same(seen, _candidate))
        {
            _candidate = seen;
            _candidateSince = now;
        }

        if (now.MonotonicMs - _candidateSince.MonotonicMs >= SettleTime.TotalMilliseconds)
        {
            SinceUtc = Content is null && SinceUtc is not null ? SinceUtc : _candidateSince.Utc;
            Content = _candidate;
            _candidate = null;
        }
    }

    private static bool Same(EmulatorContent? a, EmulatorContent? b) =>
        a is { } x && b is { } y && string.Equals(x.Game, y.Game, StringComparison.OrdinalIgnoreCase);
}
