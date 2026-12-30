using RedTime.Core.Apps;
using RedTime.Core.Tracking;
using RedTime.Platform;
using RedTime.Platform.Observation;
using RedTime.Platform.Steam;

namespace RedTime.Tests.Linux;

public class LinuxPlatformTests
{
    [Theory]
    [InlineData("0::/user.slice/user@1000.service/app.slice/app-flatpak-com.spotify.Client-3107.scope", "com.spotify.Client", true)]
    [InlineData("0::/user.slice/user@1000.service/app.slice/app-gnome-org.gnome.Nautilus-3107.scope\n", "org.gnome.Nautilus", false)]
    [InlineData("0::/user.slice/user@1000.service/app.slice/app-org.kde.dolphin@9f3b.service", "org.kde.dolphin", false)]
    [InlineData("0::/user.slice/user@1000.service/app.slice/app-code\\x2doss@9f3b.service", "code-oss", false)]
    [InlineData("0::/user.slice/user@1000.service/app.slice/app-Hyprland-kitty-55.scope/interne", "kitty", false)]
    [InlineData("0::/user.slice/user@1000.service/app.slice/dbus.slice/dbus-:1.2-org.gnome.Console@0.service", "org.gnome.Console", false)]
    [InlineData("0::/user.slice/user@1000.service/app.slice/snap.firefox.firefox-1a2b-3c4d.scope", "firefox", true)]
    [InlineData("0::/user.slice/user@1000.service/session.slice/plasma-plasmashell.service", null, false)]
    [InlineData("0::/user.slice/user-1000.slice/session-2.scope", null, false)]
    [InlineData("0::/", null, false)]
    [InlineData(null, null, false)]
    public void Le_bureau_dit_a_quelle_app_un_processus_appartient(string? cgroup, string? id, bool isSandboxed) =>
        Assert.Equal(id is null ? null : new UnitName(id, isSandboxed), UnitName.Parse(cgroup));

    [Fact]
    public void Une_heure_de_debut_illisible_ne_bloque_rien()
    {
        Assert.Null(ProcStat.Parse(null));
        Assert.Null(ProcStat.Parse("12 (x"));
        Assert.Null(ProcStat.Parse("12 (x) S 1"));
    }

    [Theory]
    [InlineData(null, "fr_CA.UTF-8", true)]
    [InlineData(null, "en_CA.UTF-8", false)]
    [InlineData("fr:en", "en_US.UTF-8", true)]
    [InlineData("en:fr", "fr_FR.UTF-8", false)]
    [InlineData(null, "frp_IT.UTF-8", false)]
    [InlineData("", "", false)]
    public void La_langue_est_celle_de_la_session(string? preferred, string locale, bool french) =>
        Assert.Equal(french, SystemLanguage.Reads(preferred, null, locale));

    [Fact]
    public void Un_fichier_du_bureau_se_lit_sans_ses_actions()
    {
        var entry = DesktopEntry.Parse(
            "a",
            ["# note", "[Desktop Entry]", "Name = Éditeur", "Name[de]=Bearbeiter", "Exec=\"/opt/a b/x\" %F", "StartupWMClass=Ed", "Icon=ed", "", "[Desktop Action n]", "Name=Nouveau"],
            french: false)!;

        Assert.Equal(("Éditeur", "Ed", "ed"), (entry.Name, entry.WindowClass, entry.Icon));
        Assert.Null(DesktopEntry.Parse("a", ["[Desktop Entry]", "Exec=x"], french: false));
    }

    [Fact]
    public void Une_app_se_retrouve_par_identifiant_par_classe_ou_par_programme()
    {
        using var temp = new TempFolder();
        File.WriteAllText(temp.File("org.a.A.desktop"), "[Desktop Entry]\nName=A\nExec=/usr/bin/aa --x\n");
        File.WriteAllText(temp.File("b.desktop"), "[Desktop Entry]\nName=B\nExec=bb\nStartupWMClass=ClasseB\n");
        var entries = new DesktopEntries([temp.File("absent"), temp.Path]);

        Assert.Equal("A", entries.Find("org.a.A", null)?.Name);
        Assert.Equal("B", entries.Find("classeb", null)?.Name);
        Assert.Equal("A", entries.Find(null, "aa")?.Name);
        Assert.Null(entries.Find("../b", "cc"));
    }

    [Fact]
    public void Steam_est_cherche_partout_ou_il_s_installe()
    {
        using var temp = new TempFolder();
        Assert.Null(SteamFolder.Find(temp.Path));

        Directory.CreateDirectory(temp.File(".var/app/com.valvesoftware.Steam/.local/share/Steam/steamapps"));
        Assert.Contains("com.valvesoftware.Steam", SteamFolder.Find(temp.Path), StringComparison.Ordinal);
    }

