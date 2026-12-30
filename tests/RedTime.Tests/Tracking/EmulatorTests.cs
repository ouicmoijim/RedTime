using RedTime.Core.Apps;
using RedTime.Core.Tracking;

namespace RedTime.Tests.Tracking;

/// <summary>De la fenêtre de l'émulateur jusqu'aux sessions, avec l'horloge simulée.</summary>
public sealed class EmulatorTests : IDisposable
{
    private const string Menu = "Fritchii | v5.7 | Clang 22.1.8";
    private const string Exe = "lichii.exe";

    private readonly FakeProcesses _windows = new();
    private readonly FakeCatalog _catalog = new();
    private readonly ProcessTable _table;
    private readonly TrackerEngine _engine = new() { IdleThreshold = TimeSpan.FromMinutes(5) };
    private readonly List<TrackerEvent> _events = [];
    private double _now;
    private uint _foreground;

    public EmulatorTests()
    {
        _table = new ProcessTable(_windows, _catalog, new AppResolver(_catalog, new FakeSteam()));
        Observe();
    }

    public void Dispose() => _table.Dispose();

    [Fact]
    public void Deux_jeux_l_un_apres_l_autre_donnent_deux_sessions_et_rien_sur_l_emulateur()
    {
        Launch(10, Title("Tetris"));
        Run(300);
        Show(10, Title("Metroid"));
        Run(600);
        Kill(10);

        Assert.Equal(["Tetris 0-300", "Metroid 300-900"], Sessions());
        Assert.All(_events.Where(e => e.Type == TrackerEventType.SessionOpened), e => Assert.Equal(App("Fritchii").Id, e.HostId));
    }

    [Fact]
    public void Le_temps_au_menu_va_a_l_emulateur()
    {
        Launch(10, Menu);
        Run(60);
        Show(10, Title("Tetris"));
        Run(100);
        Show(10, Menu);
        Run(40);
        Kill(10);

        Assert.Equal(["Fritchii 0-60", "Tetris 60-160", "Fritchii 160-200"], Sessions());
    }

    [Fact]
    public void Un_titre_qui_clignote_pendant_un_chargement_ne_cree_rien()
    {
        Launch(10, Title("Tetris"));
        Run(100);
        for (var i = 0; i < 5; i++)
        {
            Show(10, Menu);
            Run(3, step: 1);
            Show(10, Title("Tetris"));
            Run(3, step: 1);
        }

        Run(70);
        Kill(10);

        Assert.Equal(["Tetris 0-200"], Sessions());
        Assert.DoesNotContain(_catalog.Apps, a => a.Name.Contains("Metroid", StringComparison.Ordinal));
    }

    [Fact]
    public void Un_releve_de_plus_ne_repousse_pas_la_confirmation_d_un_titre()
    {
        Launch(10, Title("Tetris"));
        Assert.Equal(TimeSpan.FromSeconds(5), _table.SettlesIn);

        Run(3, step: 1);
        Assert.Equal(TimeSpan.FromSeconds(2), _table.SettlesIn);

        Launch(11, Title("Metroid"));
        Assert.Equal(TimeSpan.FromSeconds(2), _table.SettlesIn);

        Run(5, step: 1);
        Assert.Null(_table.SettlesIn);
    }

    [Fact]
    public void Le_chargement_qui_precede_le_premier_titre_compte_pour_le_jeu()
    {
        Launch(10, Menu);
        Run(3, step: 1);
        Show(10, Title("Tetris"));
        Run(100);
        Kill(10);

        Assert.Equal(["Tetris 0-103"], Sessions());
    }

    [Fact]
    public void Un_emulateur_ouvert_quelques_secondes_ne_laisse_rien()
    {
        Launch(10, Menu);
        Run(3, step: 1);
        Kill(10);

        Assert.Empty(Sessions());
    }

    [Fact]
    public void Une_fenetre_qui_disparait_un_moment_ne_change_pas_le_jeu()
    {
        Launch(10, Title("Tetris"));
        Run(100);
        _windows.Windows[10] = [];
        Run(60);
        Show(10, Title("Tetris"));
        Run(40);
        Kill(10);

        Assert.Equal(["Tetris 0-200"], Sessions());
    }

    [Fact]
    public void Deux_copies_du_meme_emulateur_suivent_chacune_leur_jeu()
    {
        Launch(10, Title("Tetris"), @"C:\Jeux\A\lichii.exe");
        Run(100);
        Launch(11, Title("Metroid"), @"C:\Jeux\B\lichii.exe");
        Run(100);
        Kill(10);
        Run(100);
        Kill(11);

        Assert.Equal(["Tetris 0-200", "Metroid 100-300"], Sessions());
        Assert.Single(_catalog.Apps, a => a.Kind == AppKind.Emulator);
    }

