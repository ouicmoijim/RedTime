using System.Diagnostics;
using System.Runtime.InteropServices;
using RedTime.Core.Apps;
using RedTime.Core.Tracking;
using RedTime.Platform.Observation;
using RedTime.Platform.Steam;

namespace RedTime.Tests;

/// <summary>Contre le vrai Windows.</summary>
public class ObservationTests
{
    private readonly WindowsProcessSource _source = new();

    [Fact]
    public void Ce_programme_de_test_est_dans_la_liste_avec_ses_details()
    {
        using var me = Process.GetCurrentProcess();
        string? exe = null;
        _source.List((id, _, name) => exe = id == me.Id ? name.ToString() : exe);
        using var handle = _source.Open((uint)me.Id);

        Assert.Equal(Path.GetFileName(Environment.ProcessPath), exe);
        Assert.Equal(Environment.ProcessPath, handle!.Path);
        Assert.Null(handle.PackageFamilyName);
        Assert.Null(handle.ExitedUtc);
        Assert.Equal(me.StartTime.ToUniversalTime(), handle.StartedUtc!.Value.UtcDateTime, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task L_heure_de_fin_exacte_reste_lisible_apres_la_fermeture()
    {
        using var child = Process.Start(new ProcessStartInfo("cmd.exe", "/c exit 3") { CreateNoWindow = true })!;
        using var handle = _source.Open((uint)child.Id);
        await child.WaitForExitAsync(TestContext.Current.CancellationToken);
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.Equal(child.ExitTime.ToUniversalTime(), handle!.ExitedUtc!.Value.UtcDateTime, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public void Un_processus_inaccessible_ne_bloque_rien() => Assert.Null(_source.Open(0));

    [Fact]
    public void L_inactivite_et_le_verrouillage_se_lisent_sans_erreur()
    {
        Assert.InRange(UserActivity.GetIdleTime(), TimeSpan.Zero, TimeSpan.FromDays(50));
        _ = UserActivity.IsSessionLocked();
        _ = UserActivity.GetForegroundProcessId(out _);
    }

    [Fact]
    public void Une_app_qui_garde_l_ecran_allume_se_voit()
    {
        const uint Continuous = 0x80000000, Display = 0x2;
        using var me = Process.GetCurrentProcess();
        Assert.SkipWhen(me.SessionId == 0, "Sans écran, Windows ignore la demande.");

        Assert.NotEqual(0u, SetThreadExecutionState(Continuous | Display));
        try
        {
            Assert.True(UserActivity.IsDisplayRequired());
        }
        finally
        {
            _ = SetThreadExecutionState(Continuous);
        }
    }

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    [Fact]
    public void Un_jeu_Steam_est_retrouve_a_partir_de_son_executable()
    {
        using var temp = new TempFolder();
        Directory.CreateDirectory(temp.File(@"steamapps\common\Mon Jeu\bin"));
        File.WriteAllText(temp.File(@"steamapps\appmanifest_1.acf"), "\"AppState\" { \"appid\" \"1\" \"name\" \"Autre\" \"installdir\" \"Mon Jeu 2\" }");
        File.WriteAllText(temp.File(@"steamapps\appmanifest_2.acf"), "\"AppState\" { \"appid\" \"2\" \"name\" \"Automata™\" \"installdir\" \"Mon Jeu\" }");
        var steam = new SteamLibrary();

        Assert.Equal(new SteamGame(2, "Automata™"), steam.FindByExecutable(temp.File(@"SteamApps\Common\mon jeu\bin\jeu.exe")));
        Assert.Null(steam.FindByExecutable(temp.File(@"steamapps\common\Inconnu\jeu.exe")));
        Assert.Null(steam.FindByExecutable(temp.File(@"steamapps\common\jeu.exe")));
        Assert.Null(steam.FindByExecutable(@"C:\Windows\explorer.exe"));
    }

    [Fact]
    public void Un_releve_complet_de_Windows_reste_rapide()
    {
        var catalog = new Tracking.FakeCatalog();
        using var table = new ProcessTable(_source, catalog, new AppResolver(catalog, new SteamLibrary()));
        table.Scan(default);

        var timer = Stopwatch.StartNew();
        for (var i = 0; i < 10; i++)
        {
            table.Scan(default);
        }

        TestContext.Current.TestOutputHelper?.WriteLine($"Relevé : {timer.Elapsed.TotalMilliseconds / 10:0.00} ms");
        Assert.InRange(timer.Elapsed.TotalMilliseconds / 10, 0, 50);
    }
}
