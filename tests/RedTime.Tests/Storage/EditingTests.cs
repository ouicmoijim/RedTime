using System.Diagnostics;
using Microsoft.Data.Sqlite;
using RedTime.Core;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;
using RedTime.Tests.Tracking;

namespace RedTime.Tests.Storage;

/// <summary>Groupes, fusions et corrections, tels que la fenêtre les enregistre.</summary>
public sealed class EditingTests : IDisposable
{
    private static readonly DateTimeOffset s_start = Simulation.Origin;
    private static readonly TimeZoneInfo s_montreal = TimeZoneInfo.FindSystemTimeZoneById("America/Toronto");
    private static readonly Interval s_range = new(s_start.AddDays(-30), s_start.AddDays(30));

    private readonly TempFolder _temp = new();
    private readonly SqliteConnection _db;
    private readonly AppCatalog _catalog;
    private readonly AppEditor _editor;
    private readonly SessionEditor _sessions;
    private readonly GroupStore _groups;
    private readonly TrackedApp _game;
    private readonly TrackedApp _software;

    public EditingTests()
    {
        _db = Database.Open(_temp.File("redtime.db"));
        _catalog = new AppCatalog(_db);
        _editor = new AppEditor(_db);
        _sessions = new SessionEditor(_db);
        _groups = new GroupStore(_db);
        _game = _catalog.Add(new AppDefinition(AppKind.Game, "Jeu", null, [new(MatcherType.Exe, "jeu.exe")]));
        _software = _catalog.Add(new AppDefinition(AppKind.Software, "Logiciel", null, [new(MatcherType.Exe, "logiciel.exe")]));
    }

    public void Dispose()
    {
        _db.Dispose();
        _temp.Dispose();
    }

    [Fact]
    public void Une_app_peut_etre_dans_plusieurs_groupes()
    {
        var art = _groups.Create("Art", [_software.Id])!.Value;
        var school = _groups.Create("École", [_software.Id, _game.Id])!.Value;

        Assert.Equal(["Art", "École"], _groups.All().Select(g => g.Name));
        Assert.Equal([_software.Id], _groups.All()[0].AppIds);
        Assert.Equal([_game.Id, _software.Id], _groups.All()[1].AppIds.Order());

        _groups.Set(school, _game.Id, isMember: false);
        _groups.Set(art, _game.Id, isMember: true);
        _groups.Set(art, _game.Id, isMember: true);

        Assert.Equal([2, 1], _groups.All().Select(g => g.AppIds.Count));
    }

    [Fact]
    public void Un_nouveau_jeu_entre_dans_les_groupes_qui_le_veulent()
    {
        var gaming = _groups.Create("Gaming", [_game.Id])!.Value;
        _groups.Create("Autre", []);
        _groups.SetAddsGames(gaming, true);

        var found = _catalog.Add(new AppDefinition(AppKind.Game, "Nouveau", null, []));
        var unknown = _catalog.Add(new AppDefinition(AppKind.Software, "Inconnu", null, []));
        Assert.Equal([_game.Id, found.Id], Members());

        _editor.Classify(unknown.Id, AppKind.Game, "Inconnu");
        Assert.Equal([_game.Id, found.Id, unknown.Id], Members());

        // Retiré à la main, il n'y revient pas quand on le renomme.
        _groups.Set(gaming, found.Id, isMember: false);
        _editor.Rename(found.Id, "Autre nom");
        _editor.Classify(found.Id, AppKind.Game, "Encore un nom");
        Assert.Equal([_game.Id, unknown.Id], Members());
        Assert.Empty(_groups.All()[0].AppIds);

        IEnumerable<long> Members() => _groups.All().Single(g => g.AddsGames).AppIds.Order();
    }

    [Fact]
    public void Deux_groupes_ne_portent_pas_le_meme_nom()
    {
        var art = _groups.Create("Art", [])!.Value;
        var music = _groups.Create("Musique", [])!.Value;

        Assert.Null(_groups.Create("ART", [_game.Id]));
        Assert.False(_groups.Rename(music, "art"));
        Assert.True(_groups.Rename(art, "ART"));
        Assert.Equal(["ART", "Musique"], _groups.All().Select(g => g.Name));
    }

    [Fact]
    public void Supprimer_un_groupe_garde_ses_apps_et_leur_temps()
    {
        AddSession(_game, 0, 600, (0, 600));
        var id = _groups.Create("Gaming", [_game.Id])!.Value;

        _groups.Delete(id);

        Assert.Empty(_groups.All());
        Assert.Equal(600, Seconds(_game));
        Assert.Equal(0L, Scalar("SELECT count(*) FROM user_group_apps"));
    }

