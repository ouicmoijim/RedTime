using System.Buffers.Binary;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using Microsoft.Data.Sqlite;
using RedTime.Agent;
using RedTime.Agent.Windows;
using RedTime.Platform;
using RedTime.Platform.Observation;
using RedTime.Platform.Storage;

namespace RedTime.Tests.Linux;

/// <summary>L'agent, face à de faux bureaux.</summary>
public sealed class AgentTests : IDisposable
{
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(10);

    private readonly TempFolder _temp = new();
    private readonly WindowList _windows = new();
    private readonly AgentLoop _loop = new(e => Assert.Fail(e.ToString()));
    private readonly CancellationTokenSource _stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
        _loop.Dispose();
        _temp.Dispose();
    }

    [Theory]
    [InlineData(null, "NIRI_SOCKET=/run/niri", "XDG_CURRENT_DESKTOP=niri")]
    [InlineData(null, "HYPRLAND_INSTANCE_SIGNATURE=abc", "XDG_RUNTIME_DIR=/run/user/1000")]
    [InlineData(null, "SWAYSOCK=/run/sway", "XDG_CURRENT_DESKTOP=sway")]
    [InlineData("Plasma", "XDG_CURRENT_DESKTOP=KDE", "WAYLAND_DISPLAY=wayland-0")]
    [InlineData("Gnome", "XDG_CURRENT_DESKTOP=ubuntu:GNOME", "")]
    [InlineData("Unknown", "XDG_CURRENT_DESKTOP=XFCE", "")]
    [InlineData("Unknown", "", "")]
    public void Le_bureau_est_reconnu(string? kind, string first, string second)
    {
        var variables = new[] { first, second }.Where(v => v.Length > 0).Select(v => v.Split('=')).ToDictionary(v => v[0], v => v[1]);
        var found = DesktopEnvironment.Detect(variables.GetValueOrDefault);

        if (kind is null)
        {
            Assert.NotNull(found.Address);
        }
        else
        {
            Assert.Equal((kind, null), (found.Kind.ToString(), found.Address));
        }
    }

    [Fact]
    public void Les_demandes_de_verification_ne_se_repoussent_pas()
    {
        var log = new List<string>();
        var clock = Stopwatch.StartNew();
        AgentLoop.Timer? timer = null;
        timer = _loop.CreateTimer(() =>
        {
            log.Add("réveil");
            _loop.Quit();
        });
        timer.StartIn(TimeSpan.FromMilliseconds(50));
        timer.StartIn(TimeSpan.FromSeconds(30));
        _loop.Post(() => log.Add("premier"));
        _loop.Post(() => log.Add("second"));
        _loop.Run();

        Assert.Equal(["premier", "second", "réveil"], log);
        Assert.InRange(clock.ElapsedMilliseconds, 30, 5000);
    }

    [Fact]
    public void L_inactivite_se_deduit_des_annonces()
    {
        var now = TimeSpan.FromHours(1);
        var idle = new IdleState(() => now);
        now += TimeSpan.FromMinutes(10);

        // Aucune annonce : il y a eu un geste il y a moins de 30 secondes.
        Assert.Equal(IdleState.Delay, idle.Elapsed);

        idle.OnIdle();
        now += TimeSpan.FromMinutes(5);
        Assert.Equal(TimeSpan.FromMinutes(5) + IdleState.Delay, idle.Elapsed);

        idle.OnInput();
        now += TimeSpan.FromSeconds(4);
        Assert.Equal(TimeSpan.FromSeconds(4), idle.Elapsed);
    }

    [Fact]
    public async Task Hyprland_annonce_ses_fenetres()
    {
        const string Clients = """
            [{"address":"0xaa","mapped":true,"class":"org.kde.krita","title":"secret","pid":10,"focusHistoryID":0},
             {"address":"0xbb","mapped":true,"class":"","initialClass":"eden","title":"Eden | v1 | Jeu (64-bit)","pid":11,"focusHistoryID":1}]
            """;
        using var events = Listen(".socket2.sock");
        using var answers = Listen(".socket.sock");
        _ = Task.Run(async () =>
        {
            while (true)
            {
                using var client = await answers.AcceptAsync(_stop.Token);
                var buffer = new byte[100];
                var length = await client.ReceiveAsync(buffer, _stop.Token);
                Assert.Equal("j/clients", Encoding.UTF8.GetString(buffer, 0, length));
                await client.SendAsync(Encoding.UTF8.GetBytes(Clients), _stop.Token);
            }
        }, _stop.Token);
        var feed = new HyprlandFeed(_temp.Path, Sink()).ListenAsync(_stop.Token);
        using var desktop = await events.AcceptAsync(_stop.Token);

        await Until(() => _windows.Active?.AppId == "org.kde.krita");
        Assert.Null(TitleOf("aa"));
        Assert.Equal("Eden | v1 | Jeu (64-bit)", TitleOf("bb"));

        await SendAsync(desktop, "windowtitlev2>>aa,autre secret\nwindowtitlev2>>bb,Eden | v1 | Un, deux (64-bit)\nactivewindowv2>>bb\n");
        await Until(() => _windows.Active?.AppId == "eden");
        Assert.Null(TitleOf("aa"));
        Assert.Equal("Eden | v1 | Un, deux (64-bit)", TitleOf("bb"));

        await SendAsync(desktop, "closewindow>>bb\nactivewindowv2>>\n");
        await Until(() => _windows.Active is null && _windows.All.Count() == 1);
        desktop.Dispose();
        await feed.WaitAsync(s_patience, _stop.Token);
    }

    [Fact]
    public async Task Sway_donne_l_arbre_de_ses_fenetres()
    {
        const string Tree = """
            {"id":1,"type":"root","nodes":[{"id":2,"nodes":[
              {"id":5,"pid":10,"app_id":"org.kde.krita","name":"secret","focused":true,"nodes":[],"floating_nodes":[]}],
              "floating_nodes":[{"id":6,"pid":11,"app_id":null,"window_properties":{"class":"eden"},"name":"Eden | v1 | Jeu (64-bit)","focused":false}]}]}
            """;
        using var server = Listen("sway");
        var feed = new SwayFeed(_temp.File("sway"), Sink()).ListenAsync(_stop.Token);
        using var desktop = await server.AcceptAsync(_stop.Token);
        Assert.Equal((2u, """["window","workspace"]"""), await ReceiveSwayAsync(desktop));
        Assert.Equal((4u, ""), await ReceiveSwayAsync(desktop));

        await SendSwayAsync(desktop, 2, """{"success":true}""");
        await SendSwayAsync(desktop, 4, Tree);
        await Until(() => _windows.Active?.AppId == "org.kde.krita");
        Assert.Equal(["eden", "org.kde.krita"], _windows.All.Select(w => w.AppId).Order());
        Assert.Null(TitleOf("5"));
        Assert.Equal("Eden | v1 | Jeu (64-bit)", TitleOf("6"));

        // Le titre d'une autre app ne provoque aucune question; un changement de fenêtre, oui.
        await SendSwayAsync(desktop, 0x80000003, """{"change":"title","container":{"id":5}}""");
        await SendSwayAsync(desktop, 0x80000003, """{"change":"focus","container":{"id":6}}""");
        Assert.Equal((4u, ""), await ReceiveSwayAsync(desktop));
        await SendSwayAsync(desktop, 4, Tree.Replace("\"focused\":true", "\"focused\":0", StringComparison.Ordinal).Replace("\"focused\":false", "\"focused\":true", StringComparison.Ordinal));
        await Until(() => _windows.Active?.AppId == "eden");
        desktop.Dispose();
        await feed.WaitAsync(s_patience, _stop.Token);
    }

    [Fact]
    public async Task Niri_annonce_chaque_changement()
    {
        using var server = Listen("niri");
        var feed = new NiriFeed(_temp.File("niri"), Sink()).ListenAsync(_stop.Token);
        using var desktop = await server.AcceptAsync(_stop.Token);
        var buffer = new byte[100];
        var length = await desktop.ReceiveAsync(buffer, _stop.Token);
        Assert.Equal("\"EventStream\"\n", Encoding.UTF8.GetString(buffer, 0, length));

        await SendAsync(desktop, """
            {"Ok":"Handled"}
            {"WorkspacesChanged":{"workspaces":[]}}
            {"WindowsChanged":{"windows":[{"id":1,"title":"secret","app_id":"org.kde.krita","pid":10,"is_focused":true}]}}
            {"WindowOpenedOrChanged":{"window":{"id":2,"title":"Eden | v1 | Jeu (64-bit)","app_id":"eden","pid":11,"is_focused":false}}}

            """.Replace("\r", string.Empty, StringComparison.Ordinal));
        await Until(() => _windows.Active?.AppId == "org.kde.krita" && TitleOf("2") is not null);
        Assert.Null(TitleOf("1"));

        await SendAsync(desktop, "{\"WindowFocusChanged\":{\"id\":2}}\n{\"WindowClosed\":{\"id\":1}}\n");
        await Until(() => _windows.Active?.AppId == "eden" && _windows.All.Count() == 1);
        await SendAsync(desktop, "{\"WindowFocusChanged\":{\"id\":null}}\n");
        await Until(() => _windows.Active is null);
        desktop.Dispose();
        await feed.WaitAsync(s_patience, _stop.Token);
    }

    [Fact]
    public async Task Wayland_previent_quand_plus_rien_ne_bouge()
    {
        using var server = Listen("wayland-0");
        var log = System.Threading.Channels.Channel.CreateUnbounded<string>();
        var idle = new WaylandIdle(_temp.File("wayland-0"), () => log.Writer.TryWrite("inactif"), () => log.Writer.TryWrite("retour"));
        var listening = idle.ListenAsync(TimeSpan.FromSeconds(30), _stop.Token);
        using var desktop = await server.AcceptAsync(_stop.Token);

        Assert.Equal((1u, 1, "02000000"), await ReceiveWaylandAsync(desktop));
        Assert.Equal((1u, 0, "06000000"), await ReceiveWaylandAsync(desktop));
        await SendWaylandAsync(desktop, 2, 0, Global(7, "wl_compositor", 6));
        await SendWaylandAsync(desktop, 2, 0, Global(9, "wl_seat", 9));
        await SendWaylandAsync(desktop, 2, 0, Global(31, "ext_idle_notifier_v1", 2));
        await SendWaylandAsync(desktop, 6, 0, [0, 0, 0, 0]);

        // bind(nom, « wl_seat », version 1, numéro 3), puis la demande : 30 000 ms sur ce siège.
        Assert.Equal((2u, 0, "09000000" + "08000000" + Convert.ToHexString("wl_seat\0"u8) + "01000000" + "03000000"), await ReceiveWaylandAsync(desktop));
        Assert.Equal((2u, 0, "1F000000" + "15000000" + Convert.ToHexString("ext_idle_notifier_v1\0\0\0\0"u8) + "01000000" + "04000000"), await ReceiveWaylandAsync(desktop));
        Assert.Equal((4u, 1, "05000000" + "30750000" + "03000000"), await ReceiveWaylandAsync(desktop));

        await SendWaylandAsync(desktop, 5, 0, []);
        Assert.Equal("inactif", await log.Reader.ReadAsync(_stop.Token));
        await SendWaylandAsync(desktop, 5, 1, []);
        Assert.Equal("retour", await log.Reader.ReadAsync(_stop.Token));
        desktop.Dispose();
        Assert.True(await listening.WaitAsync(s_patience, _stop.Token));
    }

    [Fact]
    public async Task Un_bureau_sans_ce_protocole_est_abandonne_tout_de_suite()
    {
        using var server = Listen("wayland-0");
        var listening = new WaylandIdle(_temp.File("wayland-0"), () => { }, () => { }).ListenAsync(TimeSpan.FromSeconds(30), _stop.Token);
        using var desktop = await server.AcceptAsync(_stop.Token);
        await SendWaylandAsync(desktop, 2, 0, Global(9, "wl_seat", 9));
        await SendWaylandAsync(desktop, 6, 0, [0, 0, 0, 0]);

        Assert.False(await listening.WaitAsync(s_patience, _stop.Token));
    }

    [Fact]
    public void Du_bureau_a_la_base_le_temps_va_a_la_bonne_app()
    {
        var clock = Stopwatch.StartNew();
        var proc = new FakeProc();
        proc.Start(10, "/usr/bin/krita");
        proc.Start(11, "/opt/eden/eden");
        var folder = DataFolder.Open(_temp.File("donnees"));
        using var db = Database.Open(folder.DatabasePath);
        var desktop = new LinuxDesktop(new Moving(proc, clock), new DesktopEntries([]));
        using (var tracking = new TrackingService(desktop, db, new SettingsStore(db), folder, new ErrorLog(folder.LogDirectory, "test")))
        {
            tracking.Start();
            desktop.Windows.Add(new DesktopWindow("a", 10, "org.kde.krita"));
            desktop.Windows.Add(new DesktopWindow("b", 11, "eden"));
            desktop.Windows.SetTitle("b", "Eden | v1 | Mon jeu (64-bit)");
            desktop.Windows.Activate("a");
            Assert.False(tracking.ObserveForeground());
            Assert.Equal([11u], tracking.Emulators);
            desktop.Windows.Activate("b");

            // Un nouveau jeu est confirmé après un court délai.
            Assert.True(SpinWait.SpinUntil(() =>
            {
                Thread.Sleep(100);
                tracking.ObserveForeground();
                return tracking.SettlesIn is null;
            }, s_patience));
            Thread.Sleep(1500);
            desktop.Windows.Activate("a");
            tracking.ObserveForeground();
            Thread.Sleep(1500);
            tracking.Stop();
        }

        Assert.False(Directory.Exists(folder.LogDirectory));
        Assert.Equal(["Krita", "Mon jeu"], Read(db, "SELECT DISTINCT a.name FROM sessions s JOIN apps a ON a.id = s.app_id ORDER BY a.name"));
        Assert.Equal(["Krita", "Mon jeu"], Read(db, "SELECT DISTINCT a.name FROM active_spans p JOIN sessions s ON s.id = p.session_id JOIN apps a ON a.id = s.app_id ORDER BY a.name"));
    }

    private static List<string> Read(SqliteConnection db, string sql)
    {
        using var command = new SqliteCommand(sql, db);
        using var reader = command.ExecuteReader();
        var names = new List<string>();
        while (reader.Read())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    private WindowSink Sink()
    {
        _ = Task.Run(_loop.Run, _stop.Token);
        return new WindowSink(_loop, _windows, w => w.AppId == "eden");
    }

    private string? TitleOf(string id) => _windows.All.FirstOrDefault(w => w.Id == id) is { } window ? _windows.TitleOf(window) : null;

    /// <summary>La liste appartient au fil de l'agent : la lire là-bas.</summary>
    private async Task Until(Func<bool> condition)
    {
        var deadline = Stopwatch.StartNew();
        while (true)
        {
            var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _loop.Post(() => answer.SetResult(condition()));
            if (await answer.Task.WaitAsync(s_patience, _stop.Token))
            {
                return;
            }

            Assert.True(deadline.Elapsed < s_patience, "Rien ne s'est passé.");
            await Task.Delay(10, _stop.Token);
        }
    }

    private Socket Listen(string name)
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        socket.Bind(new UnixDomainSocketEndPoint(_temp.File(name)));
        socket.Listen();
        return socket;
    }

    private async Task SendAsync(Socket socket, string text) => await socket.SendAsync(Encoding.UTF8.GetBytes(text), _stop.Token);

    private async Task<byte[]> ReceiveAsync(Socket socket, int count)
    {
        var bytes = new byte[count];
        for (var at = 0; at < count;)
        {
            var read = await socket.ReceiveAsync(bytes.AsMemory(at), _stop.Token);
            Assert.NotEqual(0, read);
            at += read;
        }

        return bytes;
    }

    private async Task<(uint Type, string Text)> ReceiveSwayAsync(Socket socket)
    {
        var header = await ReceiveAsync(socket, 14);
        Assert.Equal("i3-ipc", Encoding.UTF8.GetString(header, 0, 6));
        return (BitConverter.ToUInt32(header, 10), Encoding.UTF8.GetString(await ReceiveAsync(socket, BitConverter.ToInt32(header, 6))));
    }

    private async Task SendSwayAsync(Socket socket, uint type, string text)
    {
        var body = Encoding.UTF8.GetBytes(text);
        await socket.SendAsync((byte[])[.. "i3-ipc"u8, .. BitConverter.GetBytes(body.Length), .. BitConverter.GetBytes(type), .. body], _stop.Token);
    }

    private async Task<(uint Target, int Operation, string Body)> ReceiveWaylandAsync(Socket socket)
    {
        var header = await ReceiveAsync(socket, 8);
        var word = BitConverter.ToUInt32(header, 4);
        return (BitConverter.ToUInt32(header, 0), (int)(word & 0xFFFF), Convert.ToHexString(await ReceiveAsync(socket, (int)(word >> 16) - 8)));
    }

    private async Task SendWaylandAsync(Socket socket, uint sender, uint operation, byte[] body)
    {
        var header = new byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(header, sender);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4), (uint)(body.Length + 8) << 16 | operation);
        await socket.SendAsync((byte[])[.. header, .. body], _stop.Token);
    }

    private static byte[] Global(uint name, string type, uint version)
    {
        var text = new byte[(type.Length + 4) / 4 * 4];
        Encoding.UTF8.GetBytes(type, text);
        return [.. BitConverter.GetBytes(name), .. BitConverter.GetBytes(type.Length + 1), .. text, .. BitConverter.GetBytes(version)];
    }

    /// <summary>Faux processus, vraie horloge : une horloge arrêtée ferait croire à un changement d'heure.</summary>
    private sealed class Moving(FakeProc proc, Stopwatch clock) : IProcFiles
    {
        public TimeSpan SinceBoot => TimeSpan.FromHours(1) + clock.Elapsed;

        public IEnumerable<int> Ids() => proc.Ids();

        public string? Program(int processId) => proc.Program(processId);

        public string? WorkingFolder(int processId) => proc.WorkingFolder(processId);

        public string? Stat(int processId) => proc.Stat(processId);

        public string? Cgroup(int processId) => proc.Cgroup(processId);

        public string[] CommandLine(int processId) => proc.CommandLine(processId);
    }
}