    [Fact]
    public void Le_jeu_est_actif_quand_l_emulateur_est_devant()
    {
        Launch(10, Title("Tetris"));
        Run(20);
        _foreground = 10;
        Run(100);
        _foreground = 0;
        Run(50);
        Kill(10);

        var tetris = App("Tetris").Id;
        Assert.Equal(20, At(_events.Single(e => e.Type == TrackerEventType.ActiveOpened && e.AppId == tetris)), 10.0);
        Assert.Equal(120, At(_events.Single(e => e.Type == TrackerEventType.ActiveClosed && e.AppId == tetris)), 10.0);
    }

    [Fact]
    public void Un_jeu_deja_connu_garde_sa_fiche_quelle_que_soit_la_casse()
    {
        var known = _catalog.Add(new AppDefinition(AppKind.Game, "TETRIS", 42, []));
        Launch(10, Title("Tetris"));
        Run(60);

        Assert.Equal(known, _table.AppOf(10));
    }

    [Fact]
    public void Une_base_occupee_au_changement_de_jeu_est_retentee_sans_perdre_de_temps()
    {
        Launch(10, Title("Tetris"));
        Run(100);
        Show(10, Title("Metroid"));
        _catalog.Fails = true;
        Run(40);
        _catalog.Fails = false;
        Run(60);
        Kill(10);

        Assert.Equal(["Tetris 0-100", "Metroid 100-200"], Sessions());
    }

    [Fact]
    public void Une_app_inconnue_compte_des_que_sa_fenetre_existe_meme_derriere_une_autre()
    {
        _windows.Descriptions["studio.exe"] = "Mon Studio";
        _windows.Start(20, "studio.exe", @"C:\studio.exe", at: Utc(0));
        Run(100);
        Assert.Empty(_catalog.Apps);

        Show(20, "Projet secret");
        Run(50);
        Kill(20);

        Assert.Equal("Mon Studio", Assert.Single(_catalog.Apps).Name);
        Assert.Equal(["Mon Studio 0-150"], Sessions());
    }

    [Fact]
    public void Une_fenetre_au_premier_plan_suffit_meme_absente_de_la_barre_des_taches()
    {
        _windows.Start(20, "studio.exe", @"C:\studio.exe", at: Utc(0));
        _foreground = 20;
        Run(10);

        Assert.Equal(["studio"], _table.Running.Values.Select(r => r.App.Name));
    }