    [Fact]
    public void Une_fusion_conserve_exactement_la_somme_des_deux_temps()
    {
        var other = _catalog.Add(new AppDefinition(AppKind.Game, "Jeu (USA)", 42, [new(MatcherType.Exe, "autre.exe")]));
        AddSession(_game, 0, 1234);
        AddSession(other, 5000, 5777);
        AddSession(other, 9000, null);
        AddManual(_game, "steam", 1000);
        AddManual(other, "steam", 500);
        AddManual(other, "manual", 77);
        _groups.Create("Gaming", [_game.Id, other.Id]);
        _groups.Create("Rétro", [other.Id]);
        var (before, manual) = (Seconds(_game) + Seconds(other), Scalar("SELECT sum(seconds) FROM manual_entries"));

        _editor.Merge(_game.Id, other);

        Assert.Equal(before, Seconds(_game));
        Assert.Equal(0, Seconds(other));
        Assert.Equal(manual, Scalar($"SELECT sum(seconds) FROM manual_entries WHERE app_id = {_game.Id}"));
        Assert.Equal(1L, Scalar("SELECT count(*) FROM manual_entries WHERE source = 'steam'"));
        Assert.All(_groups.All(), g => Assert.Equal([_game.Id], g.AppIds));

        // Désormais, les deux programmes, le numéro Steam et l'ancien nom mènent à la même app.
        var catalog = new AppCatalog(_db);
        Assert.All(
            [catalog.Find(MatcherType.Exe, "autre.exe"), catalog.Find(MatcherType.Exe, "jeu.exe"), catalog.FindSteam(42), catalog.FindOrAddGame("Jeu (USA)")],
            app => Assert.Equal((_game.Id, "Jeu"), (app!.Id, app.Name)));

        // L'app fusionnée n'est ni dans la bibliothèque ni dans les apps ignorées.
        Assert.Equal([_game.Id, _software.Id], _editor.List(AppStatus.Tracked).Select(a => a.Id).Order());
        Assert.Empty(_editor.List(AppStatus.Ignored));
    }

    [Fact]
    public void Deux_jeux_Steam_fusionnes_restent_reconnus()
    {
        var first = _catalog.Add(new AppDefinition(AppKind.Game, "Édition 1", 10, []));
        var second = _catalog.Add(new AppDefinition(AppKind.Game, "Édition 2", 20, []));
        var third = _catalog.Add(new AppDefinition(AppKind.Game, "Édition 3", 30, []));

        _editor.Merge(second.Id, third);
        _editor.Merge(first.Id, second);

        var catalog = new AppCatalog(_db);
        Assert.All([10, 20, 30], id => Assert.Equal(first.Id, catalog.FindSteam(id)!.Id));
    }

    [Fact]
    public void Une_session_ouverte_pendant_la_fusion_suit_l_app_gardee()
    {
        var other = _catalog.Add(new AppDefinition(AppKind.Game, "Autre", null, []));
        _editor.Merge(_game.Id, other);

        // L'agent n'avait pas encore relu ses réglages.
        AddSession(other, 0, 300, (0, 300));
        new SessionRecorder(_db).ApplyChoices();

        Assert.Equal(300, Seconds(_game));
    }

    [Fact]
    public void Corriger_une_session_met_a_jour_tous_les_totaux()
    {
        AddSession(_software, 0, 3600, (0, 1200), (3000, 3600));
        Assert.Equal(1800, Seconds(_software));

        // De 0–3600 à 600–4200 : 600 s retirées au début, 600 s ajoutées à la fin et comptées comme utilisées.
        var backup = _sessions.ChangeTimes(Load(), Range(600, 4200));

        Assert.NotNull(backup);
        var session = Assert.Single(Load());
        Assert.True(session.IsChecked);
        Assert.Equal(Range(600, 4200), session.Open);
        Assert.Equal([Range(600, 1200), Range(3000, 3600), Range(3600, 4200)], session.Active);
        Assert.Equal(1800, Seconds(_software));
        Assert.Equal(3600, Seconds(_software, CountingMode.Open));

        _sessions.Restore(backup);
        session = Assert.Single(Load());
        Assert.Equal((Range(0, 3600), false), (session.Open, session.IsChecked));
        Assert.Equal([Range(0, 1200), Range(3000, 3600)], session.Active);
    }

    [Fact]
    public void Corriger_des_sessions_rapprochees_garde_leur_trou()
    {
        AddSession(_game, 0, 1000, (0, 1000));
        AddSession(_game, 1030, 2000, (1030, 2000));
        AddSession(_game, 2030, 3000, (2030, 3000));

        _sessions.ChangeTimes(Load(), Range(-100, 1500));

        Assert.Equal([Range(-100, 1000), Range(1030, 1500)], Load().Select(s => s.Open));
        Assert.Equal(1570, Load().Sum(s => s.ActiveWithin(s_range).TotalSeconds));
    }

