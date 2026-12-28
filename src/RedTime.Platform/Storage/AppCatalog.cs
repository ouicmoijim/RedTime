using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;

namespace RedTime.Platform.Storage;

/// <summary>Apps connues, gardées en mémoire : la base n'est relue qu'au démarrage.</summary>
public sealed class AppCatalog : IAppCatalog
{
    private readonly SqliteConnection _connection;
    private readonly TimeProvider _time;
    private readonly Dictionary<(MatcherType, string), TrackedApp> _byMatcher = new(MatcherComparer.Instance);
    private readonly Dictionary<int, TrackedApp> _bySteamId = [];

    public AppCatalog(SqliteConnection connection, TimeProvider? time = null)
    {
        _connection = connection;
        _time = time ?? TimeProvider.System;
        Load();
    }

    public TrackedApp? Find(MatcherType type, string value) => _byMatcher.GetValueOrDefault((type, value));

    public TrackedApp? FindSteam(int steamAppId) => _bySteamId.GetValueOrDefault(steamAppId);

    public TrackedApp Add(AppDefinition definition)
    {
        using var transaction = _connection.BeginTransaction(deferred: false);
        using var insert = _connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO apps (kind, name, status, steam_appid, created_utc)
            VALUES ($kind, $name, 'tracked', $steam, $created)
            RETURNING id
            """;
        insert.Parameters.AddWithValue("$kind", ToText(definition.Kind));
        insert.Parameters.AddWithValue("$name", definition.Name);
        insert.Parameters.AddWithValue("$steam", (object?)definition.SteamAppId ?? DBNull.Value);
        insert.Parameters.AddWithValue("$created", _time.GetUtcNow().ToUnixTimeSeconds());
        var app = new TrackedApp(
            (long)insert.ExecuteScalar()!, definition.Kind, definition.Name, AppStatus.Tracked, definition.SteamAppId);

        foreach (var matcher in definition.Matchers)
        {
            using var add = _connection.CreateCommand();
            add.Transaction = transaction;
            add.CommandText = "INSERT INTO app_matchers (app_id, type, value) VALUES ($app, $type, $value)";
            add.Parameters.AddWithValue("$app", app.Id);
            add.Parameters.AddWithValue("$type", ToText(matcher.Type));
            add.Parameters.AddWithValue("$value", matcher.Value);
            add.ExecuteNonQuery();
        }

        transaction.Commit();
        Remember(app, definition.Matchers);
        return app;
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
        reader.IsDBNull(first + 4) ? null : reader.GetInt32(first + 4));

    private void Load()
    {
        var apps = new Dictionary<long, TrackedApp>();
        using (var command = _connection.CreateCommand())
        {
            command.CommandText = "SELECT id, kind, name, status, steam_appid FROM apps";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var app = ReadApp(reader, 0);
                apps.Add(app.Id, app);
                Remember(app, []);
            }
        }

        using (var command = _connection.CreateCommand())
        {
            command.CommandText = "SELECT app_id, type, value FROM app_matchers";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var type = reader.GetString(1) switch
                {
                    "package" => MatcherType.Package,
                    "path" => MatcherType.Path,
                    _ => MatcherType.Exe,
                };
                Remember(apps[reader.GetInt64(0)], [new AppMatcher(type, reader.GetString(2))]);
            }
        }
    }

    private void Remember(TrackedApp app, IReadOnlyList<AppMatcher> matchers)
    {
        if (app.SteamAppId is { } steamAppId)
        {
            _bySteamId[steamAppId] = app;
        }

        foreach (var matcher in matchers)
        {
            _byMatcher[(matcher.Type, matcher.Value)] = app;
        }
    }

    private static string ToText(AppKind kind) => kind switch
    {
        AppKind.Game => "game",
        AppKind.Software => "software",
        _ => "emulator",
    };

    private static string ToText(MatcherType type) => type switch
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
