using System.Text;
using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform;
using RedTime.Platform.Steam;
using RedTime.Platform.Storage;

namespace RedTime.Tests.Storage;

/// <summary>Temps ajouté à la main, import Steam et apps retirées du compteur.</summary>
public sealed class AddedTimeTests : IDisposable
{
    private static readonly TimeZoneInfo s_zone = TimeZoneInfo.FindSystemTimeZoneById("America/Toronto");
    private static readonly DateOnly s_day = new(2026, 12, 28);
    private static readonly DateTimeOffset s_now = Interval.ToUtc(new DateTime(2026, 12, 28, 23, 0, 0), s_zone);

    private readonly TempFolder _temp = new();
    private readonly SqliteConnection _db;
    private readonly AppCatalog _catalog;
    private readonly AppEditor _apps;
    private readonly ManualEntryStore _entries;
    private readonly SteamImporter _steam;
    private readonly TrackedApp _game;

    public AddedTimeTests()
    {
        _db = Database.Open(_temp.File("redtime.db"));
        _catalog = new AppCatalog(_db);
        _apps = new AppEditor(_db);
        _entries = new ManualEntryStore(_db);
        _steam = new SteamImporter(_db, _apps);
        _game = _catalog.Add(new AppDefinition(AppKind.Game, "Jeu", 42, []));
    }

    public void Dispose()
    {
        _db.Dispose();
        _temp.Dispose();
    }

    [Fact]
    public void Le_temps_ajoute_se_relit_se_modifie_et_se_supprime()
    {
        var exact = new ManualTime(_game.Id, ManualDating.Exact, 3600) { Start = s_now.AddHours(-5).ToUnixTimeSeconds() };
        var range = new ManualTime(_game.Id, ManualDating.Range, 7200) { From = s_day.AddDays(-9), To = s_day };
        _entries.Add(exact);
        _entries.Add(range);

        Assert.Equal([range, exact], _entries.List().Select(e => e.Time));

        var first = _entries.List()[1];
        var undated = new ManualTime(_game.Id, ManualDating.Undated, 60);
        _entries.Change(first.Id, undated);
        Assert.Equal(undated, _entries.List(_game.Id)[1].Time);

        _entries.Restore(first);
        Assert.Contains(first, _entries.List());

        _entries.Delete(first.Id);
        Assert.Equal([range], _entries.List().Select(e => e.Time));

        _entries.Restore(first);
        Assert.Equal(2, _entries.List().Count);
        Assert.Contains(first, _entries.List());
    }

    [Fact]
    public void Le_temps_non_date_n_est_que_dans_depuis_toujours()
    {
        AddSession(_game.Id, hoursAgo: 3, seconds: 600);
        _entries.Add(new ManualTime(_game.Id, ManualDating.Undated, 360_000));

        foreach (var kind in new[] { PeriodKind.Day, PeriodKind.Week, PeriodKind.Month, PeriodKind.Year })
        {
            var result = Compute(Period.Containing(kind, s_day));
            Assert.Equal((600, 0), (result.Total.TotalSeconds, result.Added.TotalSeconds));
        }

        var all = Compute(new Period(PeriodKind.All, s_day.AddDays(-1), s_day));
        Assert.Equal((360_600, 360_000, 360_000), (all.Total.TotalSeconds, all.Added.TotalSeconds, all.Undated.TotalSeconds));
        Assert.Equal(360_000, Assert.Single(all.Apps).Added.TotalSeconds);
        Assert.Equal(0, all.Buckets.Sum(b => b.AddedGames.TotalSeconds));
    }

    [Fact]
    public void Chaque_barre_connait_sa_part_de_temps_ajoute()
    {
        AddSession(_game.Id, hoursAgo: 3, seconds: 600);
        var time = new ManualTime(_game.Id, ManualDating.Range, 7 * 3600) { From = s_day, To = s_day.AddDays(6) };
        _entries.Add(time);

        var week = Compute(Period.Containing(PeriodKind.Week, s_day));

        Assert.Equal(Enumerable.Repeat(3600.0, 7), week.Buckets.Select(b => b.AddedGames.TotalSeconds));
        Assert.Equal(4200, week.Buckets[0].Games.TotalSeconds);
        Assert.Equal(7 * 3600, week.Added.TotalSeconds);
        Assert.Equal(3600, time.Within(Interval.ForDay(s_day.AddDays(2), s_zone), s_zone).TotalSeconds, 3);
        Assert.Equal(TimeSpan.Zero, time.Within(Interval.ForDay(s_day.AddDays(9), s_zone), s_zone));
    }