    [Fact]
    public void Deplacer_une_session_ailleurs_la_compte_en_entier()
    {
        AddSession(_software, 0, 1000, (0, 100));
        AddSession(_software, 1030, 2000);

        _sessions.ChangeTimes(Load(), Range(5000, 5600));

        var session = Assert.Single(Load());
        Assert.Equal((Range(5000, 5600), 600), (session.Open, session.ActiveWithin(s_range).TotalSeconds));
    }

    [Fact]
    public void Effacer_puis_annuler_remet_tout()
    {
        AddSession(_software, 0, 1000, (0, 100), (500, 600));

        var backup = _sessions.Delete(Load())!;
        Assert.Empty(Load());
        Assert.Equal(0L, Scalar("SELECT count(*) FROM active_spans"));

        _sessions.Restore(backup);
        Assert.Equal((1000, 200), (Load()[0].OpenWithin(s_range).TotalSeconds, Load()[0].ActiveWithin(s_range).TotalSeconds));
    }

    [Fact]
    public void Une_session_en_cours_ne_se_corrige_pas()
    {
        AddSession(_game, 0, null);

        Assert.Null(_sessions.ChangeTimes(Load(), Range(0, 10)));
        Assert.Null(_sessions.Delete(Load()));
        Assert.Single(Load());
        Assert.Throws<ArgumentException>(() => _sessions.ChangeTimes(Load(), Range(10, 10)));
    }

    [Fact]
    public void Une_longue_session_se_signale_une_seule_fois()
    {
        AddSession(_game, 0, 13 * 3600);
        AddSession(_software, 0, 13 * 3600, (0, 60));

        var reader = new SessionReader(_db);
        Assert.Equal(2, reader.LongSessions().Count);

        // Le logiciel n'a été devant qu'une minute : on laisse sa musique ou sa messagerie ouverte toute la journée.
        var suspicious = Assert.Single(SessionGroup.From(Load()), g => g.IsSuspicious);
        Assert.Equal(_game.Id, suspicious.App.Id);

        _sessions.Confirm(suspicious.Sessions);
        Assert.DoesNotContain(SessionGroup.From(Load()), g => g.IsSuspicious);
        Assert.Equal(13 * 3600, Seconds(_game, CountingMode.Open));
    }

