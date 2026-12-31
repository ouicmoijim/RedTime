using RedTime.Core.Apps;

namespace RedTime.Core.Statistics;

/// <summary>
/// Une session relue de la base. Pendant qu'elle est en cours, sa fin et celle de la dernière plage
/// active valent l'heure de lecture.
/// </summary>
public sealed record SessionRecord(TrackedApp App, Interval Open, IReadOnlyList<Interval> Active, bool IsOpen, bool IsActive)
{
    public long Id { get; init; }

    /// <summary>L'utilisateur a corrigé cette session, ou confirmé qu'elle est juste.</summary>
    public bool IsChecked { get; init; }

    /// <summary>Nom de l'émulateur où le jeu tournait.</summary>
    public string? HostName { get; init; }

    public TimeSpan OpenWithin(Interval range) => Open.Clip(range).Duration;

    public TimeSpan ActiveWithin(Interval range) =>
        Active.Aggregate(TimeSpan.Zero, (total, span) => total + span.Clip(range).Duration);
}

/// <summary>Une ou plusieurs sessions rapprochées de la même app, montrées comme une seule.</summary>
public sealed record SessionGroup(TrackedApp App, IReadOnlyList<SessionRecord> Sessions)
{
    /// <summary>Une app relancée avant ce délai continue la même session. Le trou n'est pas compté.</summary>
    public static readonly TimeSpan ResumeDelay = TimeSpan.FromSeconds(60);

    /// <summary>Une session plus longue que cela vient souvent d'un jeu oublié ouvert.</summary>
    public static readonly TimeSpan SuspiciousLength = TimeSpan.FromHours(12);

    public Interval Span => new(Sessions[0].Open.Start, Sessions[^1].Open.End);

    /// <summary>
    /// À vérifier. Un logiciel laissé ouvert toute la journée est normal (musique, messagerie) : pour lui,
    /// seul le temps au premier plan peut surprendre.
    /// </summary>
    public bool IsSuspicious =>
        !IsOpen
        && !Sessions.All(s => s.IsChecked)
        && (App.Kind == AppKind.Software ? ActiveWithin(Span) : OpenWithin(Span)) >= SuspiciousLength;

    public bool IsOpen => Sessions[^1].IsOpen;

    public bool IsActive => Sessions[^1].IsActive;

    public string? HostName => Sessions[^1].HostName;

    /// <summary>La dernière fois que l'app était au premier plan : maintenant, si elle y est encore.</summary>
    public DateTimeOffset LastInFront(DateTimeOffset now) => IsActive
        ? now
        : Sessions.SelectMany(s => s.Active).Select(a => a.End).DefaultIfEmpty(DateTimeOffset.MinValue).Max();

    public TimeSpan OpenWithin(Interval range) => Sum(s => s.OpenWithin(range));

    public TimeSpan ActiveWithin(Interval range) => Sum(s => s.ActiveWithin(range));

    /// <returns>Les groupes, du plus récent au plus ancien.</returns>
    public static IReadOnlyList<SessionGroup> From(IEnumerable<SessionRecord> sessions) =>
        sessions
            .GroupBy(s => s.App.Id)
            .SelectMany(Merge)
            .OrderByDescending(g => g.Span.Start)
            .ToList();

    private static IEnumerable<SessionGroup> Merge(IEnumerable<SessionRecord> sameApp)
    {
        var current = new List<SessionRecord>();
        foreach (var session in sameApp.OrderBy(s => s.Open.Start))
        {
            if (current.Count > 0 && session.Open.Start - current[^1].Open.End >= ResumeDelay)
            {
                yield return new SessionGroup(current[0].App, current);
                current = [];
            }

            current.Add(session);
        }

        yield return new SessionGroup(current[0].App, current);
    }

    private TimeSpan Sum(Func<SessionRecord, TimeSpan> selector) =>
        Sessions.Aggregate(TimeSpan.Zero, (total, session) => total + selector(session));
}
