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

    [Theory]
    [InlineData(AppStatus.Ignored, false)]
    [InlineData(AppStatus.Pending, true)]
    public void Une_app_ignoree_n_est_pas_suivie_mais_une_app_a_classer_l_est_deja(AppStatus status, bool isTracked)
    {
        _catalog.Add(new AppDefinition(AppKind.Software, "App", null, [new(MatcherType.Exe, "Lightroom.exe")]) { Status = status });

        Assert.Equal(isTracked, _resolver.Resolve(new ProcessDetails("Lightroom.exe", null, null)) is not null);
        Assert.Null(_resolver.Propose(new ProcessDetails("Lightroom.exe", null, null), null));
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
    public void Une_app_inconnue_est_proposee_avec_un_nom_lisible(
        string exe, string? path, string? package, string? description, string name, MatcherType type, string value)
    {
        var app = _resolver.Propose(new ProcessDetails(exe, path, package), description);

        Assert.Equal((name, AppStatus.Pending), (app!.Name, app.Status));
        Assert.Equal([new AppMatcher(type, value)], _catalog.MatchersOf(app));
    }

    [Theory]
    [InlineData("notepad.exe", @"C:\Windows\System32\notepad.exe")]
    [InlineData("explorer.exe", @"C:\WINDOWS\explorer.exe")]
    [InlineData("RedTime.UI.exe", @"C:\RedTime\ui\RedTime.UI.exe")]
    [InlineData("steamwebhelper.exe", @"C:\Steam\bin\steamwebhelper.exe")]
    [InlineData("MonJeu_Setup.exe", @"C:\Users\moi\MonJeu_Setup.exe")]
    [InlineData("wallpaper64.exe", GamePath)]
    public void Windows_RedTime_Steam_et_les_installateurs_ne_sont_jamais_proposes(string exe, string path)
    {
        _steam.Install(GamePath, 431960, "Wallpaper Engine");

        Assert.Null(_resolver.Propose(new ProcessDetails(exe, path, null), null));
        Assert.Empty(_catalog.Apps);
    }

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
