using RedTime.Core.Apps;
using RedTime.Core.Tracking;
using RedTime.Platform.Observation;
using RedTime.Tests.Tracking;

namespace RedTime.Tests.Linux;

public sealed class LinuxProcessTests : IDisposable
{
    private const string Session = "0::/user.slice/user-1000.slice/user@1000.service/app.slice/";

    private readonly TempFolder _temp = new();
    private readonly FakeProc _proc = new();
    private readonly WindowList _windows = new();
    private readonly FakeCatalog _catalog = new();
    private readonly SteamById _steam = new();
    private readonly LinuxProcessSource _source;
    private readonly ProcessTable _table;

    public LinuxProcessTests()
    {
        _source = new LinuxProcessSource(_proc, _windows, new DesktopEntries([_temp.Path]), () => Simulation.Origin);
        _table = new ProcessTable(_source, _catalog, new AppResolver(_catalog, _steam));
    }

    public void Dispose()
    {
        _table.Dispose();
        _temp.Dispose();
    }

    [Fact]
    public void Un_logiciel_connu_compte_des_qu_il_tourne()
    {
        _proc.Start(10, "/usr/bin/krita");
        Look();

        Assert.Equal("Krita", Running());
        Assert.Contains(_catalog.MatchersOf(_catalog.Apps.Single()), m => m is { Type: MatcherType.Exe, Value: "krita" });
    }

    [Fact]
    public void Un_programme_inconnu_compte_des_qu_il_montre_une_fenetre()
    {
        Entry("org.exemple.Atelier", "Name=Atelier\nName[fr]=Atelier de dessin\nExec=env A=1 /opt/atelier/bin/atelier %U\nCategories=Graphics;");
        _proc.Start(10, "/opt/atelier/bin/atelier");
        Look();
        Assert.Null(Running());

        _windows.Add(new DesktopWindow("a", 10, "org.exemple.Atelier"));
        Look();
        Assert.Equal("Atelier de dessin", Running());
        Assert.Equal(AppKind.Software, _catalog.Apps.Single().Kind);
    }

    [Fact]
    public void Le_fichier_du_bureau_dit_que_c_est_un_jeu()
    {
        Entry("net.supertuxkart.SuperTuxKart", "Name=SuperTuxKart\nExec=supertuxkart\nCategories=Game;ArcadeGame;");
        _proc.Start(10, "/usr/bin/supertuxkart");
        _windows.Add(new DesktopWindow("a", 10, ""));
        Look();

        Assert.Equal(("SuperTuxKart", AppKind.Game), (Running(), _catalog.Apps.Single().Kind));
    }

    [Fact]
    public void Un_jeu_Windows_porte_le_nom_de_son_programme_et_non_celui_de_Wine()
    {
        _proc.Start(10, "/usr/lib/wine/x86_64-unix/wine64-preloader", command: [@"C:\windows\system32\services.exe"]);
        _proc.Start(11, "/usr/bin/wine64-preloader", command: [@"Z:\home\moi\Games\Heroic\Alan Wake 2\AlanWake2.exe", "-dx12"]);
        _proc.Start(12, "/usr/bin/wineserver");
        Look();

        Assert.Equal("Alan Wake 2", Running());
        using var handle = _source.Open(11);
        Assert.Equal("/home/moi/Games/Heroic/Alan Wake 2/AlanWake2.exe", handle!.Path);
        Assert.Null(_source.Open(10));
        Assert.Null(_source.Open(12));
    }

    [Theory]
    [InlineData(@"C:\Jeux\Un\un.exe", "/home/moi/.wine/drive_c/Jeux/Un", "/home/moi/.wine/drive_c/Jeux/Un/un.exe")]
    [InlineData(@"C:\Jeux\Un\un.exe", "/home/moi/.wine/drive_c", "/home/moi/.wine/drive_c/Jeux/Un/un.exe")]
    [InlineData(@"C:\Jeux\Un\un.exe", "/home/moi", @"C:\Jeux\Un\un.exe")]
    [InlineData(@"z:\jeux\un.exe", null, "/jeux/un.exe")]
    public void Le_disque_de_Wine_est_retrouve_sur_celui_de_Linux(string command, string? folder, string expected)
    {
        Assert.Equal(new WineProgram("un.exe", expected), WineProgram.Parse([command], folder));
        Assert.Equal(new WineProgram("un.exe", expected), WineProgram.Parse(["wine", command], folder));
    }

