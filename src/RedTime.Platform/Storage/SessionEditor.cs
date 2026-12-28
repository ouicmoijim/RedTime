using Microsoft.Data.Sqlite;
using RedTime.Core.Statistics;

namespace RedTime.Platform.Storage;

/// <summary>État d'une ou plusieurs sessions avant une correction, pour pouvoir l'annuler.</summary>
public sealed class SessionBackup
{
    internal List<object?[]> Sessions { get; } = [];

    internal List<object?[]> Spans { get; } = [];
}

/// <summary>
/// Corrections faites par l'utilisateur. Elles ne touchent que des sessions terminées : l'agent est seul
/// à écrire celles qui sont en cours.
/// </summary>
public sealed class SessionEditor(SqliteConnection connection)
{
    /// <summary>
    /// Donne de nouvelles heures à une session, ou à plusieurs montrées comme une seule. Le temps retiré
    /// disparaît des deux mesures; le temps ajouté compte comme utilisé.
    /// </summary>
    /// <returns><c>null</c> si une session n'existe plus ou est en cours. Rien n'est alors changé.</returns>
    public SessionBackup? ChangeTimes(IReadOnlyList<SessionRecord> sessions, Interval range)
    {
        if (range.Duration <= TimeSpan.Zero)
        {
            throw new ArgumentException("La fin doit suivre le début.", nameof(range));
        }

        var (from, to) = (range.Start.ToUnixTimeSeconds(), range.End.ToUnixTimeSeconds());
        using var transaction = connection.BeginTransaction(deferred: false);
        if (Backup(sessions, transaction) is not { } backup)
        {
            return null;
        }

        // Au moins une session reste, même si les nouvelles heures ne touchent aucune des anciennes.
        var ordered = sessions.OrderBy(s => s.Open.Start).ToList();
        var kept = ordered.FindAll(s => s.Open.Clip(range).Duration > TimeSpan.Zero);
        if (kept.Count == 0)
        {
            kept.Add(ordered[0]);
        }

        foreach (var session in ordered.Except(kept))
        {
            Execute("DELETE FROM sessions WHERE id = $id", session.Id, transaction);
        }

        for (var i = 0; i < kept.Count; i++)
        {
            var (id, open) = (kept[i].Id, kept[i].Open);
            var isOutside = open.Clip(range).Duration == TimeSpan.Zero;
            var (oldStart, oldEnd) = isOutside
                ? (to, to)
                : (Math.Max(from, open.Start.ToUnixTimeSeconds()), Math.Min(to, open.End.ToUnixTimeSeconds()));
            var start = i == 0 ? from : oldStart;
            var end = i == kept.Count - 1 ? to : oldEnd;

            Execute(
                "DELETE FROM active_spans WHERE session_id = $id AND (end_utc <= $from OR start_utc >= $to)",
                id, transaction, start, end);
            Execute(
                "UPDATE active_spans SET start_utc = max(start_utc, $from), end_utc = min(end_utc, $to) WHERE session_id = $id",
                id, transaction, start, end);
            if (start < oldStart)
            {
                Execute("INSERT INTO active_spans (session_id, start_utc, end_utc) VALUES ($id, $from, $to)", id, transaction, start, oldStart);
            }

            if (end > oldEnd)
            {
                Execute("INSERT INTO active_spans (session_id, start_utc, end_utc) VALUES ($id, $from, $to)", id, transaction, oldEnd, end);
            }

            Execute(
                "UPDATE sessions SET start_utc = $from, end_utc = $to, last_seen_utc = $to, edited = 1 WHERE id = $id",
                id, transaction, start, end);
        }

        transaction.Commit();
        return backup;
    }

    /// <returns><c>null</c> si une session n'existe plus ou est en cours. Rien n'est alors changé.</returns>
    public SessionBackup? Delete(IReadOnlyList<SessionRecord> sessions)
    {
        using var transaction = connection.BeginTransaction(deferred: false);
        if (Backup(sessions, transaction) is not { } backup)
        {
            return null;
        }

        foreach (var session in sessions)
        {
            Execute("DELETE FROM sessions WHERE id = $id", session.Id, transaction);
        }

        transaction.Commit();
        return backup;
    }

    /// <summary>L'utilisateur confirme qu'une longue session est juste.</summary>
    public void Confirm(IReadOnlyList<SessionRecord> sessions)
    {
        foreach (var session in sessions)
        {
            Execute("UPDATE sessions SET edited = 1 WHERE id = $id", session.Id, null);
        }
    }

    /// <summary>Remet les sessions comme elles étaient.</summary>
    public void Restore(SessionBackup backup)
    {
        using var transaction = connection.BeginTransaction(deferred: false);
        foreach (var row in backup.Sessions)
        {
            Execute("DELETE FROM sessions WHERE id = $id", (long)row[0]!, transaction);
            Insert(
                "INSERT INTO sessions (id, app_id, host_app_id, start_utc, end_utc, last_seen_utc, edited) VALUES ($0, $1, $2, $3, $4, $5, $6)",
                row,
                transaction);
        }

        foreach (var row in backup.Spans)
        {
            // Le numéro d'une plage n'a pas d'importance, et a pu être repris entre-temps.
            Insert("INSERT INTO active_spans (session_id, start_utc, end_utc) VALUES ($0, $1, $2)", row, transaction);
        }

        transaction.Commit();
    }

    private SessionBackup? Backup(IReadOnlyList<SessionRecord> sessions, SqliteTransaction transaction)
    {
        var backup = new SessionBackup();
        foreach (var session in sessions)
        {
            var before = backup.Sessions.Count;
            Select(
                """
                SELECT id, app_id, host_app_id, start_utc, end_utc, last_seen_utc, edited
                FROM sessions WHERE id = $id AND end_utc IS NOT NULL
                """,
                session.Id, backup.Sessions, transaction);
            if (backup.Sessions.Count == before)
            {
                return null;
            }

            Select(
                "SELECT session_id, start_utc, end_utc FROM active_spans WHERE session_id = $id",
                session.Id, backup.Spans, transaction);
        }

        return backup;
    }

    private void Select(string sql, long id, List<object?[]> rows, SqliteTransaction transaction)
    {
        using var command = Command(sql, transaction);
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var row = new object[reader.FieldCount];
            reader.GetValues(row);
            rows.Add(row);
        }
    }

    private void Insert(string sql, object?[] row, SqliteTransaction transaction)
    {
        using var command = Command(sql, transaction);
        for (var i = 0; i < row.Length; i++)
        {
            command.Parameters.AddWithValue($"${i}", row[i]);
        }

        command.ExecuteNonQuery();
    }

    private void Execute(string sql, long id, SqliteTransaction? transaction, long from = 0, long to = 0)
    {
        using var command = Command(sql, transaction);
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$from", from);
        command.Parameters.AddWithValue("$to", to);
        command.ExecuteNonQuery();
    }

    private SqliteCommand Command(string sql, SqliteTransaction? transaction)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
#pragma warning disable CA2100 // Les textes SQL sont les constantes ci-dessus.
        command.CommandText = sql;
#pragma warning restore CA2100
        return command;
    }
}
