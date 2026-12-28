using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;

namespace RedTime.Platform.Storage;

/// <summary>Apps connues, gardées en mémoire : la base n'est relue qu'au démarrage et après un changement de réglage.</summary>
public sealed class AppCatalog : IAppCatalog
{
    /// <summary>Colonnes attendues par <see cref="ReadApp"/>, pour une table <c>apps</c> nommée <c>a</c>.</summary>
    internal const string Columns = "a.id, a.kind, a.name, a.status, a.steam_appid, a.counting_mode, a.uses_folder_name";

    private readonly SqliteConnection _connection;
    private readonly TimeProvider _time;
    private readonly Dictionary<(MatcherType, string), TrackedApp> _byMatcher = new(MatcherComparer.Instance);
    private readonly Dictionary<int, TrackedApp> _bySteamId = [];
    private readonly Dictionary<string, TrackedApp> _games = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<long, List<string>> _patterns = [];
    private readonly Dictionary<long, string> _paths = [];

    public AppCatalog(SqliteConnection connection, TimeProvider? time = null)
    {
        _connection = connection;
        _time = time ?? TimeProvider.System;
        Reload();
    }

    public TrackedApp? Find(MatcherType type, string value) => _byMatcher.GetValueOrDefault((type, value));

    public TrackedApp? FindSteam(int steamAppId) => _bySteamId.GetValueOrDefault(steamAppId);

    public TrackedApp Add(AppDefinition definition) => Add(definition, null);

