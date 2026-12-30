using RedTime.Core.Apps;

namespace RedTime.Tests.Tracking;

public class AppResolverTests
{
    private const string GamePath = @"D:\SteamLibrary\steamapps\common\Jeu\bin\jeu.exe";

    private readonly FakeCatalog _catalog = new();
    private readonly FakeSteam _steam = new();
    private readonly AppResolver _resolver;

    public AppResolverTests() => _resolver = new AppResolver(_catalog, _steam);

    [Fact]
    public void Un_programme_inconnu_n_est_pas_suivi()
    {
        Assert.Null(_resolver.Resolve(new ProcessDetails("inconnu.exe", @"C:\inconnu.exe", null)));
        Assert.Empty(_catalog.Apps);
    }

    [Fact]
    public void Lightroom_est_reconnu_a_son_executable_quel_que_soit_son_dossier()
    {
        var app = _resolver.Resolve(new ProcessDetails("lightroom.EXE", @"E:\ailleurs\Lightroom.exe", null));

        Assert.Equal(("Lightroom Classic", AppKind.Software), (app!.Name, app.Kind));
        Assert.Same(app, _resolver.Resolve(new ProcessDetails("Lightroom.exe", null, null)));
        Assert.Single(_catalog.Apps);
    }

    [Theory]
    [InlineData("3.3.4.5118")]
    [InlineData("4.0.0.1")]
    public void Affinity_est_reconnu_a_son_paquet_apres_une_mise_a_jour(string version)
    {
        var path = $@"C:\Program Files\WindowsApps\Canva.Affinity_{version}_x64__8a0j1tnjnt4a4\App\Affinity.exe";

        var app = _resolver.Resolve(new ProcessDetails("Affinity.exe", path, "Canva.Affinity_8a0j1tnjnt4a4"));

        Assert.Equal("Affinity", app!.Name);
    }

    [Theory]
    [InlineData(@"C:\Windows\System32\RuntimeBroker.exe")]
    [InlineData(@"C:\WINDOWS\SysWOW64\dllhost.exe")]
    public void Un_assistant_de_Windows_n_est_pas_pris_pour_l_app_qu_il_sert(string path)
    {
        var details = new ProcessDetails(Path.GetFileName(path), path, "Canva.Affinity_8a0j1tnjnt4a4");

        Assert.Null(_resolver.Resolve(details));
        Assert.Empty(_catalog.Apps);
    }

    [Fact]
    public void Un_jeu_Steam_est_ajoute_une_seule_fois_avec_un_nom_propre()
    {
        _steam.Install(GamePath, 524220, "NieR:Automata™");

        var app = _resolver.Resolve(new ProcessDetails("jeu.exe", GamePath, null));

        Assert.Equal(("NieR:Automata", AppKind.Game, 524220), (app!.Name, app.Kind, app.SteamAppId));
        Assert.Same(app, _resolver.Resolve(new ProcessDetails("jeu.exe", GamePath, null)));
    }

    [Fact]
    public void Blender_installe_par_Steam_est_un_logiciel()
    {
        _steam.Install(GamePath, 365670, "Blender");

        Assert.Equal(AppKind.Software, _resolver.Resolve(new ProcessDetails("blender.exe", GamePath, null))!.Kind);
    }

    [Fact]
    public void Les_composants_partages_de_Steam_ne_sont_pas_des_jeux()
    {
        _steam.Install(GamePath, 228980, "Steamworks Common Redistributables");

        Assert.Null(_resolver.Resolve(new ProcessDetails("vc_redist.exe", GamePath, null)));
    }

    [Fact]
    public void Une_app_ignoree_ne_revient_pas_quand_on_la_rouvre()
    {
        var process = new ProcessDetails("studio.exe", @"C:\studio.exe", null);
        _catalog.Change(_resolver.Discover(process, "Studio")! with { Status = AppStatus.Ignored });

        Assert.Null(_resolver.Resolve(process));
        Assert.Null(_resolver.Discover(process, "Studio"));
        Assert.Single(_catalog.Apps);
    }