    [Theory]
    [InlineData("studio.exe", AppKind.Software)]
    [InlineData("aventure.exe", AppKind.Game)]
    public void Un_jeu_inconnu_se_reconnait_a_ses_fichiers(string exe, AppKind kind)
    {
        _windows.Games.Add("aventure.exe");
        _windows.Start(20, exe, @"C:\" + exe, at: Utc(0));
        Show(20, "Sans titre");

        Assert.Equal(kind, Assert.Single(_catalog.Apps).Kind);
    }

    [Fact]
    public void L_Explorateur_compte_seulement_quand_un_dossier_est_ouvert()
    {
        _windows.Start(20, "explorer.exe", @"C:\Windows\explorer.exe", at: Utc(0));
        Run(600);
        Assert.Empty(_catalog.Apps);

        Show(20, "Documents");
        Run(100);
        _windows.Windows[20] = [];
        Observe();
        Run(300);
        Show(20, "Images");
        Run(50);
        Kill(20);

        Assert.Equal(["Explorateur de fichiers 600-700", "Explorateur de fichiers 1000-1050"], Sessions());
    }

    [Fact]
    public void Un_navigateur_garde_pret_en_arriere_plan_n_est_pas_ouvert()
    {
        _windows.Start(20, "msedge.exe", @"C:\Edge\msedge.exe", at: Utc(0));
        _windows.Start(21, "msedge.exe", @"C:\Edge\msedge.exe", at: Utc(0));
        Run(100);
        Assert.Empty(_catalog.Apps);

        Show(21, "Nouvel onglet");
        Run(100);
        Kill(21);

        Assert.Equal(["Microsoft Edge 100-200"], Sessions());
    }

    [Theory]
    [InlineData("Discord.exe", "Discord")]
    [InlineData("Spotify.exe", "Spotify")]
    [InlineData("steam.exe", "Steam")]
    [InlineData("utweb.exe", "uTorrent Web")]
    public void Une_app_connue_compte_meme_reduite_pres_de_l_horloge(string exe, string name)
    {
        _windows.Start(20, exe, @"C:\Apps\" + exe, at: Utc(0));
        Run(100);
        Kill(20);

        Assert.Equal([$"{name} 0-100"], Sessions());
    }

    [Fact]
    public void Quand_aucune_fenetre_n_est_devant_rien_n_est_ajoute()
    {
        _windows.Start(0, "[System Process]", at: null);
        Run(200);

        Assert.Empty(_catalog.Apps);
    }

    [Fact]
    public void Un_programme_de_Windows_qui_n_est_pas_une_app_n_est_examine_qu_une_fois()
    {
        _windows.Start(20, "SearchHost.exe", @"C:\Windows\SystemApps\SearchHost.exe", at: Utc(0));
        _windows.Windows[20] = ["Recherche"];
        _foreground = 20;
        Run(600);

        Assert.Empty(_catalog.Apps);
        Assert.Equal(2, _windows.OpenCalls);
        Assert.Equal(0, _windows.OpenHandles);
    }

    [Fact]
    public void Changer_le_type_d_une_app_ouverte_vaut_tout_de_suite()
    {
        _windows.Start(20, "studio.exe", @"C:\studio.exe", at: Utc(0));
        Show(20, "Sans titre");

        Change(App("studio") with { Kind = AppKind.Game });

        Assert.Equal(AppKind.Game, Assert.Single(_table.Running).Value.App.Kind);
    }

    [Fact]
    public void Ignorer_une_app_arrete_son_suivi_et_la_remettre_le_reprend()
    {
        var app = _catalog.Add(new AppDefinition(AppKind.Software, "Studio", null, [new(MatcherType.Exe, "studio.exe")]));
        _windows.Start(20, "studio.exe", at: Utc(0));
        Run(100);

        Change(app with { Status = AppStatus.Ignored });
        Run(100);
        Assert.Equal(["Studio 0-100"], Sessions());

        // Sa fenêtre est toujours là : elle ne revient pas toute seule.
        Show(20, "Sans titre");
        Run(20);
        Assert.Empty(_table.Running);

        Change(app);
        Run(80);
        Kill(20);
        Assert.Equal(300, At(_events[^1]));
        Assert.Equal(0, _windows.OpenHandles);
    }

    [Fact]
    public void Classer_une_app_en_emulateur_ne_compte_jamais_le_temps_deux_fois()
    {
        _windows.Windows[10] = [Title("Tetris")];
        var app = _catalog.Add(new AppDefinition(AppKind.Software, "Nouveau", null, [new(MatcherType.Exe, "nouveau.exe")])
        {
            TitlePatterns = [@"\| (?<game>[^|]+) \(64-bit\) \|"],
        });
        _windows.Start(10, "nouveau.exe", at: Utc(0));
        Run(100);

        Change(app with { Kind = AppKind.Emulator });
        Run(100);
        Kill(10);

        Assert.Equal(["Nouveau 0-100", "Tetris 100-200"], Sessions());
    }

    [Fact]
    public void Ignorer_un_jeu_d_emulateur_ne_reporte_pas_son_temps_sur_le_menu()
    {
        Launch(10, Title("Tetris"));
        Run(100);

        Change(App("Tetris") with { Status = AppStatus.Ignored });
        Run(100);
        Kill(10);

        Assert.Equal(["Tetris 0-100"], Sessions());
    }

    private static string Title(string game) => $"{Menu} | {game} (64-bit) | Nvidia";

    private static DateTimeOffset Utc(double seconds) => Simulation.Origin.AddSeconds(seconds);

    private static double At(TrackerEvent e) => (e.Utc - Simulation.Origin).TotalSeconds;

    private TrackedApp App(string name) => _catalog.Apps.Single(a => a.Name == name);

    private void Launch(uint id, string title, string path = @"C:\Jeux\lichii.exe")
    {
        _windows.Start(id, Exe, path, at: Utc(_now));
        Show(id, title);
    }

    private void Show(uint id, string title)
    {
        _windows.Windows[id] = [title];
        Observe();
    }

    private void Kill(uint id)
    {
        _windows.Kill(id, Utc(_now));
        Observe();
    }

    private void Change(TrackedApp app)
    {
        _catalog.Change(app);
        _table.Invalidate();
        Observe();
    }

    private void Run(double seconds, double step = 10)
    {
        for (var end = _now + seconds; _now < end;)
        {
            _now += Math.Min(step, end - _now);
            Observe();
        }
    }

    private void Observe()
    {
        var clock = new ClockReading(Utc(_now), (long)(_now * 1000));
        try
        {
            _table.Scan(clock);
            _table.Discover(_foreground, clock);
        }
        catch (InvalidOperationException) when (_catalog.Fails)
        {
        }

        _events.AddRange(_engine.Observe(new Observation(
            clock, _table.Running, _table.Exits, _table.AppOf(_foreground)?.Id, TimeSpan.Zero)));
        _table.ClearExits();
    }

    /// <summary>« Tetris 0-300 », dans l'ordre d'ouverture.</summary>
    private List<string> Sessions()
    {
        var result = new List<string>();
        foreach (var opened in _events.Where(e => e.Type == TrackerEventType.SessionOpened))
        {
            var closed = _events.SkipWhile(e => e != opened)
                .First(e => e.Type == TrackerEventType.SessionClosed && e.AppId == opened.AppId);
            result.Add($"{_catalog.Apps.Single(a => a.Id == opened.AppId).Name} {At(opened):0}-{At(closed):0}");
        }

        return result;
    }
}
