using System.Globalization;
using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.Platform.Storage;

/// <summary>
/// Relit de quoi calculer des statistiques. Seules les colonnes utiles sont lues, et les plages actives
/// seulement pour les apps comptées à l'usage : une année s'affiche ainsi sans attendre.
/// </summary>
public sealed class StatsReader(SqliteConnection connection)
{
    /// <summary>Colonnes attendues par <see cref="ReadManual"/>, pour une table <c>manual_entries</c> nommée <c>m</c>.</summary>
    internal const string ManualColumns = "m.app_id, m.dating, m.seconds, m.start_utc, m.date_from, m.date_to";

    public StatsData Load(Interval range, DateTimeOffset now, CountingRules rules)
    {
        var apps = LoadApps();
        return new StatsData(apps, rules, LoadSessions(range, now), LoadActive(range, now, rules), LoadManual());
    }

    /// <summary>Premier jour avec du temps daté, ou <c>null</c> si rien n'est encore enregistré.</summary>
    public DateOnly? FirstDay(TimeZoneInfo zone)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT (SELECT min(s.start_utc) FROM sessions s JOIN apps a ON a.id = s.app_id WHERE a.status = 'tracked'),
                   (SELECT min(m.start_utc) FROM manual_entries m JOIN apps a ON a.id = m.app_id WHERE a.status = 'tracked' AND m.dating = 'exact'),
                   (SELECT min(m.date_from) FROM manual_entries m JOIN apps a ON a.id = m.app_id WHERE a.status = 'tracked' AND m.dating = 'range')
            """;
        using var reader = command.ExecuteReader();
        reader.Read();
        DateOnly? first = null;
        for (var i = 0; i < 2; i++)
        {
            if (!reader.IsDBNull(i))
            {
                var local = TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(i)), zone);
                first = Earliest(first, DateOnly.FromDateTime(local.DateTime));
            }
        }

        return reader.IsDBNull(2) ? first : Earliest(first, Date(reader.GetString(2)));
    }

    private static DateOnly Earliest(DateOnly? a, DateOnly b) => a < b ? a.Value : b;

    private static DateOnly Date(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private Dictionary<long, TrackedApp> LoadApps()
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {AppCatalog.Columns} FROM apps a WHERE a.status = 'tracked'";
        using var reader = command.ExecuteReader();
        var result = new Dictionary<long, TrackedApp>();
        while (reader.Read())
        {
            var app = AppCatalog.ReadApp(reader, 0);
            result.Add(app.Id, app);
        }

        return result;
    }

    private List<SessionTime> LoadSessions(Interval range, DateTimeOffset now)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, app_id, start_utc, end_utc, last_seen_utc
            FROM sessions
            WHERE start_utc < $to AND coalesce(end_utc, last_seen_utc) >= $from
            """;
        using var reader = Read(command, range);
        var result = new List<SessionTime>();
        while (reader.Read())
        {
            result.Add(new SessionTime(reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2), End(reader, 3, now)));
        }

        result.Sort((a, b) => a.AppId != b.AppId ? a.AppId.CompareTo(b.AppId) : a.Start.CompareTo(b.Start));
        return result;
    }

    private List<ActiveTime> LoadActive(Interval range, DateTimeOffset now, CountingRules rules)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.session_id, p.start_utc, p.end_utc, s.last_seen_utc
            FROM sessions s
            JOIN active_spans p ON p.session_id = s.id
            WHERE s.start_utc < $to AND coalesce(s.end_utc, s.last_seen_utc) >= $from
              AND s.app_id IN (
                SELECT id FROM apps
                WHERE status = 'tracked'
                  AND coalesce(counting_mode, CASE kind WHEN 'software' THEN $software ELSE 'open' END) = 'active')
            """;
        command.Parameters.AddWithValue("$software", SettingKeys.ToText(rules.Software));
        using var reader = Read(command, range);
        var result = new List<ActiveTime>();
        while (reader.Read())
        {
            result.Add(new ActiveTime(reader.GetInt64(0), reader.GetInt64(1), End(reader, 2, now)));
        }

        result.Sort((a, b) => a.SessionId != b.SessionId ? a.SessionId.CompareTo(b.SessionId) : a.Start.CompareTo(b.Start));
        return result;
    }

    private List<ManualTime> LoadManual()
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {ManualColumns} FROM manual_entries m";
        using var reader = command.ExecuteReader();
        var result = new List<ManualTime>();
        while (reader.Read())
        {
            result.Add(ReadManual(reader, 0));
        }

        return result;
    }

    internal static ManualTime ReadManual(SqliteDataReader reader, int first)
    {
        var (appId, seconds) = (reader.GetInt64(first), reader.GetInt64(first + 2));
        return reader.GetString(first + 1) switch
        {
            "exact" => new ManualTime(appId, ManualDating.Exact, seconds) { Start = reader.GetInt64(first + 3) },
            "range" => new ManualTime(appId, ManualDating.Range, seconds)
            {
                From = Date(reader.GetString(first + 4)),
                To = Date(reader.GetString(first + 5)),
            },
            _ => new ManualTime(appId, ManualDating.Undated, seconds),
        };
    }

    private static SqliteDataReader Read(SqliteCommand command, Interval range)
    {
        command.Parameters.AddWithValue("$from", range.Start.ToUnixTimeSeconds());
        command.Parameters.AddWithValue("$to", range.End.ToUnixTimeSeconds());
        return command.ExecuteReader();
    }

    // La colonne suivante est le dernier signe de vie.
    private static long End(SqliteDataReader reader, int column, DateTimeOffset now)
    {
        if (!reader.IsDBNull(column))
        {
            return reader.GetInt64(column);
        }

        var lastSeen = reader.GetInt64(column + 1);
        var seconds = now.ToUnixTimeSeconds();
        return seconds - lastSeen < SessionReader.StaleAfter.TotalSeconds ? Math.Max(seconds, lastSeen) : lastSeen;
    }
}