    [Fact]
    public void Un_jeu_Steam_est_reconnu_par_le_numero_que_Steam_donne()
    {
        _steam.Games[374320] = "DARK SOULS™ III";
        _proc.Start(20, "/home/moi/.local/share/Steam/ubuntu12_32/reaper", command: ["reaper", "SteamLaunch", "AppId=374320", "--", "proton"]);
        _proc.Start(21, "/usr/bin/bash", 20);
        _proc.Start(22, "/usr/bin/python3.12", 21);
        _proc.Start(23, "/home/moi/.local/share/Steam/steamapps/common/Proton 10.0/files/bin/wineserver", 22);
        _proc.Start(24, "/home/moi/.local/share/Steam/steamapps/common/Proton 10.0/files/bin/wine64-preloader", 1, command: [@"C:\windows\system32\steam.exe", @"Z:\jeu.exe"]);
        Look();
        Assert.Null(Running());

        _proc.Start(25, "/home/moi/.local/share/Steam/steamapps/common/Proton 10.0/files/bin/wine64-preloader", 22, command: [@"S:\common\DARK SOULS III\Game\DarkSoulsIII.exe"]);
        Look();
        Assert.Equal("DARK SOULS III", Running());
        Assert.Equal(374320, _catalog.Apps.Single().SteamAppId);
    }

    [Fact]
    public void Un_raccourci_ajoute_a_Steam_garde_son_propre_nom()
    {
        // Steam donne à ces raccourcis un numéro qui n'existe dans aucune boutique.
        _proc.Start(20, "/steam/reaper", command: ["reaper", "SteamLaunch", "AppId=3405691582", "--", "krita"]);
        _proc.Start(21, "/usr/bin/krita", 20);
        Look();

        Assert.Equal("Krita", Running());
    }

    [Fact]
    public void L_app_de_musique_n_est_pas_confondue_avec_l_outil_de_Steam()
    {
        _proc.Start(20, "/opt/REAPER/reaper", command: ["/opt/REAPER/reaper"]);
        Look();

        Assert.Equal("REAPER", Running());
    }

    [Fact]
    public void Une_app_Flatpak_est_reconnue_par_son_identifiant()
    {
        _proc.Start(10, "/app/bin/quelconque", cgroup: Session + "app-flatpak-org.kde.krita-4242.scope\n");
        Look();

        Assert.Equal("Krita", Running());
    }

    [Fact]
    public void Un_jeu_lance_par_un_Flatpak_n_est_pas_ce_Flatpak()
    {
        const string Unit = Session + "app-flatpak-net.lutris.Lutris-4242.scope";
        _proc.Start(10, "/home/moi/Games/Course/course.x86_64", cgroup: Unit);
        _windows.Add(new DesktopWindow("a", 10, "course"));
        Look();

        Assert.Equal(("course", AppKind.Game), (Running(), _catalog.Apps.Single().Kind));
    }

    [Fact]
    public void Python_et_Electron_portent_le_nom_de_l_app_qu_ils_font_tourner()
    {
        Entry("com.exemple.Notes", "Name=Mes notes\nExec=notes");
        _proc.Start(10, "/usr/lib/electron37/electron", cgroup: Session + "app-com.exemple.Notes@abcd.service");
        _proc.Start(11, "/usr/bin/python3.14");
        _windows.Add(new DesktopWindow("a", 10, "com.exemple.Notes"));
        _windows.Add(new DesktopWindow("b", 11, "net.lutris.Lutris"));
        Look();

        Assert.Equal(["Lutris", "Mes notes"], _table.Running.Select(r => _catalog.Apps.Single(a => a.Id == r.Key).Name).Order());
    }

    [Fact]
    public void Un_script_sans_nom_ne_devient_pas_une_app_qui_les_compterait_tous()
    {
        _proc.Start(10, "/usr/bin/python3.14");
        _windows.Add(new DesktopWindow("a", 10, ""));
        Look();

        Assert.Empty(_catalog.Apps);
    }

    [Fact]
    public void Un_script_lance_dans_un_terminal_n_est_pas_le_terminal()
    {
        Entry("org.kde.konsole", "Name=Konsole\nExec=konsole\nCategories=Qt;KDE;System;TerminalEmulator;");
        _proc.Start(10, "/usr/bin/python3.14", cgroup: Session + "app-org.kde.konsole-99.scope");
        Look();

        using var handle = _source.Open(10);
        Assert.Null(handle!.PackageFamilyName);
    }

    [Fact]
    public void Minecraft_est_distingue_de_son_lanceur()
    {
        _proc.Start(10, "/usr/lib/jvm/java-21/bin/java", cgroup: Session + "app-org.prismlauncher.PrismLauncher-9.scope");
        _windows.Add(new DesktopWindow("a", 10, "Minecraft 1.21.8"));
        Look();

        Assert.Equal("Minecraft", Running());
    }

    [Fact]
    public void Un_lanceur_qui_devient_le_jeu_est_relu()
    {
        _proc.SinceBoot = TimeSpan.FromSeconds(61);
        _proc.Start(10, "/usr/bin/bash", at: 60);
        Look();
        Assert.Null(Running());

        _proc.Exec(10, "/usr/bin/krita");
        Look();
        Assert.Equal("Krita", Running());
    }

