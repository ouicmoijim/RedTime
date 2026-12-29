using Microsoft.Data.Sqlite;
using RedTime.Core.Statistics;

namespace RedTime.Platform.Storage;

/// <summary>Groupes de l'utilisateur. L'agent ne s'en sert pas.</summary>
public sealed class GroupStore(SqliteConnection connection)
{
    public IReadOnlyList<AppGroup> All()
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT g.id, g.name, m.app_id, g.adds_games
            FROM user_groups g
            LEFT JOIN (user_group_apps m JOIN apps a ON a.id = m.app_id AND a.status = 'tracked') ON m.group_id = g.id
            ORDER BY g.name COLLATE NOCASE, g.id
            """;
        using var reader = command.ExecuteReader();
        var result = new List<AppGroup>();
        var apps = new HashSet<long>();
        while (reader.Read())
        {
            if (result.Count == 0 || result[^1].Id != reader.GetInt64(0))
            {
                apps = [];
                result.Add(new AppGroup(reader.GetInt64(0), reader.GetString(1), apps) { AddsGames = reader.GetBoolean(3) });
            }

            if (!reader.IsDBNull(2))
            {
                apps.Add(reader.GetInt64(2));
            }
        }

        return result;
    }

    /// <returns><c>null</c> si un groupe porte déjà ce nom.</returns>
    public long? Create(string name, IEnumerable<long> appIds)
    {
        using var transaction = connection.BeginTransaction(deferred: false);
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = "INSERT OR IGNORE INTO user_groups (name, created_utc) VALUES ($name, $now) RETURNING id";
        insert.Parameters.AddWithValue("$name", name);
        insert.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        if (insert.ExecuteScalar() is not long id)
        {
            return null;
        }

        foreach (var appId in appIds)
        {
            Execute("INSERT OR IGNORE INTO user_group_apps (group_id, app_id) VALUES ($group, $app)", id, appId, transaction: transaction);
        }

        transaction.Commit();
        return id;
    }

    /// <returns>Faux si un autre groupe porte déjà ce nom.</returns>
    public bool Rename(long groupId, string name) =>
        Execute("UPDATE OR IGNORE user_groups SET name = $name WHERE id = $group", groupId, name: name) > 0;

    /// <summary>Vrai : les jeux reconnus à partir de maintenant y entrent d'eux-mêmes.</summary>
    public void SetAddsGames(long groupId, bool value) =>
        Execute("UPDATE user_groups SET adds_games = $app WHERE id = $group", groupId, value ? 1 : 0);

    /// <summary>Les apps et leur temps restent.</summary>
    public void Delete(long groupId) => Execute("DELETE FROM user_groups WHERE id = $group", groupId);

    public void Set(long groupId, long appId, bool isMember) => Execute(
        isMember
            ? "INSERT OR IGNORE INTO user_group_apps (group_id, app_id) VALUES ($group, $app)"
            : "DELETE FROM user_group_apps WHERE group_id = $group AND app_id = $app",
        groupId,
        appId);

    private int Execute(string sql, long groupId, long appId = 0, string name = "", SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
#pragma warning disable CA2100 // Les textes SQL sont les constantes ci-dessus.
        command.CommandText = sql;
#pragma warning restore CA2100
        command.Parameters.AddWithValue("$group", groupId);
        command.Parameters.AddWithValue("$app", appId);
        command.Parameters.AddWithValue("$name", name);
        return command.ExecuteNonQuery();
    }
}
