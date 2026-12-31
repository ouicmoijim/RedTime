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
    public void L_app_active_est_celle_au_premier_plan_meme_si_une_autre_reste_ouverte()
    {
        var pc = new Simulation().Open(Simulation.Game).Run(600).Open(Simulation.Software).Run(100);
        Save(pc);

        var group = LastInFront(pc.Now + 5)!;

        Assert.Equal((Simulation.Software.Id, true, 105), (group.App.Id, group.IsActive, group.ActiveWithin(s_day).TotalSeconds));
    }

    [Fact]
    public void L_app_qui_vient_d_arriver_passe_avant_celle_qu_elle_remplace()
    {
        var pc = new Simulation().Open(Simulation.Software).Run(100).Open(Simulation.Game);
        Save(pc);

        // À la seconde même du changement, les deux ont été vues « maintenant ».
        Assert.Equal(Simulation.Game.Id, LastInFront(pc.Now)!.App.Id);
    }

    [Fact]
    public void Sans_app_au_premier_plan_la_derniere_qui_l_a_ete_reste_avec_son_temps()
    {
        // Le jeu est ouvert plus tard, mais il n'est jamais passé devant.
        var pc = new Simulation().Open(Simulation.Software).Run(100).Focus(null).Open(Simulation.Game, foreground: false).Run(300);
        Save(pc);

        var group = LastInFront(pc.Now)!;

        Assert.Equal((Simulation.Software.Id, true, false), (group.App.Id, group.IsOpen, group.IsActive));
        Assert.Equal((100, s_start.AddSeconds(100)), (group.ActiveWithin(s_day).TotalSeconds, group.LastInFront(s_start.AddSeconds(pc.Now))));
    }

    [Fact]
    public void La_derniere_app_active_se_retrouve_fermee_et_des_jours_plus_tard()
    {
        Save(new Simulation().Open(Simulation.Game).Run(600).Close(Simulation.Game).Focus(Simulation.Software).Run(5).Stop());

        var group = LastInFront(TimeSpan.FromDays(9).TotalSeconds)!;

        Assert.Equal((Simulation.Game.Id, false, false, 600), (group.App.Id, group.IsOpen, group.IsActive, group.ActiveWithin(s_day).TotalSeconds));
    }

    [Fact]
    public void Une_app_ignoree_ou_un_agent_arrete_ne_laisse_pas_d_app_active()
    {
        Assert.Null(LastInFront(0));
        var pc = new Simulation().Open(Simulation.Game).Run(100).Open(Simulation.Software).Run(100);
        Save(pc);

        Assert.False(LastInFront(pc.Now + 3600)!.IsActive);
        Database.Execute(_db, $"UPDATE apps SET status = 'ignored' WHERE id = {Simulation.Software.Id}");
        Assert.Equal(Simulation.Game.Id, LastInFront(pc.Now)!.App.Id);
        Database.Execute(_db, "UPDATE apps SET status = 'ignored'");
        Assert.Null(LastInFront(pc.Now));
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

    [Fact]
    public void Un_jeu_d_emulateur_garde_le_nom_de_son_emulateur()
    {
        var host = new AppCatalog(_db).Add(new AppDefinition(AppKind.Emulator, "Fritchii", null, []));
        _recorder.Enqueue(
        [
            new(TrackerEventType.SessionOpened, Simulation.Game.Id, s_start, host.Id),
            new(TrackerEventType.SessionClosed, Simulation.Game.Id, s_start.AddSeconds(60)),
        ]);
        _recorder.Flush();

        Assert.Equal("Fritchii", Assert.Single(Load(60)).HostName);
    }

    [Fact]
    public void Les_deux_temps_sont_enregistres_pour_un_jeu_comme_pour_un_logiciel()
    {
        Save(new Simulation().Open(Simulation.Game).Run(60).Open(Simulation.Software).Run(100).Stop());

        var sessions = Load(200).ToDictionary(s => s.App.Id, s => (s.OpenWithin(s_day).TotalSeconds, s.ActiveWithin(s_day).TotalSeconds));
        Assert.Equal((160, 60), sessions[Simulation.Game.Id]);
        Assert.Equal((100, 100), sessions[Simulation.Software.Id]);
    }

    [Fact]
    public void Un_ancien_reglage_de_comptage_ne_change_plus_rien()
    {
        Save(new Simulation().Open(Simulation.Software).Run(60).Focus(null).Run(100).Stop());
        var settings = new SettingsStore(_db);
        settings.Set("software_counting", "open");
        using (var old = _db.CreateCommand())
        {
            old.CommandText = "UPDATE apps SET counting_mode = 'open'";
            old.ExecuteNonQuery();
        }

        Assert.Equal((160, 60), (Total(CountingMode.Open), Total(CountingMode.Active)));

        double Total(CountingMode mode) =>
            StatsService.Total(new StatsReader(_db).Load(s_day, s_start.AddDays(1), mode), s_day, TimeZoneInfo.Utc);
    }

    [Fact]
    public void Changer_le_type_d_une_app_garde_son_temps()
    {
        var editor = AddStudio(out var app);
        Assert.Equal(100, Assert.Single(Load(200)).OpenWithin(s_day).TotalSeconds);

        editor.Classify(app.Id, AppKind.Game, "Mon jeu");

        var session = Assert.Single(Load(200));
        Assert.Equal(("Mon jeu", AppKind.Game, 100), (session.App.Name, session.App.Kind, session.OpenWithin(s_day).TotalSeconds));
    }

    [Fact]
    public void Une_app_ignoree_garde_son_temps_et_revient_avec_lui()
    {
        var editor = AddStudio(out var app);

        editor.Ignore(app.Id);
        _recorder.ApplyChoices();

        Assert.Empty(Load(200));
        var kept = Assert.Single(editor.Ignored());
        Assert.Equal((40, 100), (kept.Active.TotalSeconds, kept.Open.TotalSeconds));

        editor.BringBack(app.Id);
        Assert.Empty(editor.Ignored());
        Assert.Equal(100, Assert.Single(Load(200)).OpenWithin(s_day).TotalSeconds);
    }

    [Fact]
    public void Effacer_une_app_efface_son_temps_et_seulement_le_sien()
    {
        Save(new Simulation().Open(Simulation.Game).Run(100).Stop());
        var editor = AddStudio(out var app);

        editor.Erase(app.Id);
        _recorder.ApplyChoices();

        Assert.Equal(1L, Scalar("SELECT count(*) FROM sessions"));
        Assert.Equal(app.Id, Assert.Single(editor.List(AppStatus.Ignored)).Id);
        Assert.Equal(AppStatus.Ignored, new AppCatalog(_db).Find(MatcherType.Exe, "studio.exe")!.Status);

        editor.BringBack(app.Id);
        Assert.Equal(AppStatus.Tracked, editor.ChoiceOf(app.Id)!.Status);
        Assert.Equal(1L, Scalar("SELECT count(*) FROM sessions"));
    }

    [Fact]
    public void Un_emulateur_ajoute_a_la_main_utilise_d_abord_la_regle_de_l_utilisateur()
    {
        var catalog = new AppCatalog(_db);
        var editor = new AppEditor(_db);
        var process = new ProcessDetails("Dolphin.exe", null, null);
        editor.SaveEmulator(null, process, "Dolphin", "regle 1", usesFolderName: true);
        catalog.Reload();
        var dolphin = catalog.Find(MatcherType.Exe, "dolphin.exe")!;
        Assert.Equal((AppKind.Emulator, true), (dolphin.Kind, dolphin.UsesFolderName));

        Assert.Equal(dolphin, editor.Find(new ProcessDetails("DOLPHIN.exe", @"C:\x\Dolphin.exe", null)));
        editor.SaveEmulator(dolphin.Id, process, "Dolphin 5", "regle 2", usesFolderName: false);
        editor.SaveEmulator(dolphin.Id, process, "Dolphin 5", "regle 2", usesFolderName: false);
        catalog.Reload();

        Assert.Equal(["regle 2", "regle 1"], catalog.TitlePatterns(dolphin.Id));
        Assert.Equal(dolphin with { Name = "Dolphin 5", UsesFolderName = false }, catalog.Find(MatcherType.Exe, "Dolphin.exe"));
    }

    [Fact]
    public void Un_jeu_vu_dans_un_emulateur_se_retrouve_meme_renomme()
    {
        var steam = new AppCatalog(_db).Add(new AppDefinition(AppKind.Game, "Hollow Knight", 367520, []));
        var catalog = new AppCatalog(_db);
        var tetris = catalog.FindOrAddGame("Tetris");
        Assert.Equal(tetris, catalog.FindOrAddGame("TETRIS"));
        Assert.Equal(steam, catalog.FindOrAddGame("hollow knight"));

        new AppEditor(_db).Classify(tetris.Id, AppKind.Game, "La Légende");
        catalog.Reload();

        Assert.Equal((tetris.Id, "La Légende"), (catalog.FindOrAddGame("Tetris").Id, catalog.FindOrAddGame("Tetris").Name));
    }

    [Fact]
    public void Les_regles_des_emulateurs_connus_sont_enregistrees_dans_l_ordre()
    {
        var yuzu = Presets.Apps.Single(p => p.Name == "yuzu");
        var app = new AppCatalog(_db).Add(yuzu);

        Assert.Equal(yuzu.TitlePatterns, new AppCatalog(_db).TitlePatterns(app.Id));
    }

    [Fact]
    public void Un_prereglage_respecte_un_programme_deja_classe_par_l_utilisateur()
    {
        var catalog = new AppCatalog(_db);
        var mine = catalog.Add(new AppDefinition(AppKind.Software, "Mes calculs", null, [new(MatcherType.Exe, "MATLABWindow.exe")]));

        catalog.Add(Presets.Apps.Single(p => p.Name == "MATLAB"));

        Assert.Equal(mine, new AppCatalog(_db).Find(MatcherType.Exe, "MATLABWindow.exe"));
        Assert.Equal("MATLAB", new AppCatalog(_db).Find(MatcherType.Exe, "MATLAB.exe")!.Name);
    }

    private AppEditor AddStudio(out TrackedApp app)
    {
        app = new AppCatalog(_db).Add(new AppDefinition(AppKind.Software, "Studio", null, [new(MatcherType.Exe, "studio.exe")]));
        Save(new Simulation().Open(app).Run(40).Focus(null).Run(60).Stop());
        return new AppEditor(_db);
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

    private SessionGroup? LastInFront(double now) => new SessionReader(_db).LastInFront(s_start.AddSeconds(now), TimeZoneInfo.Utc);

    private object? Scalar(string sql)
    {
        using var command = new SqliteCommand(sql, _db);
        return command.ExecuteScalar();
    }
}
