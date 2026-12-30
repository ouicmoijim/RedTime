using System.Diagnostics;
using RedTime.Agent;
using RedTime.Agent.Windows;
using RedTime.Platform.Observation;
using Tmds.DBus.Protocol;

namespace RedTime.Tests.Linux;

/// <summary>Contre un vrai D-Bus, sur un vrai Linux : <c>dbus-daemon</c> est lancé pour ces tests seulement.</summary>
public sealed class BusTests : IAsyncLifetime
{
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(10);

    private readonly TempFolder _temp = new();
    private readonly WindowList _windows = new();
    private readonly AgentLoop _loop = new(e => Assert.Fail(e.ToString()));
    private readonly CancellationTokenSource _stop = new();
    private Process? _daemon;
    private string _address = string.Empty;

    public async ValueTask InitializeAsync()
    {
        if (!OperatingSystem.IsLinux() || !File.Exists("/usr/bin/dbus-daemon"))
        {
            return;
        }

        _daemon = Process.Start(new ProcessStartInfo("/usr/bin/dbus-daemon", "--session --nofork --print-address") { RedirectStandardOutput = true });
        _address = (await _daemon!.StandardOutput.ReadLineAsync())!;
        _ = Task.Run(_loop.Run);
    }

    public async ValueTask DisposeAsync()
    {
        _loop.Quit();
        await _stop.CancelAsync();
        _daemon?.Kill();
        _daemon?.Dispose();
        _stop.Dispose();
        _loop.Dispose();
        _temp.Dispose();
    }

