using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.Platform.Storage;

/// <summary>Relit les sessions pour l'affichage.</summary>
public sealed class SessionReader(SqliteConnection connection)
{
    /// <summary>Sans signe de vie depuis ce délai, l'agent est arrêté et la session n'est plus en cours.</summary>
    private static readonly TimeSpan s_staleAfter = TimeSpan.FromSeconds(45);

    /// <summary>Sessions des apps suivies qui touchent <paramref name="range"/>, de la plus ancienne à la plus récente.</summary>
    public IReadOnlyList<SessionRecord> Load(Interval range, DateTimeOffset now, CountingRules? rules = null)
    {
        rules ??= CountingRules.Default;
        var rows = new List<Row>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = $"""
                SELECT s.id, s.start_utc, s.end_utc, s.last_seen_utc, h.name, {AppCatalog.Columns}
                FROM sessions s
                JOIN apps a ON a.id = s.app_id
                LEFT JOIN apps h ON h.id = s.host_app_id
                WHERE s.start_utc < $to AND coalesce(s.end_utc, s.last_seen_utc) >= $from AND a.status = 'tracked'
                ORDER BY s.start_utc
                """;
            Bind(command, range);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var end = ReadEnd(reader, 2, FromUnix(reader.GetInt64(3)), now, out var isOpen);
                rows.Add(new Row(
                    AppCatalog.ReadApp(reader, 5),
                    reader.GetInt64(0),
                    new Interval(FromUnix(reader.GetInt64(1)), end),
                    isOpen,
                    reader.IsDBNull(4) ? null : reader.GetString(4)));
            }
        }

        var spans = LoadSpans(range, now);
        return rows.ConvertAll(row =>
        {
            var active = spans.GetValueOrDefault(row.SessionId);
            return new SessionRecord(row.App, row.Open, active.Spans ?? [], row.IsOpen, active.IsOpen)
            {
                HostName = row.HostName,
                Counting = rules.ModeOf(row.App),
            };
        });
    }

    private Dictionary<long, (List<Interval> Spans, bool IsOpen)> LoadSpans(Interval range, DateTimeOffset now)
    {
        var result = new Dictionary<long, (List<Interval> Spans, bool IsOpen)>();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.session_id, p.start_utc, p.end_utc, s.last_seen_utc
            FROM active_spans p
            JOIN sessions s ON s.id = p.session_id
            WHERE s.start_utc < $to AND coalesce(s.end_utc, s.last_seen_utc) >= $from
            ORDER BY p.start_utc
            """;
        Bind(command, range);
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

        isOpen = now - lastSeen < s_staleAfter;
        return isOpen && now > lastSeen ? now : lastSeen;
    }

    private static void Bind(SqliteCommand command, Interval range)
    {
        command.Parameters.AddWithValue("$from", range.Start.ToUnixTimeSeconds());
        command.Parameters.AddWithValue("$to", range.End.ToUnixTimeSeconds());
    }

    private static DateTimeOffset FromUnix(long seconds) => DateTimeOffset.FromUnixTimeSeconds(seconds);

    private sealed record Row(TrackedApp App, long SessionId, Interval Open, bool IsOpen, string? HostName);
}