    [Fact]
    public void Le_demarrage_avec_la_session_est_un_fichier_que_le_bureau_peut_desactiver()
    {
        using var temp = new TempFolder();
        var entry = new StartupEntry("/opt/mes jeux/redtime", temp.File("autostart"));
        Assert.False(entry.IsEnabled);
        entry.Forget();

        entry.Set(true);
        Assert.True(entry.IsEnabled);
        Assert.False(new StartupEntry("/autre/redtime", temp.File("autostart")).IsEnabled);
        var file = Directory.GetFiles(temp.File("autostart")).Single();
        Assert.Contains("Exec=\"/opt/mes jeux/redtime\" --background", File.ReadAllLines(file));

        File.AppendAllText(file, "X-GNOME-Autostart-enabled=false\n");
        Assert.False(entry.IsEnabled);

        entry.Set(true);
        new StartupEntry("/autre/redtime", temp.File("autostart")).Forget();
        Assert.True(entry.IsEnabled);
        entry.Set(false);
        Assert.False(entry.IsEnabled);
    }

    [Fact]
    public async Task Les_messages_arrivent_par_la_connexion()
    {
        var id = Guid.NewGuid().ToString("N");
        var received = System.Threading.Channels.Channel.CreateUnbounded<InstanceCommand>();
        using (new InstanceListener(InstanceRole.Agent, id, c => received.Writer.TryWrite(c)))
        {
            Assert.True(InstanceSignal.IsRunning(InstanceRole.Agent, id));
            Assert.False(InstanceSignal.IsRunning(InstanceRole.Ui, id));
            foreach (var command in Enum.GetValues<InstanceCommand>())
            {
                Assert.True(InstanceSignal.Send(InstanceRole.Agent, id, command));
                Assert.Equal(command, await received.Reader.ReadAsync(TestContext.Current.CancellationToken));
            }
        }

        Assert.False(InstanceSignal.IsRunning(InstanceRole.Agent, id));
    }

    [Fact]
    public void Les_noms_Linux_ne_se_contredisent_pas()
    {
        // Le gestionnaire de dossiers de KDE et l'émulateur portent le même nom.
        Assert.Equal(AppKind.Software, Presets.Find(new ProcessDetails("dolphin", "/usr/bin/dolphin", null))!.Kind);
        Assert.Equal(AppKind.Emulator, Presets.Find(new ProcessDetails("dolphin-emu", "/usr/bin/dolphin-emu", null))!.Kind);
        Assert.Equal(AppKind.Emulator, Presets.Find(new ProcessDetails("Dolphin.exe", null, null))!.Kind);
        Assert.Equal("GIMP", Presets.Find(new ProcessDetails("gimp-3.0", "/usr/bin/gimp-3.0", null))!.Name);
        Assert.Equal("GIMP", Presets.Find(new ProcessDetails("gimp", "/usr/bin/gimp", null))!.Name);
        Assert.Null(Presets.Find(new ProcessDetails("gimpressionist", null, null)));
        Assert.All(LinuxApps.Names, name => Assert.False(Presets.IsNeverTracked(name), name));
    }

    [Fact]
    public void Une_base_venue_de_Windows_garde_ses_fiches()
    {
        var catalog = new Tracking.FakeCatalog();
        var krita = catalog.Add(new AppDefinition(AppKind.Software, "Krita", null, [new(MatcherType.Exe, "krita.exe")]));
        var chrome = catalog.Add(new AppDefinition(AppKind.Software, "Google Chrome", null, [new(MatcherType.Exe, "chrome.exe")]));
        var resolver = new AppResolver(catalog, new Tracking.FakeSteam());

        Assert.Equal(krita, resolver.Resolve(new ProcessDetails("krita", "/usr/bin/krita", null)));
        Assert.Equal(chrome, resolver.Discover(new ProcessDetails("chrome", "/opt/google/chrome/chrome", null), "Google Chrome"));
        Assert.Equal(2, catalog.Apps.Count());
    }

    [Fact]
    public void Le_suivi_complet_reste_correct_quand_les_fenetres_changent()
    {
        var windows = new WindowList();
        var log = new List<string>();
        windows.Changed += () => log.Add("change");
        windows.Activated += () => log.Add($"devant {windows.Active?.Id}");

        windows.Replace([new DesktopWindow("a", 1, "x"), new DesktopWindow("b", 2, "y")], "a");
        windows.Activate("b");
        windows.Activate("b");
        windows.Remove("a");
        windows.Clear();

        Assert.Equal(["change", "change", "devant a", "devant b", "change", "change", "devant "], log);
        Assert.Null(windows.Active);
    }
}
