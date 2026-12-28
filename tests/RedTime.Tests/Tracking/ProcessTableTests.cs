using RedTime.Core.Apps;
using RedTime.Core.Tracking;

namespace RedTime.Tests.Tracking;

public sealed class ProcessTableTests : IDisposable
{
    private readonly FakeProcesses _windows = new();
    private readonly FakeCatalog _catalog = new();
    private readonly ProcessTable _table;
    private readonly TrackedApp _game;

    public ProcessTableTests()
    {
        _game = _catalog.Add(new AppDefinition(AppKind.Game, "Jeu", null, [new(MatcherType.Exe, "jeu.exe")]));
        _table = new ProcessTable(_windows, _catalog, new AppResolver(_catalog, new FakeSteam()));
    }

    public void Dispose() => _table.Dispose();

    [Fact]
    public void Seules_les_apps_suivies_apparaissent()
    {
        _windows.Start(10, "explorer.exe");
        _windows.Start(11, "jeu.exe");
        _table.Scan(default);

        Assert.Equal([_game.Id], _table.Running.Keys);
        Assert.Equal(_game, _table.AppOf(11));
        Assert.Null(_table.AppOf(10));
    }

    [Fact]
    public void Deux_processus_de_la_meme_app_forment_une_seule_session()
    {
        var start = Simulation.Origin;
        _windows.Start(11, "jeu.exe", at: start.AddSeconds(5));
        _windows.Start(12, "jeu.exe", at: start);
        _table.Scan(default);
        Assert.Equal(start, Assert.Single(_table.Running).Value.StartedUtc);

        _windows.Kill(12, start.AddSeconds(50));
        _table.Scan(default);
        Assert.Single(_table.Running);

        _windows.Kill(11, start.AddSeconds(90));
        _table.Scan(default);
        Assert.Empty(_table.Running);
        Assert.Equal(start.AddSeconds(90), _table.Exits[_game.Id]);
    }

    [Fact]
    public void Un_numero_de_processus_reutilise_n_est_pas_confondu_avec_l_ancien()
    {
        _windows.Start(11, "bloc-notes.exe");
        _table.Scan(default);
        Assert.Empty(_table.Running);

        _windows.Start(11, "jeu.exe");
        _table.Scan(default);
        Assert.Single(_table.Running);
    }

    [Fact]
    public void Un_numero_reutilise_apres_un_jeu_protege_termine_bien_le_jeu()
    {
        _windows.Start(11, "jeu.exe", isProtected: true);
        _table.Scan(default);
        Assert.Single(_table.Running);

        _windows.Start(11, "autre.exe");
        _table.Scan(default);

        Assert.Empty(_table.Running);
        Assert.Null(_table.Exits[_game.Id]);
    }

    [Fact]
    public void Un_processus_termine_mais_encore_liste_est_bien_ferme()
    {
        _windows.ListExited = true;
        _windows.Start(11, "jeu.exe");
        _table.Scan(default);
        _windows.Kill(11);

        _table.Refresh(default);

        Assert.Empty(_table.Running);
        Assert.Contains(_game.Id, _table.Exits.Keys);
    }

    [Fact]
    public void Chaque_processus_n_est_examine_qu_une_fois_et_seuls_les_suivis_restent_ouverts()
    {
        for (uint id = 100; id < 400; id++)
        {
            _windows.Start(id, "service.exe");
        }

        _windows.Start(11, "jeu.exe");
        for (var i = 0; i < 10; i++)
        {
            _table.Scan(default);
        }

        Assert.Equal(301, _windows.OpenCalls);
        Assert.Equal(1, _windows.OpenHandles);

        _table.Dispose();
        Assert.Equal(0, _windows.OpenHandles);
    }

    [Fact]
    public void Un_echec_de_la_base_est_signale_puis_retente()
    {
        _windows.Start(11, "jeu.exe");
        _windows.Start(12, "Lightroom.exe");
        _catalog.Fails = true;

        Assert.Throws<InvalidOperationException>(() => _table.Scan(default));
        Assert.Equal([_game.Id], _table.Running.Keys);
        Assert.Equal(1, _windows.OpenHandles);

        _catalog.Fails = false;
        _table.Scan(default);
        Assert.Equal(2, _table.Running.Count);
    }
}
