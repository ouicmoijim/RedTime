using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.Platform.Storage;

/// <summary>Relit les sessions pour l'affichage.</summary>
public sealed class SessionReader(SqliteConnection connection)
{
    /// <summary>Sans signe de vie depuis ce délai, l'agent est arrêté et la session n'est plus en cours.</summary>
    internal static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(45);

    /// <summary>Sessions des apps suivies qui touchent <paramref name="range"/>, de la plus ancienne à la plus récente.</summary>
    /// <param name="appId">Seulement cette app, ou <c>null</c> pour toutes.</param>
    public IReadOnlyList<SessionRecord> Load(Interval range, DateTimeOffset now, long? appId = null)
    {
        var rows = new List<Row>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = $"""
                SELECT s.id, s.start_utc, s.end_utc, s.last_seen_utc, h.name, s.edited, {AppCatalog.Columns}
                FROM sessions s
                JOIN apps a ON a.id = s.app_id
                LEFT JOIN apps h ON h.id = s.host_app_id
                WHERE s.start_utc < $to AND coalesce(s.end_utc, s.last_seen_utc) >= $from AND a.status = 'tracked'
                  AND ($app IS NULL OR s.app_id = $app)
                ORDER BY s.start_utc
                """;
            Bind(command, range, appId);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var end = ReadEnd(reader, 2, FromUnix(reader.GetInt64(3)), now, out var isOpen);
                rows.Add(new Row(
                    AppCatalog.ReadApp(reader, 6),
                    reader.GetInt64(0),
                    new Interval(FromUnix(reader.GetInt64(1)), end),
                    isOpen,
                    reader.IsDBNull(4) ? null : reader.GetString(4),
                    reader.GetInt32(5) != 0));
            }
        }

        var spans = LoadSpans(range, now, appId);
        return rows.ConvertAll(row =>
        {
            var active = spans.GetValueOrDefault(row.SessionId);
            return new SessionRecord(row.App, row.Open, active.Spans ?? [], row.IsOpen, active.IsOpen)
            {
                Id = row.SessionId,
                IsChecked = row.IsChecked,
                HostName = row.HostName,
            };
        });
    }

    /// <summary>
    /// La session de l'app au premier plan, ou, s'il n'y en a pas, de la dernière qui l'a été. <c>null</c> si aucune
    /// app suivie ne l'a jamais été.
    /// </summary>
    public SessionGroup? LastInFront(DateTimeOffset now, TimeZoneInfo zone)
    {
        long appId;
        DateTimeOffset last;
        using (var command = connection.CreateCommand())
        {
            // À la même seconde, l'app qui vient d'arriver passe avant celle qu'elle remplace.
            command.CommandText = """
                SELECT s.app_id,
                       CASE WHEN p.end_utc IS NOT NULL THEN p.end_utc
                            WHEN $now - s.last_seen_utc < $stale THEN max($now, s.last_seen_utc)
                            ELSE s.last_seen_utc END AS seen
                FROM active_spans p
                JOIN sessions s ON s.id = p.session_id
                JOIN apps a ON a.id = s.app_id
                WHERE a.status = 'tracked'
                ORDER BY seen DESC, p.start_utc DESC
                LIMIT 1
                """;
            command.Parameters.AddWithValue("$now", now.ToUnixTimeSeconds());
            command.Parameters.AddWithValue("$stale", (long)StaleAfter.TotalSeconds);
            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                return null;
            }

            (appId, last) = (reader.GetInt64(0), FromUnix(reader.GetInt64(1)));
        }

        // Toute la journée, pour réunir les sessions rapprochées comme partout ailleurs.
        var day = Interval.ForDay(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(last, zone).DateTime), zone);
        return SessionGroup.From(Load(day, now, appId)).MaxBy(g => g.LastInFront(now));
    }

    /// <summary>
    /// Débuts des longues sessions terminées que l'utilisateur n'a pas encore vérifiées. À confirmer avec
    /// <see cref="SessionGroup.IsSuspicious"/> : la durée retenue ici est le temps ouvert.
    /// </summary>
    public IReadOnlyList<Interval> LongSessions()
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT s.start_utc, s.end_utc
            FROM sessions s
            JOIN apps a ON a.id = s.app_id
            WHERE s.end_utc - s.start_utc >= $length AND s.edited = 0 AND a.status = 'tracked'
            ORDER BY s.start_utc DESC
            """;
        command.Parameters.AddWithValue("$length", (long)SessionGroup.SuspiciousLength.TotalSeconds);
        using var reader = command.ExecuteReader();
        var result = new List<Interval>();
        while (reader.Read())
        {
            result.Add(new Interval(FromUnix(reader.GetInt64(0)), FromUnix(reader.GetInt64(1))));
        }

        return result;
    }

    private Dictionary<long, (List<Interval> Spans, bool IsOpen)> LoadSpans(Interval range, DateTimeOffset now, long? appId)
    {
        var result = new Dictionary<long, (List<Interval> Spans, bool IsOpen)>();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.session_id, p.start_utc, p.end_utc, s.last_seen_utc
            FROM active_spans p
            JOIN sessions s ON s.id = p.session_id
            WHERE s.start_utc < $to AND coalesce(s.end_utc, s.last_seen_utc) >= $from
              AND ($app IS NULL OR s.app_id = $app)
            ORDER BY p.start_utc
            """;
        Bind(command, range, appId);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetInt64(0);
            var spans = result.TryGetValue(id, out var known) ? known.Spans : [];
            var end = ReadEnd(reader, 2, FromUnix(reader.GetInt64(3)), now, out var isOpen);
            spans.Add(new Interval(FromUnix(reader.GetInt64(1)), end));
            result[id] = (spans, isOpen);
        }

        return result;
    }

    private static DateTimeOffset ReadEnd(
        SqliteDataReader reader, int column, DateTimeOffset lastSeen, DateTimeOffset now, out bool isOpen)
    {
        if (!reader.IsDBNull(column))
        {
            isOpen = false;
            return FromUnix(reader.GetInt64(column));
        }

        isOpen = now - lastSeen < StaleAfter;
        return isOpen && now > lastSeen ? now : lastSeen;
    }

    private static void Bind(SqliteCommand command, Interval range, long? appId)
    {
        command.Parameters.AddWithValue("$app", (object?)appId ?? DBNull.Value);
        command.Parameters.AddWithValue("$from", range.Start.ToUnixTimeSeconds());
        command.Parameters.AddWithValue("$to", range.End.ToUnixTimeSeconds());
    }

    private static DateTimeOffset FromUnix(long seconds) => DateTimeOffset.FromUnixTimeSeconds(seconds);

    private sealed record Row(TrackedApp App, long SessionId, Interval Open, bool IsOpen, string? HostName, bool IsChecked);
}