    [Fact]
    public void Les_statistiques_relisent_exactement_les_sessions()
    {
        AddSession(_game, 0, 3600, (900, 1000));
        AddSession(_software, 0, 3600, (0, 600), (700, 800));
        var ignored = _catalog.Add(new AppDefinition(AppKind.Software, "Ignorée", null, []));
        AddSession(ignored, 0, 900, (0, 900));
        _editor.Ignore(ignored.Id);
        AddManual(_game, "manual", 100);

        var reader = new StatsReader(_db);
        var data = reader.Load(s_range, s_start.AddDays(1), CountingMode.Active);

        Assert.Equal([_game.Id, _software.Id], data.Apps.Keys.Order());
        Assert.Equal(800, data.Active.Sum(a => a.End - a.Start));
        Assert.Equal(800, StatsService.Total(data, s_range, s_montreal));
        var open = reader.Load(s_range, s_start.AddDays(1), CountingMode.Open);
        Assert.Empty(open.Active);
        Assert.Equal(7200, StatsService.Total(open, s_range, s_montreal));
        Assert.Equal(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(s_start, s_montreal).DateTime), reader.FirstDay(s_montreal));
    }

    [Fact]
    public void Une_session_en_cours_compte_jusqu_a_maintenant()
    {
        AddSession(_game, 0, null);

        Assert.Equal(20, StatsService.Total(new StatsReader(_db).Load(s_range, s_start.AddSeconds(20), CountingMode.Open), s_range, s_montreal));

        // L'agent ne donne plus signe de vie : le temps s'arrête à son dernier battement.
        Assert.Equal(0, StatsService.Total(new StatsReader(_db).Load(s_range, s_start.AddDays(1), CountingMode.Open), s_range, s_montreal));
    }

    [Fact]
    public void Une_base_vide_n_a_pas_de_premier_jour() => Assert.Null(new StatsReader(_db).FirstDay(s_montreal));

    [Fact]
    public void Cinq_ans_de_donnees_se_calculent_sans_attendre()
    {
        Execute("""
            WITH RECURSIVE n(i) AS (SELECT 0 UNION ALL SELECT i + 1 FROM n WHERE i < 9999)
            INSERT INTO sessions (id, app_id, start_utc, end_utc, last_seen_utc)
            SELECT i + 1, 1 + i % 2, 1640000000 + i * 15800, 1640000000 + i * 15800 + 7200, 1640000000 + i * 15800 + 7200 FROM n;
            WITH RECURSIVE k(j) AS (SELECT 0 UNION ALL SELECT j + 1 FROM k WHERE j < 9)
            INSERT INTO active_spans (session_id, start_utc, end_utc)
            SELECT s.id, s.start_utc + j * 700, s.start_utc + j * 700 + 400 FROM sessions s CROSS JOIN k;
            """);
        var now = DateTimeOffset.FromUnixTimeSeconds(1640000000 + (10_000 * 15800));
        var year = Period.Containing(PeriodKind.Year, new DateOnly(2026, 6, 1));
        var reader = new StatsReader(_db);
        StatsService.Compute(reader.Load(year.ToLoad(s_montreal), now, CountingMode.Active), year, now, s_montreal);

        var watch = Stopwatch.StartNew();
        var result = StatsService.Compute(reader.Load(year.ToLoad(s_montreal), now, CountingMode.Active), year, now, s_montreal);

        Assert.True(result.Total > TimeSpan.Zero);

        // Le critère est 200 ms à l'écran. Large marge ici, pour une machine de test occupée.
        Assert.InRange(watch.ElapsedMilliseconds, 0, 1000);
        TestContext.Current.TestOutputHelper?.WriteLine($"Année sur 5 ans de données : {watch.ElapsedMilliseconds} ms");

        var all = new Period(PeriodKind.All, reader.FirstDay(s_montreal)!.Value, new DateOnly(2026, 12, 24));
        watch.Restart();
        StatsService.Compute(reader.Load(all.ToLoad(s_montreal), now, CountingMode.Active), all, now, s_montreal);
        TestContext.Current.TestOutputHelper?.WriteLine($"Depuis toujours : {watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Le_chemin_du_programme_sert_a_son_icone()
    {
        _catalog.NotePath(_game.Id, @"C:\Jeux\jeu.exe");
        _editor.SetIcon(_software.Id, "2-custom.png");

        var icons = _editor.IconSources();

        Assert.Equal((null, @"C:\Jeux\jeu.exe"), icons[_game.Id]);
        Assert.Equal(("2-custom.png", null), icons[_software.Id]);
    }

    [Fact]
    public void Une_installation_existante_reste_en_francais()
    {
        using var old = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _temp.File("ancienne.db"), Pooling = false }.ToString());
        old.Open();
        Migrator.Apply(old, [.. Migrator.Embedded.Take(2)]);
        Execute("INSERT INTO apps (kind, name, status, created_utc) VALUES ('game', 'Jeu', 'tracked', 0)", old);

        Migrator.Apply(old, Migrator.Embedded);

        Assert.Equal("fr", new SettingsStore(old).GetLanguage());
    }

    private static Interval Range(double from, double to) => new(s_start.AddSeconds(from), s_start.AddSeconds(to));

    private IReadOnlyList<SessionRecord> Load() => new SessionReader(_db).Load(s_range, s_start);

    private double Seconds(TrackedApp app, CountingMode mode = CountingMode.Active) => StatsService.Total(
        new StatsReader(_db).Load(s_range, s_start, mode),
        s_range,
        s_montreal,
        new StatsFilter(new HashSet<long> { app.Id }));

    private void AddSession(TrackedApp app, int start, int? end, params (int Start, int End)[] active)
    {
        var origin = s_start.ToUnixTimeSeconds();
        Execute($"""
            INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc)
            VALUES ({app.Id}, {origin + start}, {(end is { } e ? origin + e : "NULL")}, {origin + (end ?? start)})
            """);
        var id = Scalar("SELECT max(id) FROM sessions");
        foreach (var span in active)
        {
            Execute($"INSERT INTO active_spans (session_id, start_utc, end_utc) VALUES ({id}, {origin + span.Start}, {origin + span.End})");
        }
    }

    private void AddManual(TrackedApp app, string source, int seconds) => Execute(
        $"INSERT INTO manual_entries (app_id, source, dating, seconds, created_utc) VALUES ({app.Id}, '{source}', 'undated', {seconds}, 0)");

    private void Execute(string sql, SqliteConnection? db = null)
    {
        using var command = new SqliteCommand(sql, db ?? _db);
        command.ExecuteNonQuery();
    }

    private object? Scalar(string sql)
    {
        using var command = new SqliteCommand(sql, _db);
        return command.ExecuteScalar();
    }
}