    private TrackedApp Add(AppDefinition definition, string? title)
    {
        using var transaction = _connection.BeginTransaction(deferred: false);
        using var insert = _connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO apps (kind, name, status, steam_appid, created_utc)
            VALUES ($kind, $name, $status, $steam, $created)
            RETURNING id
            """;
        insert.Parameters.AddWithValue("$kind", ToText(definition.Kind));
        insert.Parameters.AddWithValue("$name", definition.Name);
        insert.Parameters.AddWithValue("$status", ToText(definition.Status));
        insert.Parameters.AddWithValue("$steam", (object?)definition.SteamAppId ?? DBNull.Value);
        insert.Parameters.AddWithValue("$created", _time.GetUtcNow().ToUnixTimeSeconds());
        var app = new TrackedApp(
            (long)insert.ExecuteScalar()!, definition.Kind, definition.Name, definition.Status, definition.SteamAppId);

        foreach (var matcher in definition.Matchers)
        {
            using var add = _connection.CreateCommand();
            add.Transaction = transaction;

            // Un préréglage peut citer un programme que l'utilisateur a déjà classé lui-même : son choix reste.
            add.CommandText = "INSERT OR IGNORE INTO app_matchers (app_id, type, value) VALUES ($app, $type, $value)";
            add.Parameters.AddWithValue("$app", app.Id);
            add.Parameters.AddWithValue("$type", ToText(matcher.Type));
            add.Parameters.AddWithValue("$value", matcher.Value);
            add.ExecuteNonQuery();
        }

        for (var i = 0; i < definition.TitlePatterns.Count; i++)
        {
            using var add = _connection.CreateCommand();
            add.Transaction = transaction;
            add.CommandText = "INSERT INTO title_rules (emulator_app_id, pattern, priority) VALUES ($app, $pattern, $priority)";
            add.Parameters.AddWithValue("$app", app.Id);
            add.Parameters.AddWithValue("$pattern", definition.TitlePatterns[i]);
            add.Parameters.AddWithValue("$priority", -i);
            add.ExecuteNonQuery();
        }

        if (title is not null)
        {
            // Ce titre restera relié au jeu même si l'utilisateur le renomme.
            using var add = _connection.CreateCommand();
            add.Transaction = transaction;
            add.CommandText = "INSERT OR REPLACE INTO title_aliases (raw_title, game_app_id) VALUES ($title, $app)";
            add.Parameters.AddWithValue("$title", title);
            add.Parameters.AddWithValue("$app", app.Id);
            add.ExecuteNonQuery();
        }

        transaction.Commit();
        Remember(app, definition.Matchers);
        if (definition.TitlePatterns.Count > 0)
        {
            _patterns[app.Id] = [.. definition.TitlePatterns];
        }

        return app;
    }

    public IReadOnlyList<string> TitlePatterns(long emulatorId) => _patterns.GetValueOrDefault(emulatorId) ?? [];

    public TrackedApp FindOrAddGame(string name) =>
        _games.GetValueOrDefault(name) ?? Add(new AppDefinition(AppKind.Game, name, null, []), name);

    public void NotePath(long appId, string path)
    {
        if (_paths.GetValueOrDefault(appId) == path)
        {
            return;
        }

        using var command = _connection.CreateCommand();
        command.CommandText = "UPDATE apps SET exe_path = $path WHERE id = $id";
        command.Parameters.AddWithValue("$path", path);
        command.Parameters.AddWithValue("$id", appId);
        command.ExecuteNonQuery();
        _paths[appId] = path;
    }

    /// <summary>Relit tout, après un changement fait dans la fenêtre.</summary>
    public void Reload()
    {
        _byMatcher.Clear();
        _bySteamId.Clear();
        _games.Clear();
        _patterns.Clear();
        _paths.Clear();
        Load();
    }

    internal static TrackedApp ReadApp(SqliteDataReader reader, int first) => new(
        reader.GetInt64(first),
        reader.GetString(first + 1) switch
        {
            "game" => AppKind.Game,
            "software" => AppKind.Software,
            _ => AppKind.Emulator,
        },
        reader.GetString(first + 2),
        reader.GetString(first + 3) switch
        {
            "tracked" => AppStatus.Tracked,
            "pending" => AppStatus.Pending,
            _ => AppStatus.Ignored,
        },
        reader.IsDBNull(first + 4) ? null : reader.GetInt32(first + 4))
    {
        Counting = reader.IsDBNull(first + 5) ? null : SettingKeys.ParseMode(reader.GetString(first + 5)),
        UsesFolderName = reader.GetBoolean(first + 6),
    };

    internal static AppMatcher ReadMatcher(SqliteDataReader reader, int first) => new(
        reader.GetString(first) switch
        {
            "package" => MatcherType.Package,
            "path" => MatcherType.Path,
            _ => MatcherType.Exe,
        },
        reader.GetString(first + 1));

    internal static string ToText(AppKind kind) => kind switch
    {
        AppKind.Game => "game",
        AppKind.Software => "software",
        _ => "emulator",
    };

    internal static string ToText(AppStatus status) => status switch
    {
        AppStatus.Tracked => "tracked",
        AppStatus.Pending => "pending",
        _ => "ignored",
    };

    private void Load()
    {
        var apps = new Dictionary<long, TrackedApp>();
        using (var command = _connection.CreateCommand())
        {
            command.CommandText = $"SELECT a.exe_path, {Columns} FROM apps a WHERE a.merged_into IS NULL ORDER BY a.id";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var app = ReadApp(reader, 1);
                apps.Add(app.Id, app);
                Remember(app, []);
                if (!reader.IsDBNull(0))
                {
                    _paths[app.Id] = reader.GetString(0);
                }
            }
        }

        using (var command = _connection.CreateCommand())
        {
            // Deux jeux Steam fusionnés : le second numéro mène à la fiche gardée.
            command.CommandText = "SELECT steam_appid, merged_into FROM apps WHERE merged_into IS NOT NULL AND steam_appid IS NOT NULL";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                _bySteamId[reader.GetInt32(0)] = apps[reader.GetInt64(1)];
            }
        }

        using (var command = _connection.CreateCommand())
        {
            command.CommandText = "SELECT app_id, type, value FROM app_matchers";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                Remember(apps[reader.GetInt64(0)], [ReadMatcher(reader, 1)]);
            }
        }

        using (var command = _connection.CreateCommand())
        {
            command.CommandText = "SELECT raw_title, game_app_id FROM title_aliases";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                _games[reader.GetString(0)] = apps[reader.GetInt64(1)];
            }
        }

        using (var command = _connection.CreateCommand())
        {
            command.CommandText = "SELECT emulator_app_id, pattern FROM title_rules ORDER BY priority DESC, id";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var id = reader.GetInt64(0);
                if (!_patterns.TryGetValue(id, out var patterns))
                {
                    _patterns[id] = patterns = [];
                }

                patterns.Add(reader.GetString(1));
            }
        }
    }

    private void Remember(TrackedApp app, IReadOnlyList<AppMatcher> matchers)
    {
        if (app.SteamAppId is { } steamAppId)
        {
            _bySteamId[steamAppId] = app;
        }

        // Le même jeu sur Steam et dans un émulateur garde une seule fiche.
        if (app.Kind == AppKind.Game)
        {
            _games.TryAdd(AppName.Clean(app.Name), app);
        }

        foreach (var matcher in matchers)
        {
            _byMatcher[(matcher.Type, matcher.Value)] = app;
        }
    }

    internal static string ToText(MatcherType type) => type switch
    {
        MatcherType.Package => "package",
        MatcherType.Path => "path",
        _ => "exe",
    };

    private sealed class MatcherComparer : IEqualityComparer<(MatcherType Type, string Value)>
    {
        public static readonly MatcherComparer Instance = new();

        public bool Equals((MatcherType Type, string Value) x, (MatcherType Type, string Value) y) =>
            x.Type == y.Type && x.Value.Equals(y.Value, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((MatcherType Type, string Value) obj) =>
            HashCode.Combine(obj.Type, obj.Value.GetHashCode(StringComparison.OrdinalIgnoreCase));
    }
}
