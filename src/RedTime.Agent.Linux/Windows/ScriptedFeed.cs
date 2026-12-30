using System.Globalization;
using RedTime.Platform.Observation;
using Tmds.DBus.Protocol;

namespace RedTime.Agent.Windows;

/// <summary>
/// Reçoit ce qu'envoient le script de KWin et l'extension de GNOME, qui parlent de la même façon. Tout arrive en texte,
/// et chaque réponse dit s'il faut le titre de la fenêtre.
/// </summary>
/// <param name="connected">Le script ou l'extension vient de parler pour la première fois.</param>
internal sealed class WindowsObject(WindowSink sink, Action connected) : IPathMethodHandler
{
    public const string ObjectPath = "/io/github/ouicmoijim/RedTime/Windows";
    public const string Interface = "io.github.ouicmoijim.RedTime.Windows";

    public string Path => ObjectPath;

    public bool HandlesChildPaths => false;

    public ValueTask HandleMethodAsync(MethodContext context)
    {
        var request = context.Request;
        if (request.InterfaceAsString != Interface)
        {
            context.ReplyUnknownMethodError();
            return default;
        }

        var reader = request.GetBodyReader();
        switch (request.MemberAsString, request.SignatureAsString ?? string.Empty)
        {
            case ("Reset", ""):
                sink.Clear();
                connected();
                break;

            case ("Add", "ssss"):
                var id = reader.ReadString();
                _ = int.TryParse(reader.ReadString(), NumberStyles.None, CultureInfo.InvariantCulture, out var processId);
                var window = new DesktopWindow(id, processId, WithoutSuffix(reader.ReadString()), reader.ReadString() == "app");

                // La réponse attend que l'agent ait examiné le programme.
                context.DisposesAsynchronously = true;
                sink.Add(window, wanted =>
                {
                    using (context)
                    {
                        var writer = context.CreateReplyWriter("b");
                        writer.WriteBool(wanted);
                        context.Reply(writer.CreateMessage());
                    }
                });
                return default;

            case ("Remove", "s"):
                sink.Remove(reader.ReadString());
                break;

            case ("Activate", "s"):
                sink.Activate(reader.ReadString() is { Length: > 0 } active ? active : null);
                break;

            case ("SetTitle", "ss"):
                sink.SetTitle(reader.ReadString(), reader.ReadString());
                break;

            default:
                context.ReplyUnknownMethodError();
                return default;
        }

        if (!context.NoReplyExpected)
        {
            context.Reply(context.CreateReplyWriter(null).CreateMessage());
        }

        return default;
    }

    private static string WithoutSuffix(string appId) =>
        appId.EndsWith(".desktop", StringComparison.Ordinal) ? appId[..^".desktop".Length] : appId;
}

/// <summary>KDE Plasma : un petit script que KWin fait tourner, chargé au démarrage et retiré à la fin.</summary>
internal sealed class KWinFeed(DBusConnection bus, WindowSink sink, string scriptFolder, string instanceId) : IWindowFeed
{
    private const string Service = "org.kde.KWin";
    private const string Path = "/Scripting";
    private const string Interface = "org.kde.kwin.Scripting";

    private readonly string _name = $"redtime-{instanceId}";

    public async Task ListenAsync(CancellationToken stop)
    {
        using var watcher = await bus.WatchNameOwnerAsync(Service).ConfigureAwait(false);
        try
        {
            while (true)
            {
                var owner = await watcher.WaitForOwnerAsync(stop).ConfigureAwait(false);
                using var gone = CancellationTokenSource.CreateLinkedTokenSource(stop, watcher.GetOwnerChangedCancellationToken(owner));
                await LoadAsync().ConfigureAwait(false);

                // KWin prévient lui-même. Ne reste qu'à attendre qu'il s'arrête ou redémarre.
                await Task.Delay(Timeout.Infinite, gone.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                sink.Clear();
                stop.ThrowIfCancellationRequested();
            }
        }
        finally
        {
            await UnloadAsync().ConfigureAwait(false);
        }
    }

    public void AskAgain() => _ = LoadAsync();

    private async Task LoadAsync()
    {
        // Reste d'un plantage, ou script à relancer : KWin refuse deux scripts du même nom.
        await UnloadAsync().ConfigureAwait(false);
        var file = System.IO.Path.Combine(scriptFolder, $"{_name}.js");
        await File.WriteAllTextAsync(file, ReadScript().Replace("@SERVICE@", bus.UniqueName, StringComparison.Ordinal)).ConfigureAwait(false);
        var number = await bus.CallAsync(
            Service, Path, Interface, "loadScript", static (message, _) => message.GetBodyReader().ReadInt32(), "ss", (ref MessageWriter writer) =>
            {
                writer.WriteString(file);
                writer.WriteString(_name);
            }).ConfigureAwait(false);
        if (number < 0)
        {
            throw new InvalidOperationException("KWin a refusé le script de RedTime.");
        }

        await bus.CallAsync(Service, Path, Interface, "start").ConfigureAwait(false);
    }

    private async Task UnloadAsync()
    {
        try
        {
            await bus.CallAsync(Service, Path, Interface, "unloadScript", "s", (ref MessageWriter writer) => writer.WriteString(_name))
                .ConfigureAwait(false);
        }
        catch (Exception e) when (e is DBusErrorReplyException or DBusConnectionClosedException)
        {
            // KWin n'est plus là, et le script non plus.
        }
    }

    private static string ReadScript()
    {
        using var reader = new StreamReader(typeof(KWinFeed).Assembly.GetManifestResourceStream("kwin.js")!);
        return reader.ReadToEnd();
    }
}

/// <summary>
/// GNOME : l'extension fournie avec RedTime. Elle cherche l'agent par son nom et lui annonce les fenêtres. L'utilisateur
/// doit l'activer une fois.
/// </summary>
internal sealed class GnomeFeed(DBusConnection bus, WindowSink sink) : IWindowFeed
{
    public const string ServiceName = "io.github.ouicmoijim.RedTime";

    public async Task ListenAsync(CancellationToken stop)
    {
        await bus.RequestNameAsync(ServiceName, RequestNameOptions.None).ConfigureAwait(false);
        using var shell = await bus.WatchNameOwnerAsync("org.gnome.Shell").ConfigureAwait(false);
        while (true)
        {
            var owner = await shell.WaitForOwnerAsync(stop).ConfigureAwait(false);
            using var gone = CancellationTokenSource.CreateLinkedTokenSource(stop, shell.GetOwnerChangedCancellationToken(owner));
            await Task.Delay(Timeout.Infinite, gone.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            sink.Clear();
            stop.ThrowIfCancellationRequested();
        }
    }

    public void AskAgain() => bus.Emit(WindowsObject.ObjectPath, WindowsObject.Interface, "Refresh");
}