    [Fact]
    public void Un_processus_deja_connu_n_est_plus_relu()
    {
        for (var i = 10; i < 300; i++)
        {
            _proc.Start(i, "/usr/bin/quelconque");
        }

        Look();
        var reads = _proc.StatReads;
        Look();
        Assert.Equal(reads, _proc.StatReads);
    }

    [Fact]
    public void La_ligne_de_commande_n_est_lue_que_pour_Wine_et_Steam()
    {
        _proc.Start(10, "/usr/bin/krita", command: ["krita", "--mot-de-passe=secret"]);
        _proc.Start(11, "/usr/bin/wine", command: ["wine", "a.exe"]);
        Look();

        Assert.Equal([11], _proc.CommandLinesRead);
    }

    [Theory]
    [InlineData("disparu")]
    [InlineData("zombie")]
    [InlineData("remplacé")]
    public void La_fin_est_vue_meme_si_le_numero_est_repris(string how)
    {
        _proc.Start(10, "/usr/bin/krita");
        using var handle = _source.Open(10);
        Assert.Null(handle!.ExitedUtc);
        Assert.Equal(Simulation.Origin - TimeSpan.FromMinutes(59), handle.StartedUtc);

        switch (how)
        {
            case "disparu":
                _proc.Kill(10);
                break;
            case "zombie":
                _proc.Zombie(10);
                break;
            default:
                _proc.Start(10, "/usr/bin/krita", at: 3000);
                break;
        }

        Assert.Equal(Simulation.Origin, handle.ExitedUtc);
    }

    [Fact]
    public void Un_processus_termine_quitte_la_liste()
    {
        _proc.Start(10, "/usr/bin/krita");
        Look();
        _proc.Kill(10);
        Look();

        Assert.Empty(_table.Running);
        Assert.Single(_table.Exits);
    }

    [Fact]
    public void Le_programme_d_un_autre_utilisateur_est_invisible()
    {
        _proc.Start(10, null);

        Assert.Null(_source.Open(10));
        Assert.Null(_source.Open(999));
        _source.List((_, _, _) => Assert.Fail("Rien à montrer."));
    }

    [Fact]
    public void Un_programme_mis_a_jour_pendant_qu_il_tourne_garde_son_nom()
    {
        _proc.Start(10, "/usr/bin/krita (deleted)");
        Look();

        Assert.Equal("Krita", Running());
    }

    [Fact]
    public void Une_fenetre_dont_le_numero_ne_veut_rien_dire_est_retrouvee_par_son_app()
    {
        _proc.Start(10, "/app/bin/krita", cgroup: Session + "app-flatpak-org.kde.krita-4242.scope");
        Look();

        // Dans son bac à sable, le programme se croit le numéro 2.
        Assert.Equal(10u, _source.ProcessOf(new DesktopWindow("a", 2, "org.kde.krita")));
        Assert.Equal(0u, _source.ProcessOf(new DesktopWindow("a", 0, "")));
        Assert.Equal(0u, _source.ProcessOf(new DesktopWindow("a", 0, "org.inconnu.App")));
    }

    [Fact]
    public void Dans_gamescope_c_est_le_jeu_qui_compte()
    {
        _proc.Start(10, "/usr/bin/gamescope-wl");
        _proc.Start(11, "/usr/bin/gamescopereaper", 10, at: 61);
        _proc.Start(12, "/usr/bin/bash", 11, at: 62);
        _proc.Start(13, "/usr/bin/wine64-preloader", 12, at: 63, command: [@"Z:\jeux\course.exe"]);
        Look();

        Assert.Equal(13u, _source.ProcessOf(new DesktopWindow("a", 10, "gamescope")));
    }

    [Fact]
    public void Le_titre_ne_se_lit_que_pour_une_fenetre_qui_en_a_donne_un()
    {
        _proc.Start(10, "/opt/eden/eden");
        _windows.Add(new DesktopWindow("a", 10, "eden"));
        Assert.Empty(_source.Titles(10));

        _windows.SetTitle("a", "Eden | v0.1 | Jeu (64-bit)");
        Assert.Equal(["Eden | v0.1 | Jeu (64-bit)"], _source.Titles(10));

        _windows.Remove("a");
        Assert.Empty(_source.Titles(10));
    }

    /// <summary>Ce que fait l'agent à chaque relevé.</summary>
    private void Look()
    {
        _table.Scan(default);
        _table.Discover(0, default);
    }

    private string? Running() =>
        _table.Running.Select(r => _catalog.Apps.Single(a => a.Id == r.Key).Name).Distinct().SingleOrDefault();

    private void Entry(string id, string text) => File.WriteAllText(_temp.File($"{id}.desktop"), $"[Desktop Entry]\nType=Application\n{text}\n");

    private sealed class SteamById : ISteamLibrary
    {
        public Dictionary<int, string> Games { get; } = [];

        public SteamGame? FindByExecutable(string path) => null;

        public SteamGame? FindById(int steamAppId) => Games.TryGetValue(steamAppId, out var name) ? new SteamGame(steamAppId, name) : null;
    }
}