    [Fact]
    public async Task KWin_recoit_le_script_et_annonce_ses_fenetres()
    {
        Assert.SkipWhen(_daemon is null, "Demande Linux et dbus-daemon.");
        using var agent = await ConnectAsync();
        using var desktop = await ConnectAsync();
        var kwin = new FakeKWin();
        desktop.AddMethodHandler(kwin);
        await desktop.RequestNameAsync("org.kde.KWin", RequestNameOptions.None);

        var isConnected = false;
        var sink = new WindowSink(_loop, _windows, w => w.AppId == "eden");
        agent.AddMethodHandler(new WindowsObject(sink, () => isConnected = true));
        var listening = new KWinFeed(agent, sink, _temp.Path, "essai").ListenAsync(_stop.Token);
        await Until(() => kwin.IsStarted);
        Assert.Contains(agent.UniqueName!, await File.ReadAllTextAsync(kwin.Script!, TestContext.Current.CancellationToken), StringComparison.Ordinal);

        // Ce que le script ferait.
        await CallAsync(desktop, agent, "Reset");
        Assert.False(await AddAsync(desktop, agent, "a", "10", "org.kde.krita.desktop", "app"));
        Assert.True(await AddAsync(desktop, agent, "b", "11", "eden", "app"));
        await CallAsync(desktop, agent, "SetTitle", "b", "Eden | v1 | Jeu (64-bit)");
        await CallAsync(desktop, agent, "Activate", "a");
        await Until(() => _windows.Active is { AppId: "org.kde.krita", ProcessId: 10 });
        Assert.True(isConnected);
        await CallAsync(desktop, agent, "Remove", "a");
        await Until(() => _windows.Active is null && _windows.TitleOf(_windows.All.Single()) == "Eden | v1 | Jeu (64-bit)");

        await _stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => listening.WaitAsync(s_patience, TestContext.Current.CancellationToken));
        Assert.Null(kwin.Script);
    }

    [Fact]
    public async Task L_icone_et_son_menu_sont_decrits_au_bureau()
    {
        Assert.SkipWhen(_daemon is null, "Demande Linux et dbus-daemon.");
        using var agent = await ConnectAsync();
        using var desktop = await ConnectAsync();
        var watcher = new FakeWatcher();
        desktop.AddMethodHandler(watcher);
        await desktop.RequestNameAsync("org.kde.StatusNotifierWatcher", RequestNameOptions.None);
        var chosen = new List<TrayCommand>();
        var tray = new Tray(agent, chosen.Add);
        _ = tray.ShowAsync(_stop.Token);
        await Until(() => tray.IsShown);
        Assert.Equal(agent.UniqueName, watcher.Item);

        var icon = await desktop.GetAsync(agent.UniqueName!, "/StatusNotifierItem", "org.kde.StatusNotifierItem", "IconName");
        Assert.Equal(Tray.IconName, icon.GetString());

        var layout = await desktop.CallAsync(
            agent.UniqueName!,
            "/MenuBar",
            "com.canonical.dbusmenu",
            "GetLayout",
            static (message, _) =>
            {
                var reader = message.GetBodyReader();
                _ = reader.ReadUInt32();
                reader.AlignStruct();
                var root = reader.ReadInt32();
                _ = reader.ReadDictionaryOfStringToVariantValue();
                return (Root: root, Items: reader.ReadArrayOfVariantValue());
            },
            "iias",
            (ref MessageWriter writer) =>
            {
                writer.WriteInt32(0);
                writer.WriteInt32(-1);
                writer.WriteArray(Array.Empty<string>());
            });
        Assert.Equal(0, layout.Root);
        Assert.Equal([1, 2, 3, 4], layout.Items.Select(i => i.GetItem(0).GetInt32()));
        Assert.Equal(Strings.MenuOpen, layout.Items[0].GetItem(1).GetDictionary<string, VariantValue>()["label"].GetString());

        await desktop.CallAsync(agent.UniqueName!, "/StatusNotifierItem", "org.kde.StatusNotifierItem", "Activate", "ii", (ref MessageWriter writer) =>
        {
            writer.WriteInt32(0);
            writer.WriteInt32(0);
        });
        await desktop.CallAsync(agent.UniqueName!, "/MenuBar", "com.canonical.dbusmenu", "Event", "isvu", (ref MessageWriter writer) =>
        {
            writer.WriteInt32(4);
            writer.WriteString("clicked");
            writer.WriteVariantString(string.Empty);
            writer.WriteUInt32(0);
        });
        Assert.Equal([TrayCommand.Open, TrayCommand.Quit], chosen);
    }

    private async Task<DBusConnection> ConnectAsync()
    {
        var connection = new DBusConnection(_address);
        await connection.ConnectAsync();
        return connection;
    }

    private static Task CallAsync(DBusConnection from, DBusConnection to, string member, params string[] arguments) => from.CallAsync(
        to.UniqueName!, WindowsObject.ObjectPath, WindowsObject.Interface, member, new string('s', arguments.Length), (ref MessageWriter writer) => Write(ref writer, arguments));

    private static Task<bool> AddAsync(DBusConnection from, DBusConnection to, params string[] arguments) => from.CallAsync(
        to.UniqueName!,
        WindowsObject.ObjectPath,
        WindowsObject.Interface,
        "Add",
        static (message, _) => message.GetBodyReader().ReadBool(),
        "ssss",
        (ref MessageWriter writer) => Write(ref writer, arguments));

    private static void Write(ref MessageWriter writer, string[] arguments)
    {
        foreach (var argument in arguments)
        {
            writer.WriteString(argument);
        }
    }

    private async Task Until(Func<bool> condition)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _loop.Post(() => answer.SetResult(condition()));
            if (await answer.Task.WaitAsync(s_patience, TestContext.Current.CancellationToken))
            {
                return;
            }

            Assert.True(clock.Elapsed < s_patience, "Rien ne s'est passé.");
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    private sealed class FakeKWin : IPathMethodHandler
    {
        public string? Script { get; private set; }

        public bool IsStarted { get; private set; }

        public string Path => "/Scripting";

        public bool HandlesChildPaths => false;

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            var reader = context.Request.GetBodyReader();
            switch (context.Request.MemberAsString)
            {
                case "loadScript":
                    Script = reader.ReadString();
                    var number = context.CreateReplyWriter("i");
                    number.WriteInt32(1);
                    context.Reply(number.CreateMessage());
                    break;

                case "unloadScript":
                    var unloaded = context.CreateReplyWriter("b");
                    unloaded.WriteBool(Script is not null);
                    Script = null;
                    context.Reply(unloaded.CreateMessage());
                    break;

                default:
                    IsStarted = true;
                    context.Reply(context.CreateReplyWriter(null).CreateMessage());
                    break;
            }

            return default;
        }
    }

    private sealed class FakeWatcher : IPathMethodHandler
    {
        public string? Item { get; private set; }

        public string Path => "/StatusNotifierWatcher";

        public bool HandlesChildPaths => false;

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            Item = context.Request.GetBodyReader().ReadString();
            context.Reply(context.CreateReplyWriter(null).CreateMessage());
            return default;
        }
    }
}
