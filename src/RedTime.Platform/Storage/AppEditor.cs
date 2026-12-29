using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;

namespace RedTime.Platform.Storage;

/// <summary>Une app à classer, avec le temps déjà enregistré.</summary>
/// <param name="Kind">Ce que RedTime propose.</param>
public sealed record PendingApp(long Id, string Name, AppKind Kind, string Matcher, TimeSpan Open, TimeSpan Active);

/// <summary>Une app retirée du compteur, avec le temps gardé.</summary>
public sealed record RemovedApp(long Id, string Name, TimeSpan Kept);

/// <summary>Classement d'une app avant un choix, pour pouvoir l'annuler.</summary>
public sealed record AppChoice(long Id, string Name, AppStatus Status)
{
    internal string Kind { get; init; } = string.Empty;

    internal string? RemovedFrom { get; init; }
}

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
                        FROM active_spans p JOIN sessions s ON s.id = p.session_id WHERE s.app_id = a.id), 0),
              a.kind, a.exe_path
            FROM apps a
            WHERE a.status = 'pending'
            ORDER BY a.created_utc DESC, a.id DESC
            """;
        using var reader = command.ExecuteReader();
        var result = new List<PendingApp>();
        while (reader.Read())
        {
            var isGame = reader.GetString(5) == "game" || (!reader.IsDBNull(6) && GameFolder.LooksLikeGame(reader.GetString(6)));
            result.Add(new PendingApp(
                reader.GetInt64(0),
                reader.GetString(1),
                isGame ? AppKind.Game : AppKind.Software,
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
            WHERE a.status = $status AND a.merged_into IS NULL AND ($kind IS NULL OR a.kind = $kind)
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
        "UPDATE apps SET kind = $value, name = $name, status = 'tracked', removed_from = NULL WHERE id = $id",
        appId,
        AppCatalog.ToText(kind),
        name);

    public void Rename(long appId, string name) => Update("UPDATE apps SET name = $value WHERE id = $id", appId, name);

    /// <summary>
    /// Donne à <paramref name="keptId"/> tout le temps, les programmes et les groupes de l'autre app, qui
    /// disparaît. Aucune durée n'est changée : la somme des deux temps est exactement conservée.
    /// </summary>
    public void Merge(long keptId, TrackedApp other)
    {
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.Parameters.AddWithValue("$kept", keptId);
        command.Parameters.AddWithValue("$other", other.Id);
        command.Parameters.AddWithValue("$name", AppName.Clean(other.Name));
        command.Parameters.AddWithValue("$steam", (object?)other.SteamAppId ?? DBNull.Value);
        command.CommandText = """
            UPDATE sessions SET app_id = $kept WHERE app_id = $other;
            UPDATE app_matchers SET app_id = $kept WHERE app_id = $other;
            UPDATE title_aliases SET game_app_id = $kept WHERE game_app_id = $other;
            INSERT OR IGNORE INTO user_group_apps (group_id, app_id) SELECT group_id, $kept FROM user_group_apps WHERE app_id = $other;
            DELETE FROM user_group_apps WHERE app_id = $other;

            -- Une app n'a qu'un import Steam : les deux s'additionnent.
            UPDATE manual_entries
            SET seconds = seconds + (SELECT seconds FROM manual_entries WHERE app_id = $other AND source = 'steam')
            WHERE app_id = $kept AND source = 'steam'
              AND EXISTS (SELECT 1 FROM manual_entries WHERE app_id = $other AND source = 'steam');
            DELETE FROM manual_entries
            WHERE app_id = $other AND source = 'steam'
              AND EXISTS (SELECT 1 FROM manual_entries WHERE app_id = $kept AND source = 'steam');
            UPDATE manual_entries SET app_id = $kept WHERE app_id = $other;

            UPDATE apps SET merged_into = $kept WHERE merged_into = $other;
            UPDATE apps SET status = 'ignored', merged_into = $kept,
              steam_appid = CASE WHEN (SELECT steam_appid FROM apps WHERE id = $kept) IS NULL THEN NULL ELSE steam_appid END
            WHERE id = $other;
            UPDATE apps SET steam_appid = $steam WHERE id = $kept AND steam_appid IS NULL;
            """;
        command.ExecuteNonQuery();

        if (other.Kind == AppKind.Game)
        {
            // Un émulateur qui montre l'ancien nom mène désormais à l'app gardée.
            command.CommandText = "INSERT OR IGNORE INTO title_aliases (raw_title, game_app_id) VALUES ($name, $kept)";
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    /// <summary>Image choisie par l'utilisateur, dans le dossier d'icônes, ou <c>null</c> pour celle du programme.</summary>
    public void SetIcon(long appId, string? fileName) =>
        Update("UPDATE apps SET icon_file = $value WHERE id = $id", appId, (object?)fileName ?? DBNull.Value);

    /// <summary>Où trouver l'image de chaque app suivie : choisie par l'utilisateur, ou dans le programme.</summary>
    public IReadOnlyDictionary<long, (string? IconFile, string? ExePath)> IconSources()
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, icon_file, exe_path FROM apps WHERE merged_into IS NULL";
        using var reader = command.ExecuteReader();
        var result = new Dictionary<long, (string? IconFile, string? ExePath)>();
        while (reader.Read())
        {
            result.Add(
                reader.GetInt64(0),
                (reader.IsDBNull(1) ? null : reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2)));
        }

        return result;
    }

    /// <summary>Sujet de chaque app que RedTime connaissait d'avance.</summary>
    public IReadOnlyDictionary<long, AppTopic> Topics()
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT app_id, type, value FROM app_matchers";
        using var reader = command.ExecuteReader();
        var result = new Dictionary<long, AppTopic>();
        while (reader.Read())
        {
            if (Presets.TopicOf(AppCatalog.ReadMatcher(reader, 1)) is { } topic)
            {
                result.TryAdd(reader.GetInt64(0), topic);
            }
        }

        return result;
    }

    /// <summary>Pour de bon : le temps ajouté est effacé ici, et l'agent effacera les sessions.</summary>
    public void Erase(long appId) => Update(
        "UPDATE apps SET status = $value, removed_from = NULL WHERE id = $id; DELETE FROM manual_entries WHERE app_id = $id;",
        appId,
        AppCatalog.ToText(AppStatus.Ignored));

    /// <summary>L'app n'est plus comptée ni montrée, mais son temps est gardé.</summary>
    public void Remove(long appId) => Update(
        "UPDATE apps SET removed_from = status, status = $value WHERE id = $id AND status <> $value",
        appId,
        AppCatalog.ToText(AppStatus.Ignored));

    /// <summary>L'app redevient ce qu'elle était, avec le temps gardé. Ignorée pour de bon, elle est à classer.</summary>
    public void BringBack(long appId) => Update(
        "UPDATE apps SET status = coalesce(removed_from, $value), removed_from = NULL WHERE id = $id AND status = 'ignored'",
        appId,
        AppCatalog.ToText(AppStatus.Pending));

    public IReadOnlyList<RemovedApp> Removed()
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT a.id, a.name,
              CASE WHEN a.removed_from IS NULL THEN 0 ELSE
                coalesce((SELECT sum(coalesce(end_utc, last_seen_utc) - start_utc) FROM sessions WHERE app_id = a.id), 0)
                + coalesce((SELECT sum(seconds) FROM manual_entries WHERE app_id = a.id), 0) END
            FROM apps a
            WHERE a.status = 'ignored' AND a.merged_into IS NULL
            ORDER BY a.name COLLATE NOCASE
            """;
        using var reader = command.ExecuteReader();
        var result = new List<RemovedApp>();
        while (reader.Read())
        {
            result.Add(new RemovedApp(reader.GetInt64(0), reader.GetString(1), Seconds(reader.GetInt64(2))));
        }

        return result;
    }

    /// <returns><c>null</c> si l'app n'existe plus.</returns>
    public AppChoice? ChoiceOf(long appId, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT {AppCatalog.Columns}, a.removed_from FROM apps a WHERE a.id = $id AND a.merged_into IS NULL";
        command.Parameters.AddWithValue("$id", appId);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        var app = AppCatalog.ReadApp(reader, 0);
        var removedFrom = reader.IsDBNull(reader.FieldCount - 1) ? null : reader.GetString(reader.FieldCount - 1);
        return new AppChoice(appId, app.Name, app.Status) { Kind = AppCatalog.ToText(app.Kind), RemovedFrom = removedFrom };
    }

    /// <summary>Annule un classement. Le temps enregistré entre-temps reste à l'app.</summary>
    public void Undo(AppChoice choice)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE apps SET kind = $kind, name = $name, status = $status, removed_from = $removed
            WHERE id = $id AND merged_into IS NULL
            """;
        command.Parameters.AddWithValue("$id", choice.Id);
        command.Parameters.AddWithValue("$kind", choice.Kind);
        command.Parameters.AddWithValue("$name", choice.Name);
        command.Parameters.AddWithValue("$status", AppCatalog.ToText(choice.Status));
        command.Parameters.AddWithValue("$removed", (object?)choice.RemovedFrom ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    /// <summary>App que RedTime n'a jamais vue, ajoutée à la main. Une app suivie du même nom est reprise.</summary>
    public long FindOrAdd(string name, AppKind kind)
    {
        var known = List(AppStatus.Tracked)
            .Where(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(a => a.Kind == kind)
            .FirstOrDefault();
        if (known is not null)
        {
            return known.Id;
        }

        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO apps (kind, name, status, created_utc) VALUES ($kind, $name, 'tracked', unixepoch()) RETURNING id";
        command.Parameters.AddWithValue("$kind", AppCatalog.ToText(kind));
        command.Parameters.AddWithValue("$name", name);
        return (long)command.ExecuteScalar()!;
    }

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
               OR (m.type = 'exe' AND m.value IN ($exe, $pattern))
            ORDER BY CASE m.type WHEN 'package' THEN 0 WHEN 'path' THEN 1 ELSE 2 END
            LIMIT 1
            """;
        command.Parameters.AddWithValue("$package", (object?)process.PackageFamilyName ?? DBNull.Value);
        command.Parameters.AddWithValue("$path", (object?)process.Path ?? DBNull.Value);
        command.Parameters.AddWithValue("$exe", process.ExeName);
        command.Parameters.AddWithValue("$pattern", (object?)Presets.PatternOf(process.ExeName) ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        return reader.Read() ? AppCatalog.ReadApp(reader, 0) : null;
    }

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
