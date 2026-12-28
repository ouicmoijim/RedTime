using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;

namespace RedTime.Platform.Storage;

/// <summary>Une app à classer, avec le temps déjà enregistré.</summary>
public sealed record PendingApp(long Id, string Name, string Matcher, TimeSpan Open, TimeSpan Active);

/// <summary>
/// Choix faits par l'utilisateur dans la fenêtre. L'agent doit ensuite recevoir
/// <see cref="InstanceCommand.ConfigChanged"/> : lui seul touche aux sessions.
/// </summary>
public sealed class AppEditor(SqliteConnection connection)
{
    public IReadOnlyList<PendingApp> Pending()
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT a.id, a.name,
              coalesce((SELECT value FROM app_matchers WHERE app_id = a.id ORDER BY id LIMIT 1), ''),
              coalesce((SELECT sum(coalesce(end_utc, last_seen_utc) - start_utc) FROM sessions WHERE app_id = a.id), 0),
              coalesce((SELECT sum(coalesce(p.end_utc, s.last_seen_utc) - p.start_utc)
                        FROM active_spans p JOIN sessions s ON s.id = p.session_id WHERE s.app_id = a.id), 0)
            FROM apps a
            WHERE a.status = 'pending'
            ORDER BY a.created_utc DESC, a.id DESC
            """;
        using var reader = command.ExecuteReader();
        var result = new List<PendingApp>();
        while (reader.Read())
        {
            result.Add(new PendingApp(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                Seconds(reader.GetInt64(3)),
                Seconds(reader.GetInt64(4))));
        }

        return result;
    }

    public IReadOnlyList<TrackedApp> List(AppStatus status, AppKind? kind = null)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {AppCatalog.Columns}
            FROM apps a
            WHERE a.status = $status AND ($kind IS NULL OR a.kind = $kind)
            ORDER BY a.name COLLATE NOCASE
            """;
        command.Parameters.AddWithValue("$status", AppCatalog.ToText(status));
        command.Parameters.AddWithValue("$kind", kind is { } k ? AppCatalog.ToText(k) : DBNull.Value);
        using var reader = command.ExecuteReader();
        var result = new List<TrackedApp>();
        while (reader.Read())
        {
            result.Add(AppCatalog.ReadApp(reader, 0));
        }

        return result;
    }

    /// <summary>Le temps déjà enregistré est conservé.</summary>
    public void Classify(long appId, AppKind kind, string name) => Update(
        "UPDATE apps SET kind = $value, name = $name, status = 'tracked' WHERE id = $id",
        appId,
        AppCatalog.ToText(kind),
        name);

    /// <summary>L'agent effacera le temps provisoire.</summary>
    public void Ignore(long appId) => SetStatus(appId, AppStatus.Ignored);

    public void ProposeAgain(long appId) => SetStatus(appId, AppStatus.Pending);

    /// <param name="mode"><c>null</c> pour suivre le réglage général.</param>
    public void SetCounting(long appId, CountingMode? mode) => Update(
        "UPDATE apps SET counting_mode = $value WHERE id = $id", appId, mode is { } m ? SettingKeys.ToText(m) : DBNull.Value);

    public void SetUsesFolderName(long appId, bool value) =>
        Update("UPDATE apps SET uses_folder_name = $value WHERE id = $id", appId, value ? 1 : 0);

    /// <summary>
    /// Enregistre un émulateur montré par l'utilisateur. Si le programme est déjà connu, il devient un
    /// émulateur et garde son temps.
    /// </summary>
    /// <param name="appId">App déjà connue, trouvée par <see cref="Find"/>.</param>
    /// <param name="pattern">Règle de titre, essayée avant celles déjà présentes.</param>
    public void SaveEmulator(long? appId, ProcessDetails process, string name, string? pattern, bool usesFolderName)
    {
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var matcher = AppResolver.MatcherFor(process);
        command.Parameters.AddWithValue("$type", AppCatalog.ToText(matcher.Type));
        command.Parameters.AddWithValue("$value", matcher.Value);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$folder", usesFolderName ? 1 : 0);
        command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToUnixTimeSeconds());

        var id = appId;
        if (id is null)
        {
            command.CommandText = """
                INSERT INTO apps (kind, name, status, created_utc) VALUES ('emulator', $name, 'tracked', $now) RETURNING id
                """;
            id = (long)command.ExecuteScalar()!;
            command.Parameters.AddWithValue("$id", id);
            command.CommandText = "INSERT INTO app_matchers (app_id, type, value) VALUES ($id, $type, $value)";
            command.ExecuteNonQuery();
        }
        else
        {
            command.Parameters.AddWithValue("$id", id);
        }

        command.CommandText = """
            UPDATE apps SET kind = 'emulator', name = $name, status = 'tracked', uses_folder_name = $folder WHERE id = $id
            """;
        command.ExecuteNonQuery();

        if (pattern is not null)
        {
            command.Parameters.AddWithValue("$pattern", pattern);
            command.CommandText = """
                DELETE FROM title_rules WHERE emulator_app_id = $id AND pattern = $pattern;
                INSERT INTO title_rules (emulator_app_id, pattern, priority)
                SELECT $id, $pattern, coalesce(max(priority), 0) + 1 FROM title_rules WHERE emulator_app_id = $id;
                """;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    /// <summary>App à laquelle appartient un programme, avec les mêmes priorités que l'agent.</summary>
    public TrackedApp? Find(ProcessDetails process)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {AppCatalog.Columns}
            FROM app_matchers m
            JOIN apps a ON a.id = m.app_id
            WHERE (m.type = 'package' AND m.value = $package)
               OR (m.type = 'path' AND m.value = $path)
               OR (m.type = 'exe' AND m.value = $exe)
            ORDER BY CASE m.type WHEN 'package' THEN 0 WHEN 'path' THEN 1 ELSE 2 END
            LIMIT 1
            """;
        command.Parameters.AddWithValue("$package", (object?)process.PackageFamilyName ?? DBNull.Value);
        command.Parameters.AddWithValue("$path", (object?)process.Path ?? DBNull.Value);
        command.Parameters.AddWithValue("$exe", process.ExeName);
        using var reader = command.ExecuteReader();
        return reader.Read() ? AppCatalog.ReadApp(reader, 0) : null;
    }

    private void SetStatus(long appId, AppStatus status) =>
        Update("UPDATE apps SET status = $value WHERE id = $id", appId, AppCatalog.ToText(status));

    private void Update(string sql, long appId, object value, string? name = null)
    {
        using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Les textes SQL sont les constantes ci-dessus.
        command.CommandText = sql;
#pragma warning restore CA2100
        command.Parameters.AddWithValue("$id", appId);
        command.Parameters.AddWithValue("$value", value);
        if (name is not null)
        {
            command.Parameters.AddWithValue("$name", name);
        }

        command.ExecuteNonQuery();
    }

    private static TimeSpan Seconds(long value) => TimeSpan.FromSeconds(Math.Max(0, value));
}
