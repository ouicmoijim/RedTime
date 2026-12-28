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

    /// <summary>Mesure qui compte, selon les réglages.</summary>
    public CountingMode Counting { get; init; } = CountingRules.Default.ModeOf(App);

    public TimeSpan OpenWithin(Interval range) => Open.Clip(range).Duration;

    public TimeSpan ActiveWithin(Interval range) =>
        Active.Aggregate(TimeSpan.Zero, (total, span) => total + span.Clip(range).Duration);

    public TimeSpan CountedWithin(Interval range) =>
        Counting == CountingMode.Active ? ActiveWithin(range) : OpenWithin(range);
}

/// <summary>Une ou plusieurs sessions rapprochées de la même app, montrées comme une seule.</summary>
public sealed record SessionGroup(TrackedApp App, IReadOnlyList<SessionRecord> Sessions)
{
    /// <summary>Une app relancée avant ce délai continue la même session. Le trou n'est pas compté.</summary>
    public static readonly TimeSpan ResumeDelay = TimeSpan.FromSeconds(60);

    /// <summary>Une session comptée plus longue que cela vient souvent d'une app oubliée ouverte.</summary>
    public static readonly TimeSpan SuspiciousLength = TimeSpan.FromHours(12);

    public Interval Span => new(Sessions[0].Open.Start, Sessions[^1].Open.End);

    public bool IsSuspicious =>
        !IsOpen && !Sessions.All(s => s.IsChecked) && CountedWithin(Span) >= SuspiciousLength;

    public bool IsOpen => Sessions[^1].IsOpen;

    public bool IsActive => Sessions[^1].IsActive;

    public string? HostName => Sessions[^1].HostName;

    public CountingMode Counting => Sessions[^1].Counting;

    /// <summary>Le temps compté avance en ce moment.</summary>
    public bool IsCounting => IsOpen && (IsActive || Counting == CountingMode.Open);

    public TimeSpan OpenWithin(Interval range) => Sum(s => s.OpenWithin(range));

    public TimeSpan ActiveWithin(Interval range) => Sum(s => s.ActiveWithin(range));

    public TimeSpan CountedWithin(Interval range) => Sum(s => s.CountedWithin(range));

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
