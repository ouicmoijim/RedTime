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
    [InlineData(AppStatus.Ignored)]
    [InlineData(AppStatus.Pending)]
    public void Une_app_ignoree_ou_en_attente_n_est_pas_suivie(AppStatus status)
    {
        _catalog.Add(new AppDefinition(AppKind.Software, "Ignorée", null, [new(MatcherType.Exe, "Lightroom.exe")]), status);

        Assert.Null(_resolver.Resolve(new ProcessDetails("Lightroom.exe", null, null)));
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
