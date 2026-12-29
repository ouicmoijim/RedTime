using Microsoft.Data.Sqlite;
using RedTime.Core.Tracking;

namespace RedTime.Platform.Storage;

/// <summary>
/// Enregistre ce que décide le moteur. Si la base est occupée, les événements attendent en mémoire
/// l'essai suivant : aucun n'est perdu.
/// </summary>
public sealed class SessionRecorder(SqliteConnection connection)
{
    private readonly List<TrackerEvent> _pending = [];
    private Dictionary<long, OpenSession> _open = [];

    public bool HasPending => _pending.Count > 0;

    /// <summary>
    /// Ferme les sessions laissées ouvertes par un plantage, au dernier moment où RedTime était vivant.
    /// </summary>
    public void Recover()
    {
        using var transaction = connection.BeginTransaction(deferred: false);
        Database.Execute(
            connection,
            """
            UPDATE active_spans
            SET end_utc = max(start_utc, (SELECT last_seen_utc FROM sessions WHERE id = session_id))
            WHERE end_utc IS NULL;
            UPDATE sessions SET end_utc = max(start_utc, last_seen_utc) WHERE end_utc IS NULL;
            """,
            transaction);
        transaction.Commit();
    }

    /// <summary>Applique aux sessions ce que l'utilisateur a choisi : apps ignorées et apps fusionnées.</summary>
    public void ApplyChoices()
    {
        // Une session encore ouverte sera effacée la prochaine fois, une fois fermée.
        // Celles d'une app fusionnée entre-temps vont à l'app gardée.
        using var transaction = connection.BeginTransaction(deferred: false);
        Database.Execute(
            connection,
            """
            UPDATE sessions SET app_id = (SELECT merged_into FROM apps WHERE id = app_id)
            WHERE app_id IN (SELECT id FROM apps WHERE merged_into IS NOT NULL);
            DELETE FROM sessions
            WHERE end_utc IS NOT NULL
              AND app_id IN (SELECT id FROM apps WHERE status = 'ignored' AND merged_into IS NULL AND removed_from IS NULL);
            """,
            transaction);
        transaction.Commit();
    }

    public void Enqueue(IReadOnlyList<TrackerEvent> events) => _pending.AddRange(events);

    /// <summary>Écrit tout ce qui attend, ou rien du tout en cas d'erreur.</summary>
    public void Flush()
    {
        if (_pending.Count == 0)
        {
            return;
        }

        var open = new Dictionary<long, OpenSession>(_open);
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            foreach (var e in _pending)
            {
                Apply(e, open, transaction);
            }

            var latest = _pending[^1].Utc.ToUnixTimeSeconds();
            foreach (var session in open.Values)
            {
                Run(transaction, "UPDATE sessions SET last_seen_utc = max(last_seen_utc, $utc) WHERE id = $id", session.Id, latest);
            }

            transaction.Commit();
        }

        _open = open;
        _pending.Clear();
    }

    private void Apply(TrackerEvent e, Dictionary<long, OpenSession> open, SqliteTransaction transaction)
    {
        var utc = e.Utc.ToUnixTimeSeconds();
        switch (e.Type)
        {
            case TrackerEventType.SessionOpened:
                open[e.AppId] = new OpenSession(Insert(
                    transaction,
                    "INSERT INTO sessions (app_id, start_utc, last_seen_utc, host_app_id) VALUES ($id, $utc, $utc, $host) RETURNING id",
                    e.AppId,
                    utc,
                    e.HostId));
                break;

            case TrackerEventType.ActiveOpened:
                var session = open[e.AppId];
                open[e.AppId] = session with
                {
                    ActiveId = Insert(
                        transaction,
                        "INSERT INTO active_spans (session_id, start_utc) VALUES ($id, $utc) RETURNING id",
                        session.Id,
                        utc),
                };
                break;

            case TrackerEventType.ActiveClosed:
                var active = open[e.AppId];
                Run(transaction, "UPDATE active_spans SET end_utc = $utc WHERE id = $id", active.ActiveId, utc);
                Run(transaction, "DELETE FROM active_spans WHERE id = $id AND end_utc <= start_utc", active.ActiveId, null);
                open[e.AppId] = active with { ActiveId = 0 };
                break;

            case TrackerEventType.SessionClosed:
                open.Remove(e.AppId, out var closed);
                Run(transaction, "UPDATE sessions SET end_utc = $utc, last_seen_utc = $utc WHERE id = $id", closed.Id, utc);
                Run(transaction, "DELETE FROM sessions WHERE id = $id AND end_utc <= start_utc", closed.Id, null);
                break;
        }
    }

    private long Insert(SqliteTransaction transaction, string sql, long id, long utc, long? hostId = null)
    {
        using var command = Command(transaction, sql, id, utc);
        command.Parameters.AddWithValue("$host", (object?)hostId ?? DBNull.Value);
        return (long)command.ExecuteScalar()!;
    }

    private void Run(SqliteTransaction transaction, string sql, long id, long? utc)
    {
        using var command = Command(transaction, sql, id, utc);
        command.ExecuteNonQuery();
    }

    private SqliteCommand Command(SqliteTransaction transaction, string sql, long id, long? utc)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
#pragma warning disable CA2100 // Les textes SQL sont les constantes ci-dessus.
        command.CommandText = sql;
#pragma warning restore CA2100
        command.Parameters.AddWithValue("$id", id);
        if (utc is { } value)
        {
            command.Parameters.AddWithValue("$utc", value);
        }

        return command;
    }

    private readonly record struct OpenSession(long Id, long ActiveId = 0);
}
