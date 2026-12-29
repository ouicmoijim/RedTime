using System.Globalization;
using Microsoft.Data.Sqlite;
using RedTime.Core.Statistics;

namespace RedTime.Platform.Storage;

/// <summary>Du temps ajouté par l'utilisateur, ou importé de Steam.</summary>
public sealed record ManualEntry(long Id, bool IsSteam, ManualTime Time);

/// <summary>Temps ajouté. Seule la fenêtre y touche : l'agent ne le lit jamais.</summary>
public sealed class ManualEntryStore(SqliteConnection connection)
{
    /// <returns>Les entrées des apps suivies, ou d'une seule app, de la plus récente à la plus ancienne.</returns>
    public IReadOnlyList<ManualEntry> List(long? appId = null)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT m.id, m.source, {StatsReader.ManualColumns}
            FROM manual_entries m
            JOIN apps a ON a.id = m.app_id AND a.status = 'tracked'
            WHERE $app IS NULL OR m.app_id = $app
            ORDER BY m.created_utc DESC, m.id DESC
            """;
        command.Parameters.AddWithValue("$app", (object?)appId ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var result = new List<ManualEntry>();
        while (reader.Read())
        {
            result.Add(new ManualEntry(reader.GetInt64(0), reader.GetString(1) == "steam", StatsReader.ReadManual(reader, 2)));
        }

        return result;
    }

    public void Add(ManualTime time) => Write(
        """
        INSERT INTO manual_entries (app_id, source, dating, seconds, start_utc, date_from, date_to, created_utc)
        VALUES ($app, 'manual', $dating, $seconds, $start, $from, $to, $now)
        """,
        0,
        time);

    /// <summary>Remplace le contenu d'une entrée faite à la main.</summary>
    public void Change(long id, ManualTime time) => Write(
        """
        UPDATE manual_entries
        SET app_id = $app, dating = $dating, seconds = $seconds, start_utc = $start, date_from = $from, date_to = $to
        WHERE id = $id AND source = 'manual'
        """,
        id,
        time);

    public void Delete(long id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM manual_entries WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    /// <summary>Remet une entrée supprimée ou modifiée comme elle était.</summary>
    public void Restore(ManualEntry entry) => Write(
        $"""
        INSERT OR REPLACE INTO manual_entries (id, app_id, source, dating, seconds, start_utc, date_from, date_to, created_utc)
        VALUES ($id, $app, '{(entry.IsSteam ? "steam" : "manual")}', $dating, $seconds, $start, $from, $to, $now)
        """,
        entry.Id,
        entry.Time);

    private void Write(string sql, long id, ManualTime time)
    {
        using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Les textes SQL sont ceux ci-dessus, sans aucune saisie.
        command.CommandText = sql;
#pragma warning restore CA2100
        var isRange = time.Dating == ManualDating.Range;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$app", time.AppId);
        command.Parameters.AddWithValue("$dating", time.Dating switch
        {
            ManualDating.Exact => "exact",
            ManualDating.Range => "range",
            _ => "undated",
        });
        command.Parameters.AddWithValue("$seconds", time.Seconds);
        command.Parameters.AddWithValue("$start", time.Dating == ManualDating.Exact ? time.Start : DBNull.Value);
        command.Parameters.AddWithValue("$from", isRange ? Date(time.From) : DBNull.Value);
        command.Parameters.AddWithValue("$to", isRange ? Date(time.To) : DBNull.Value);
        command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        command.ExecuteNonQuery();
    }

    private static string Date(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
