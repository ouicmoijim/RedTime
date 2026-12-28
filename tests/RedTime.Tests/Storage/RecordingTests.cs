using Microsoft.Data.Sqlite;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Core.Tracking;
using RedTime.Platform.Storage;
using RedTime.Tests.Tracking;

namespace RedTime.Tests.Storage;

/// <summary>Du moteur à la base, puis de la base à l'affichage.</summary>
public sealed class RecordingTests : IDisposable
{
    private static readonly DateTimeOffset s_start = Simulation.Origin;
    private static readonly Interval s_day = new(s_start.AddDays(-1), s_start.AddDays(1));

    private readonly TempFolder _temp = new();
    private readonly SqliteConnection _db;
    private readonly SessionRecorder _recorder;

    public RecordingTests()
    {
        _db = Database.Open(_temp.File("redtime.db"));
        var catalog = new AppCatalog(_db);
        Assert.Equal(Simulation.Game, catalog.Add(new AppDefinition(AppKind.Game, "Jeu", null, [])));
        Assert.Equal(Simulation.Software, catalog.Add(new AppDefinition(AppKind.Software, "Logiciel", null, [])));
        _recorder = new SessionRecorder(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _temp.Dispose();
    }

    [Fact]
    public void Une_soiree_complete_se_relit_a_l_identique()
    {
        var pc = new Simulation()
            .Open(Simulation.Software).Run(600)
            .Open(Simulation.Game).Run(3600)
            .Close(Simulation.Game).Focus(Simulation.Software).Run(120)
            .UserLeaves().Run(900).Stop();

        Save(pc);
        var sessions = Load(pc.Now);

        Assert.Equal(2, sessions.Count);
        foreach (var session in sessions)
        {
            var (open, active) = pc.Totals(session.App);
            Assert.Equal((open, active), (session.OpenWithin(s_day).TotalSeconds, session.ActiveWithin(s_day).TotalSeconds));
            Assert.False(session.IsOpen);
        }
    }

    [Fact]
    public void Une_session_en_cours_avance_avec_l_heure()
    {
        var pc = new Simulation().Open(Simulation.Game).Run(100);
        Save(pc);

        var session = Assert.Single(Load(pc.Now + 5));

        Assert.True(session.IsOpen);
        Assert.True(session.IsActive);
        Assert.Equal(105, session.OpenWithin(s_day).TotalSeconds);
    }

    [Fact]
    public void Si_l_agent_ne_repond_plus_la_session_s_arrete_a_son_dernier_battement()
    {
        var pc = new Simulation().Open(Simulation.Game).Run(100);
        Save(pc);

        var session = Assert.Single(Load(pc.Now + 3600));

        Assert.False(session.IsOpen);
        Assert.InRange(session.OpenWithin(s_day).TotalSeconds, 70, 100);
    }

    [Fact]
    public void Apres_un_plantage_la_session_se_ferme_au_dernier_battement()
    {
        var pc = new Simulation().Open(Simulation.Game).Run(100);
        Save(pc);

        new SessionRecorder(_db).Recover();

        var session = Assert.Single(Load(3600));
        Assert.False(session.IsOpen);
        Assert.InRange(session.OpenWithin(s_day).TotalSeconds, 70, 100);
        Assert.Equal(session.OpenWithin(s_day), session.ActiveWithin(s_day));
        Assert.Equal(0L, Scalar("SELECT (SELECT count(*) FROM sessions WHERE end_utc IS NULL) + (SELECT count(*) FROM active_spans WHERE end_utc IS NULL)"));
    }

    [Fact]
    public void Une_base_occupee_ne_fait_perdre_aucun_evenement()
    {
        _db.DefaultTimeout = 1;
        var pc = new Simulation().Open(Simulation.Game).Run(100);
        _recorder.Enqueue(pc.Events);

        using (var other = Database.Open(_temp.File("redtime.db")))
        {
            using var blocking = other.BeginTransaction(deferred: false);
            Assert.Throws<SqliteException>(_recorder.Flush);
            Assert.True(_recorder.HasPending);
        }

        _recorder.Flush();

        Assert.False(_recorder.HasPending);
        Assert.Equal(100, Assert.Single(Load(pc.Now)).OpenWithin(s_day).TotalSeconds);
    }

    [Fact]
    public void Une_session_vide_n_est_pas_gardee()
    {
        Save(new Simulation().Open(Simulation.Game).Close(Simulation.Game).Focus(null).Stop());

        Assert.Equal(0L, Scalar("SELECT (SELECT count(*) FROM sessions) + (SELECT count(*) FROM active_spans)"));
    }

    [Fact]
    public void Une_app_ignoree_disparait_de_l_affichage()
    {
        Save(new Simulation().Open(Simulation.Game).Run(100).Stop());
        Database.Execute(_db, "UPDATE apps SET status = 'ignored'");

        Assert.Empty(Load(200));
    }

    [Fact]
    public void Seules_les_sessions_de_la_periode_sont_lues()
    {
        Save(new Simulation().Open(Simulation.Game).Run(100).Stop());
        var reader = new SessionReader(_db);

        Assert.Empty(reader.Load(new Interval(s_start.AddDays(1), s_start.AddDays(2)), s_start.AddDays(2)));
        Assert.Empty(reader.Load(new Interval(s_start.AddDays(-1), s_start), s_start));
        Assert.Single(reader.Load(new Interval(s_start.AddSeconds(50), s_start.AddSeconds(60)), s_start.AddDays(1)));
    }

    [Fact]
    public void Le_catalogue_se_retrouve_au_prochain_demarrage()
    {
        var added = new AppCatalog(_db).Add(new AppDefinition(
            AppKind.Software, "Éditeur", 42, [new(MatcherType.Exe, "Éditeur.exe"), new(MatcherType.Package, "Studio.App_1")]));

        var reloaded = new AppCatalog(_db);

        Assert.Equal(added, reloaded.Find(MatcherType.Exe, "éditeur.EXE"));
        Assert.Equal(added, reloaded.Find(MatcherType.Package, "studio.app_1"));
        Assert.Equal(added, reloaded.FindSteam(42));
        Assert.Null(reloaded.Find(MatcherType.Path, "Éditeur.exe"));
    }

    private void Save(Simulation pc)
    {
        // Par petits lots, comme l'agent.
        foreach (var batch in pc.Events.Chunk(3))
        {
            _recorder.Enqueue(batch);
            _recorder.Flush();
        }
    }

    private IReadOnlyList<SessionRecord> Load(double now) => new SessionReader(_db).Load(s_day, s_start.AddSeconds(now));

    private object? Scalar(string sql)
    {
        using var command = new SqliteCommand(sql, _db);
        return command.ExecuteScalar();
    }
}