    [Theory]
    [InlineData("MATLAB.exe")]
    [InlineData("MATLABWindow.exe")]
    public void MATLAB_est_reconnu_par_son_calcul_et_par_ses_fenetres(string exe)
    {
        var app = _resolver.Resolve(new ProcessDetails(exe, @"C:\Program Files\MATLAB\R2026b\bin\win64\" + exe, null));

        Assert.Equal(("MATLAB", AppKind.Software), (app!.Name, app.Kind));
    }

    [Theory]
    [InlineData("Studio.exe", @"C:\Apps\Studio 4.2\Studio.exe", null, "Studio™  Pro", "Studio Pro", MatcherType.Exe, "Studio.exe")]
    [InlineData("Studio.exe", null, null, null, "Studio", MatcherType.Exe, "Studio.exe")]
    [InlineData("Launcher.exe", @"C:\Jeux\Mon jeu\Launcher.exe", null, "", "Launcher", MatcherType.Path, @"C:\Jeux\Mon jeu\Launcher.exe")]
    [InlineData("App.exe", @"C:\Program Files\WindowsApps\Studio.App_1.0_x64__abc\App.exe", "Studio.App_abc", "Studio", "Studio", MatcherType.Package, "Studio.App_abc")]
    public void Une_app_inconnue_est_ajoutee_avec_un_nom_lisible(
        string exe, string? path, string? package, string? description, string name, MatcherType type, string value)
    {
        var app = _resolver.Discover(new ProcessDetails(exe, path, package), description);

        Assert.Equal((name, AppStatus.Tracked), (app!.Name, app.Status));
        Assert.Equal([new AppMatcher(type, value)], _catalog.MatchersOf(app));
    }

    [Theory]
    [InlineData("LockApp.exe", @"C:\Windows\SystemApps\LockApp.exe")]
    [InlineData("rundll32.exe", @"C:\WINDOWS\System32\rundll32.exe")]
    [InlineData("RedTime.UI.exe", @"C:\RedTime\ui\RedTime.UI.exe")]
    [InlineData("GameOverlayUI64.exe", @"C:\Steam\GameOverlayUI64.exe")]
    [InlineData("CrashReportClient.exe", @"D:\Jeux\CrashReportClient.exe")]
    [InlineData("MonJeu_Setup.exe", @"C:\Users\moi\MonJeu_Setup.exe")]
    [InlineData("wallpaper64.exe", GamePath)]
    public void RedTime_les_installateurs_et_les_rouages_de_Windows_ne_sont_pas_des_apps(string exe, string path)
    {
        _steam.Install(GamePath, 431960, "Wallpaper Engine");

        Assert.Null(_resolver.Discover(new ProcessDetails(exe, path, null), null));
        Assert.Empty(_catalog.Apps);
    }

    [Theory]
    [InlineData("explorer.exe", @"C:\WINDOWS\explorer.exe", null, "Explorateur de fichiers")]
    [InlineData("Taskmgr.exe", @"C:\Windows\System32\Taskmgr.exe", null, "Gestionnaire des tâches")]
    [InlineData("SystemSettings.exe", @"C:\Windows\ImmersiveControlPanel\SystemSettings.exe", "windows.immersivecontrolpanel_cw5n1h2txyewy", "Paramètres de Windows")]
    [InlineData("Notepad.exe", @"C:\Program Files\WindowsApps\Notepad.exe", "Microsoft.WindowsNotepad_8wekyb3d8bbwe", "Bloc-notes")]
    [InlineData("chrome.exe", @"C:\Chrome\chrome.exe", null, "Google Chrome")]
    public void Un_outil_de_Windows_ou_un_navigateur_attend_sa_fenetre_pour_compter(string exe, string path, string? package, string name)
    {
        var process = new ProcessDetails(exe, path, package);
        Assert.Null(_resolver.Resolve(process));

        Assert.Equal((name, AppKind.Software), (_resolver.Discover(process, "Autre nom")!.Name, _catalog.Apps.Single().Kind));
        Assert.True(Presets.NeedsWindow(process));
        Assert.NotNull(_resolver.Resolve(process));
    }

    [Fact]
    public void uTorrent_Web_est_reconnu_meme_sans_fenetre() =>
        Assert.Equal("uTorrent Web", _resolver.Resolve(new ProcessDetails("utweb.exe", @"C:\uTorrent Web\utweb.exe", null))!.Name);

    [Theory]
    [InlineData("claude.exe", null, "Claude")]
    [InlineData("Claude.exe", "Claude_pzs8sxrjxfjjc", "Claude")]
    [InlineData("ChatGPT.exe", "OpenAI.ChatGPT-Desktop_2p2nqsd0c76g0", "ChatGPT")]
    [InlineData("LM Studio.exe", null, "LM Studio")]
    [InlineData("Code.exe", null, "Visual Studio Code")]
    [InlineData("WINWORD.EXE", null, "Word")]
    [InlineData("soffice.bin", null, "LibreOffice")]
    [InlineData("Discord.exe", null, "Discord")]
    [InlineData("SpotifyLauncher.exe", "SpotifyAB.SpotifyMusic_zpdnekdrzrea0", "Spotify")]
    [InlineData("steamwebhelper.exe", null, "Steam")]
    [InlineData("LeagueClientUx.exe", null, "League of Legends (client)")]
    [InlineData("Modrinth App.exe", null, "Modrinth App")]
    public void Les_logiciels_courants_ont_leur_vrai_nom(string exe, string? package, string name)
    {
        var app = _resolver.Resolve(new ProcessDetails(exe, @"C:\Apps\" + exe, package));

        Assert.Equal((name, AppKind.Software, AppStatus.Tracked), (app!.Name, app.Kind, app.Status));
    }

    [Fact]
    public void Une_nouvelle_version_garde_la_meme_fiche()
    {
        var app = _resolver.Resolve(new ProcessDetails("gimp-2.10.exe", null, null));

        Assert.Equal("GIMP", app!.Name);
        Assert.Same(app, _resolver.Resolve(new ProcessDetails("gimp-3.exe", null, null)));
        Assert.Same(app, _resolver.Resolve(new ProcessDetails("gimp.exe", null, null)));
        Assert.Null(_resolver.Resolve(new ProcessDetails("gimpel.exe", null, null)));
        Assert.Null(_resolver.Resolve(new ProcessDetails("VegasInfinite.exe", null, null)));
        Assert.Single(_catalog.Apps);
    }

    [Theory]
    [InlineData("VALORANT-Win64-Shipping.exe", @"C:\Riot Games\VALORANT\live\VALORANT-Win64-Shipping.exe", "VALORANT")]
    [InlineData("RobloxPlayerBeta.exe", null, "Roblox")]
    [InlineData("game.exe", @"D:\Epic Games\Alan Wake 2\bin\game.exe", "Alan Wake 2")]
    [InlineData("ForzaHorizon5.exe", @"C:\XboxGames\Forza Horizon 5\Content\ForzaHorizon5.exe", "Forza Horizon 5")]
    [InlineData("witcher3.exe", @"C:\GOG Games\The Witcher 3\bin\x64\witcher3.exe", "The Witcher 3")]
    [InlineData("javaw.exe", @"C:\Users\moi\AppData\Roaming\.minecraft\runtime\bin\javaw.exe", "Minecraft")]
    [InlineData("javaw.exe", @"C:\Program Files\Java\bin\javaw.exe", null)]
    [InlineData("Launcher.exe", @"C:\Program Files\Rockstar Games\Launcher\Launcher.exe", null)]
    [InlineData("CrashReportClient.exe", @"D:\Epic Games\Alan Wake 2\Engine\CrashReportClient.exe", null)]
    [InlineData("lisez-moi.exe", @"D:\Epic Games\lisez-moi.exe", null)]
    public void Un_jeu_d_une_autre_boutique_est_reconnu(string exe, string? path, string? name)
    {
        var app = _resolver.Resolve(new ProcessDetails(exe, path, null));

        Assert.Equal(name, app?.Name);
        Assert.True(app is null or { Kind: AppKind.Game, Status: AppStatus.Tracked });
    }

    [Fact]
    public void Un_jeu_connu_lance_depuis_Steam_garde_sa_fiche_Steam()
    {
        _steam.Install(GamePath, 252950, "Rocket League®");

        var app = _resolver.Resolve(new ProcessDetails("RocketLeague.exe", GamePath, null));

        Assert.Equal(("Rocket League", 252950), (app!.Name, app.SteamAppId));
    }

    [Fact]
    public void Un_emulateur_installe_par_Steam_reste_un_emulateur()
    {
        _steam.Install(GamePath, 1118310, "RetroArch");

        Assert.Equal(AppKind.Emulator, _resolver.Resolve(new ProcessDetails("retroarch.exe", GamePath, null))!.Kind);
    }

    [Fact]
    public void Un_jeu_connu_puis_ignore_ne_revient_pas()
    {
        var process = new ProcessDetails("RobloxPlayerBeta.exe", @"C:\Roblox\RobloxPlayerBeta.exe", null);
        _catalog.Change(_resolver.Resolve(process)! with { Status = AppStatus.Ignored });

        Assert.Null(_resolver.Resolve(process));
        Assert.Null(_resolver.Discover(process, "Roblox"));
        Assert.Single(_catalog.Apps);
    }

    [Theory]
    [InlineData(MatcherType.Exe, "Lightroom.exe", AppTopic.Photo)]
    [InlineData(MatcherType.Exe, "gimp*.exe", AppTopic.Design)]
    [InlineData(MatcherType.Exe, "gimp-3.exe", AppTopic.Design)]
    [InlineData(MatcherType.Package, "Canva.Affinity_8a0j1tnjnt4a4", AppTopic.Design)]
    [InlineData(MatcherType.Exe, "inconnu.exe", null)]
    [InlineData(MatcherType.Path, @"C:\Lightroom.exe", null)]
    public void Le_sujet_d_une_app_connue_se_retrouve(MatcherType type, string value, AppTopic? topic) =>
        Assert.Equal(topic, Presets.TopicOf(new AppMatcher(type, value)));

    [Fact]
    public void Le_critere_le_plus_precis_l_emporte()
    {
        _catalog.Add(new AppDefinition(AppKind.Game, "Par nom", null, [new(MatcherType.Exe, "jeu.exe")]));
        var byPath = _catalog.Add(new AppDefinition(AppKind.Game, "Par chemin", null, [new(MatcherType.Path, @"C:\a\jeu.exe")]));

        Assert.Same(byPath, _resolver.Resolve(new ProcessDetails("jeu.exe", @"C:\a\jeu.exe", null)));
    }

    [Fact]
    public void Lit_un_manifeste_Steam()
    {
        const string Manifest = """
            "AppState"
            {
            	"appid"		"367520"
            	"Universe"		"1"
            	"name"		"Un \"Jeu\" : le retour"
            	"StateFlags"		"4"
            	"installdir"		"Un Jeu"
            	"InstalledDepots"
            	{
            		"367521"
            		{
            			"name"		"piège"
            		}
            	}
            	"UserConfig"
            	{
            		"language"		"french"
            	}
            }
            """;

        Assert.Equal(new SteamManifest(367520, "Un \"Jeu\" : le retour", "Un Jeu"), SteamManifest.Parse(Manifest));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\"AppState\" { \"appid\" \"12\" ")]
    [InlineData("\"AppState\" { \"appid\" \"abc\" \"name\" \"Jeu\" \"installdir\" \"Jeu\" }")]
    [InlineData("\"AppState\" { \"appid\" \"12\" \"name\" \"Jeu\" \"installdir\" \"\" }")]
    public void Un_manifeste_incomplet_est_ignore(string text) => Assert.Null(SteamManifest.Parse(text));
}