    [Theory]
    [InlineData("2 h 30", 9000)]
    [InlineData("2h30", 9000)]
    [InlineData(" 2:05 ", 7500)]
    [InlineData("90 min", 5400)]
    [InlineData("45m", 2700)]
    [InlineData("1,5 h", 5400)]
    [InlineData("1.5", 5400)]
    [InlineData("120", 432_000)]
    [InlineData("1 250 h", 4_500_000)]
    [InlineData("3 hours 20 minutes", 12_000)]
    [InlineData("3 heures", 10_800)]
    [InlineData("0 h 01 min", 60)]
    public void Une_duree_s_ecrit_de_plusieurs_facons(string text, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), DurationText.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("2 h 75")]
    [InlineData("2:5")]
    [InlineData("-3 h")]
    [InlineData("h")]
    public void Un_texte_qui_n_est_pas_une_duree_est_refuse(string text) => Assert.Null(DurationText.Parse(text));

    [Fact]
    public void Apres_un_import_le_total_egale_celui_de_steam()
    {
        AddSession(_game.Id, hoursAgo: 10, seconds: 3600);
        AddSession(_game.Id, hoursAgo: 1, seconds: null);
        SteamPlaytime[] titles = [new(42, "Jeu", AppKind.Game, TimeSpan.FromHours(100)), new(7, "Autre", AppKind.Game, TimeSpan.FromHours(2))];

        _steam.Apply(_steam.Plan(titles));

        Assert.Equal(TimeSpan.FromHours(100), Total("Jeu") - TimeSpan.FromHours(1));
        Assert.Equal(TimeSpan.FromHours(2), Total("Autre"));

        // Un second import ne change rien.
        Assert.All(_steam.Plan(titles), l => Assert.True(l.IsUpToDate));
        _steam.Apply(_steam.Plan(titles));
        Assert.Equal(TimeSpan.FromHours(101), Total("Jeu"));
        Assert.Equal(2, _entries.List().Count);

        // Joué depuis : RedTime et Steam avancent ensemble.
        AddSession(_game.Id, hoursAgo: 5, seconds: 7200);
        titles[0] = titles[0] with { Played = TimeSpan.FromHours(102) };
        var before = Total("Jeu");
        _steam.Apply(_steam.Plan(titles));
        Assert.Equal(before, Total("Jeu"));
    }

    [Fact]
    public void Le_temps_joue_dans_un_emulateur_n_est_pas_retire_de_steam()
    {
        AddSession(_game.Id, hoursAgo: 10, seconds: 3600);
        var emulator = _catalog.Add(new AppDefinition(AppKind.Emulator, "Émulateur", null, []));
        Execute($"UPDATE sessions SET host_app_id = {emulator.Id}");

        var line = Assert.Single(_steam.Plan([new(42, "Jeu", AppKind.Game, TimeSpan.FromHours(5))]));

        Assert.Equal(TimeSpan.FromHours(5), line.ToAdd);
    }

    [Fact]
    public void Un_import_reconnait_les_apps_deja_la_et_s_annule()
    {
        var other = _catalog.Add(new AppDefinition(AppKind.Game, "Sans numéro", null, []));
        var merged = _catalog.Add(new AppDefinition(AppKind.Game, "Suite", 43, []));
        _apps.Merge(_game.Id, merged);
        _apps.Ignore(other.Id);
        _entries.Add(new ManualTime(_game.Id, ManualDating.Undated, 60));
        SteamPlaytime[] titles =
        [
            new(42, "Jeu", AppKind.Game, TimeSpan.FromHours(3)), new(43, "Suite", AppKind.Game, TimeSpan.FromHours(4)),
            new(44, "SANS NUMÉRO", AppKind.Game, TimeSpan.FromHours(5)), new(45, null, AppKind.Game, TimeSpan.FromHours(6)),
        ];

        var plan = _steam.Plan(titles);

        Assert.Equal([_game.Id, other.Id, null], plan.Select(l => l.AppId));
        Assert.Equal([7, 5, 6], plan.Select(l => l.ToAdd.TotalHours));
        Assert.Equal((true, true, "Steam 45"), (plan[0].HasManual, plan[1].IsRemoved, plan[2].Name));

        var backup = _steam.Apply(plan);
        Assert.Equal(3, _apps.List(AppStatus.Tracked).Count);
        Assert.Equal(44, _apps.List(AppStatus.Tracked).Single(a => a.Id == other.Id).SteamAppId);

        _steam.Undo(backup);
        Assert.Equal([_game.Id], _apps.List(AppStatus.Tracked).Select(a => a.Id));
        Assert.Equal([60L], _entries.List().Select(e => e.Time.Seconds));
        Assert.Equal(1L, Scalar("SELECT count(*) FROM manual_entries"));
    }

    [Fact]
    public void Un_logiciel_de_steam_rejoint_celui_du_meme_nom()
    {
        var studio = _catalog.Add(new AppDefinition(AppKind.Software, "Studio", null, []));
        var plan = _steam.Plan(
            [new(50, "STUDIO", AppKind.Software, TimeSpan.FromHours(3)), new(51, "Studio", AppKind.Game, TimeSpan.FromHours(2))]);

        // Un jeu qui porte le nom d'un logiciel reste une autre app.
        Assert.Equal([studio.Id, null], plan.Select(l => l.AppId));
    }

    [Fact]
    public void Une_app_retiree_garde_son_temps_et_revient_telle_quelle()
    {
        AddSession(_game.Id, hoursAgo: 3, seconds: 600);
        _entries.Add(new ManualTime(_game.Id, ManualDating.Undated, 60));
        var group = new GroupStore(_db);
        group.Create("Gaming", [_game.Id]);

        _apps.Ignore(_game.Id);
        new SessionRecorder(_db).ApplyChoices();

        Assert.Empty(_apps.List(AppStatus.Tracked));
        Assert.Empty(_entries.List());
        Assert.Empty(group.All()[0].AppIds);
        Assert.Equal(TimeSpan.Zero, Total("Jeu"));
        Assert.Equal(TimeSpan.FromSeconds(660), Assert.Single(_apps.Ignored()).Open);

        _apps.BringBack(_game.Id);
        Assert.Equal(TimeSpan.FromSeconds(660), Total("Jeu"));
        Assert.Single(group.All()[0].AppIds);
        Assert.Empty(_apps.Ignored());
    }

    [Fact]
    public void Une_app_effacee_ne_garde_rien()
    {
        AddSession(_game.Id, hoursAgo: 3, seconds: 600);
        _entries.Add(new ManualTime(_game.Id, ManualDating.Undated, 60));

        // Ignorée d'abord, puis effacée : le temps gardé part aussi.
        _apps.Ignore(_game.Id);
        _apps.Erase(_game.Id);
        new SessionRecorder(_db).ApplyChoices();

        Assert.Equal((0L, 0L), (Scalar("SELECT count(*) FROM sessions"), Scalar("SELECT count(*) FROM manual_entries")));
        _apps.BringBack(_game.Id);
        Assert.Equal(AppStatus.Tracked, _apps.ChoiceOf(_game.Id)!.Status);
    }

    [Fact]
    public void Un_classement_s_annule()
    {
        var app = _catalog.Add(new AppDefinition(AppKind.Software, "Inconnu", null, []));
        var before = _apps.ChoiceOf(app.Id)!;

        _apps.Classify(app.Id, AppKind.Game, "Mon jeu");
        _apps.Undo(before);

        Assert.Equal(before, _apps.ChoiceOf(app.Id));
        Assert.Equal(("Inconnu", AppKind.Software), (Now().Name, Now().Kind));

        TrackedApp Now() => _apps.List(AppStatus.Tracked).Single(a => a.Id == app.Id);
    }

    [Fact]
    public void Un_dossier_de_jeu_se_reconnait_a_ses_fichiers()
    {
        var exe = _temp.File("truc.exe");
        Assert.False(GameFolder.LooksLikeGame(exe));
        File.WriteAllText(_temp.File("UnityPlayer.dll"), string.Empty);
        Assert.True(GameFolder.LooksLikeGame(exe));
        Assert.True(GameFolder.LooksLikeGame(@"Z:\absent\Truc-Win64-Shipping.exe"));
    }

    [Fact]
    public void Une_app_ajoutee_a_la_main_reprend_celle_du_meme_nom()
    {
        Assert.Equal(_game.Id, _apps.FindOrAdd("JEU", AppKind.Software));
        var added = _apps.FindOrAdd("Console de salon", AppKind.Game);
        Assert.Equal(added, _apps.FindOrAdd("Console de salon", AppKind.Game));
        Assert.Equal(2, _apps.List(AppStatus.Tracked).Count);
    }

    [Fact]
    public void Une_copie_est_gardee_avant_de_changer_le_schema()
    {
        var path = _temp.File("ancienne.db");
        using (var old = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
        {
            old.Open();
            Migrator.Apply(old, [.. Migrator.Embedded.Take(3)]);
            Execute("INSERT INTO apps (kind, name, status, created_utc) VALUES ('game', 'Précieux', 'tracked', 0)", old);
        }

        Database.Open(path).Dispose();

        var copy = Assert.Single(Directory.GetFiles(Path.Combine(Path.GetDirectoryName(path)!, "sauvegardes")));
        using var saved = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = copy, Pooling = false }.ToString());
        saved.Open();
        Assert.Equal("Précieux", Scalar("SELECT name FROM apps", saved));
        Assert.Equal(3L, Scalar("PRAGMA user_version", saved));
    }

    [Fact]
    public void Une_app_qui_attendait_d_etre_classee_compte_avec_tout_son_temps()
    {
        var path = _temp.File("attente.db");
        using (var old = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
        {
            old.Open();
            Migrator.Apply(old, [.. Migrator.Embedded.Take(4)]);
            Execute("""
                INSERT INTO apps (id, kind, name, status, removed_from, created_utc) VALUES
                  (1, 'software', 'Discord', 'pending', NULL, 0),
                  (2, 'software', 'Refusée', 'ignored', 'pending', 0),
                  (3, 'software', 'Effacée', 'ignored', NULL, 0);
                INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc) VALUES (1, 100, 700, 700), (2, 100, 400, 400);
                """, old);
        }

        using var db = Database.Open(path);
        var apps = new AppEditor(db);

        Assert.Equal("Discord", Assert.Single(apps.List(AppStatus.Tracked)).Name);
        Assert.Equal([("Effacée", 0d), ("Refusée", 300d)], apps.Ignored().Select(a => (a.App.Name, a.Open.TotalSeconds)));
        apps.BringBack(2);
        Assert.Equal(["Discord", "Refusée"], apps.List(AppStatus.Tracked).Select(a => a.Name));
    }

    [Fact]
    public void Les_temps_de_steam_sont_lus_sur_l_ordinateur()
    {
        Write(@"userdata\123\config\localconfig.vdf", """
            "UserLocalConfigStore" { "Software" { "Valve" { "steam" { "apps" {
              "10" { "Playtime" "90" "LastPlayed" "1700000000" }
              "20" { "Playtime" "600" }
              "30" { "LastPlayed" "5" }
              "40" { "Playtime" "5" }
            } } } } }
            """);
        Write(@"userdata\0\config\localconfig.vdf", string.Empty);
        Write(@"config\loginusers.vdf", """ "users" { "76561197960265851" { "AccountName" "x" "PersonaName" "Camille \"C\"" } } """);
        Write(@"steamapps\appmanifest_40.acf", """ "AppState" { "appid" "40" "name" "Installé" "installdir" "I" } """);
        var info = _temp.File(@"appcache\appinfo\appinfo_01.vdf");
        Directory.CreateDirectory(Path.GetDirectoryName(info)!);
        File.WriteAllBytes(info, AppInfo((10, "Étoiles", "game"), (20, "Atelier", "Application")));

        var steam = new SteamData(_temp.File("."));
        var account = Assert.Single(steam.Accounts());

        Assert.Equal(new SteamAccount("123", "Camille \"C\""), account);
        Assert.Equal(
            [
                new SteamPlaytime(20, "Atelier", AppKind.Software, TimeSpan.FromHours(10)),
                new SteamPlaytime(10, "Étoiles", AppKind.Game, TimeSpan.FromMinutes(90)),
                new SteamPlaytime(40, "Installé", AppKind.Game, TimeSpan.FromMinutes(5)),
            ],
            steam.Playtimes(account));
    }

    [Fact]
    public void Un_fichier_de_steam_abime_ne_fait_rien_planter()
    {
        var file = AppInfo((10, "Étoiles", "game"), (20, "Atelier", "Application"));
        for (var length = 0; length < file.Length; length++)
        {
            Assert.True(SteamAppInfo.Read(file.AsSpan(0, length)).Count <= 2);
            var broken = (byte[])file.Clone();
            broken[length] ^= 0xFF;
            Assert.True(SteamAppInfo.Read(broken).Count <= 2);
        }

        Assert.Equal("b", ValveNode.Parse(""" } "a" { "x" "b" "coupé """).Find("a", "x")!.Value);
        Assert.Null(ValveNode.Parse("\"a\" \"b\"").Find("a", "x"));
    }

    /// <summary>Même disposition que les vrais fichiers, y compris une entrée d'index plus longue que les autres.</summary>
    private static byte[] AppInfo(params (int Id, string Name, string Type)[] titles)
    {
        var texts = Encoding.UTF8.GetBytes("appinfo\0appid\0common\0name\0type\0extended\0");
        var (index, data) = (new MemoryStream(), new MemoryStream());
        foreach (var (id, name, type) in titles)
        {
            var start = data.Position;
            using (var writer = new BinaryWriter(data, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(new byte[20]);
                Block(writer, 0);
                Key(writer, 2, 1);
                writer.Write(id);
                Block(writer, 5);
                Text(writer, 3, "un autre nom");
                writer.Write((byte)8);
                Block(writer, 2);
                Text(writer, 3, name);
                Text(writer, 4, type);
                writer.Write(new byte[] { 8, 8, 8 });
            }

            using var entry = new BinaryWriter(index, Encoding.UTF8, leaveOpen: true);
            entry.Write(id);
            entry.Write((int)start);
            entry.Write((int)(data.Position - start));
            entry.Write(new byte[72]);
        }

        using var file = new MemoryStream();
        using var all = new BinaryWriter(file);
        int[] header = [0x0756442A, 1, 0, 256, titles.Length, (int)index.Length, 6, texts.Length, (int)data.Length, 0, 0];
        Array.ForEach(header, all.Write);
        all.Write(index.ToArray());
        all.Write(texts);
        all.Write(data.ToArray());
        return file.ToArray();

        static void Key(BinaryWriter writer, byte kind, int key)
        {
            writer.Write(kind);
            writer.Write(key);
        }

        static void Block(BinaryWriter writer, int key) => Key(writer, 0, key);

        static void Text(BinaryWriter writer, int key, string value)
        {
            Key(writer, 1, key);
            writer.Write(Encoding.UTF8.GetBytes(value + "\0"));
        }
    }

    private void Write(string name, string text)
    {
        var path = _temp.File(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private StatsResult Compute(Period period) => StatsService.Compute(
        new StatsReader(_db).Load(period.ToLoad(s_zone), s_now, CountingMode.Open), period, s_now, s_zone);

    private TimeSpan Total(string name) =>
        Compute(new Period(PeriodKind.All, s_day.AddDays(-1), s_day)).Apps.SingleOrDefault(a => a.App.Name == name)?.Time ?? TimeSpan.Zero;

    private void AddSession(long appId, int hoursAgo, int? seconds)
    {
        var start = s_now.AddHours(-hoursAgo).ToUnixTimeSeconds();
        Execute($"""
            INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc)
            VALUES ({appId}, {start}, {(seconds is { } s ? start + s : "NULL")}, {(seconds is { } t ? start + t : s_now.ToUnixTimeSeconds())})
            """);
    }

    private void Execute(string sql, SqliteConnection? db = null)
    {
        using var command = new SqliteCommand(sql, db ?? _db);
        command.ExecuteNonQuery();
    }

    private object? Scalar(string sql, SqliteConnection? db = null)
    {
        using var command = new SqliteCommand(sql, db ?? _db);
        return command.ExecuteScalar();
    }
}
