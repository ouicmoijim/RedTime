using Microsoft.Data.Sqlite;
using RedTime.Platform.Storage;

namespace RedTime.Tests.Storage;

public sealed class DatabaseTests : IDisposable
{
    private readonly TempFolder _temp = new();

    private string DatabasePath => _temp.File("redtime.db");

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Une_nouvelle_base_a_toutes_les_tables()
    {
        using var db = Database.Open(DatabasePath);

        Assert.Equal(
            ["active_spans", "app_matchers", "apps", "manual_entries", "sessions", "settings", "title_aliases", "title_rules", "user_group_apps", "user_groups"],
            Column(db, "SELECT name FROM sqlite_schema WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name"));
        Assert.Equal((long)Migrator.Embedded[^1].Version, Scalar(db, "PRAGMA user_version"));
        Assert.Equal("wal", Scalar(db, "PRAGMA journal_mode"));
        Assert.Equal(1L, Scalar(db, "PRAGMA foreign_keys"));
    }

    [Fact]
    public void Les_versions_des_migrations_se_suivent() =>
        Assert.Equal(Enumerable.Range(1, Migrator.Embedded.Count), Migrator.Embedded.Select(m => m.Version));

    [Fact]
    public void Rouvrir_la_base_garde_les_donnees()
    {
        using (var db = Database.Open(DatabasePath))
        {
            var settings = new SettingsStore(db);
            settings.Set("cle", "avant");
            settings.Set("cle", "après");
        }

        using var again = Database.Open(DatabasePath);
        Assert.Equal("après", new SettingsStore(again).Get("cle"));
        Assert.Null(new SettingsStore(again).Get("absente"));
    }

    [Fact]
    public void Seules_les_migrations_manquantes_sont_appliquees()
    {
        using var db = Database.Open(DatabasePath);
        var next = Migrator.Embedded[^1].Version + 1;

        Migrator.Apply(db, [.. Migrator.Embedded, new Migration(next, "CREATE TABLE nouvelle (id INTEGER)")]);

        Assert.Equal((long)next, Scalar(db, "PRAGMA user_version"));
        Assert.Equal(0L, Scalar(db, "SELECT count(*) FROM nouvelle"));
    }

    [Fact]
    public void Une_migration_ratee_ne_laisse_aucune_trace()
    {
        using var db = Database.Open(DatabasePath);
        var version = Migrator.Embedded[^1].Version;

        Assert.Throws<SqliteException>(() => Migrator.Apply(
            db, [.. Migrator.Embedded, new Migration(version + 1, "CREATE TABLE moitie (id INTEGER); ERREUR;")]));

        Assert.Equal((long)version, Scalar(db, "PRAGMA user_version"));
        Assert.Equal(0L, Scalar(db, "SELECT count(*) FROM sqlite_schema WHERE name = 'moitie'"));
    }

    [Fact]
    public void Une_base_plus_recente_est_refusee_sans_etre_modifiee()
    {
        using (var db = Database.Open(DatabasePath))
        {
            Execute(db, "PRAGMA user_version = 999");
        }

        Assert.Throws<InvalidOperationException>(() => Database.Open(DatabasePath));

        using var raw = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        raw.Open();
        Assert.Equal(999L, Scalar(raw, "PRAGMA user_version"));
    }

    [Fact]
    public async Task L_agent_et_la_fenetre_peuvent_creer_la_base_en_meme_temps()
    {
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            using var db = Database.Open(DatabasePath);
            Assert.Equal(0L, Scalar(db, "SELECT count(*) FROM apps"));
        }, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public void Un_second_import_Steam_du_meme_jeu_est_refuse()
    {
        using var db = Database.Open(DatabasePath);
        AddApp(db);
        const string Import = "INSERT INTO manual_entries (app_id, source, dating, seconds, created_utc) VALUES (1, 'steam', 'undated', 60, 0)";
        const string Manual = "INSERT INTO manual_entries (app_id, source, dating, seconds, created_utc) VALUES (1, 'manual', 'undated', 60, 0)";

        Execute(db, Import);
        Execute(db, Manual);
        Execute(db, Manual);

        Assert.Throws<SqliteException>(() => Execute(db, Import));
    }

    [Fact]
    public void Supprimer_une_app_supprime_ses_sessions()
    {
        using var db = Database.Open(DatabasePath);
        AddApp(db);
        Execute(db, "INSERT INTO sessions (app_id, start_utc, last_seen_utc) VALUES (1, 0, 0)");
        Execute(db, "INSERT INTO active_spans (session_id, start_utc) VALUES (1, 0)");

        Execute(db, "DELETE FROM apps");

        Assert.Equal(0L, Scalar(db, "SELECT (SELECT count(*) FROM sessions) + (SELECT count(*) FROM active_spans)"));
    }

    private static void AddApp(SqliteConnection db) =>
        Execute(db, "INSERT INTO apps (kind, name, status, created_utc) VALUES ('game', 'Jeu', 'tracked', 0)");

    private static void Execute(SqliteConnection db, string sql) => Database.Execute(db, sql);

    private static object? Scalar(SqliteConnection db, string sql)
    {
        using var command = new SqliteCommand(sql, db);
        return command.ExecuteScalar();
    }

    private static List<string> Column(SqliteConnection db, string sql)
    {
        using var command = new SqliteCommand(sql, db);
        using var reader = command.ExecuteReader();
        var values = new List<string>();
        while (reader.Read())
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }
}
