using System.Buffers.Binary;
using System.Globalization;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using RedTime.Platform.Observation;

namespace RedTime.Agent.Windows;

/// <summary>Fenêtres lues dans la réponse d'un bureau.</summary>
internal sealed record WindowSnapshot(List<(DesktopWindow Window, string Title)> Windows, string? Active);

internal static class UnixSocket
{
    public static async Task<NetworkStream> ConnectAsync(string path, CancellationToken stop)
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(path), stop).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public static string Text(this JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;

    public static int Number(this JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : 0;

    public static bool Flag(this JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}

/// <summary>Hyprland : une connexion annonce les événements, l'autre répond aux questions.</summary>
internal sealed class HyprlandFeed(string folder, WindowSink sink) : IWindowFeed
{
    private HashSet<string> _titled = [];

    public async Task ListenAsync(CancellationToken stop)
    {
        using var events = new StreamReader(await UnixSocket.ConnectAsync(Path.Combine(folder, ".socket2.sock"), stop).ConfigureAwait(false));
        var active = Parse(await AskAsync("j/clients", stop).ConfigureAwait(false)).Active;
        await RefreshAsync().ConfigureAwait(false);
        while (await events.ReadLineAsync(stop).ConfigureAwait(false) is { } line)
        {
            var at = line.IndexOf(">>", StringComparison.Ordinal);
            if (at < 0)
            {
                continue;
            }

            var data = line[(at + 2)..];
            var address = data.Split(',', 2)[0];
            switch (line[..at])
            {
                case "activewindowv2":
                    active = address.Length > 0 ? address : null;
                    sink.Activate(active);
                    break;

                case "openwindow":
                    await RefreshAsync().ConfigureAwait(false);
                    break;

                case "closewindow":
                    sink.Remove(address);
                    break;

                case "windowtitlev2" when _titled.Contains(address) && data.Length > address.Length:
                    sink.SetTitle(address, data[(address.Length + 1)..]);
                    break;
            }
        }

        async Task RefreshAsync() =>
            _titled = await sink.ReplaceAsync(Parse(await AskAsync("j/clients", stop).ConfigureAwait(false)).Windows, active).ConfigureAwait(false);
    }

    internal static WindowSnapshot Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var windows = new List<(DesktopWindow, string)>();
        string? active = null;
        foreach (var client in document.RootElement.EnumerateArray())
        {
            // Les événements donnent la même adresse sans « 0x ».
            var id = client.Text("address").Replace("0x", string.Empty, StringComparison.Ordinal);
            var app = client.Text("class") is { Length: > 0 } name ? name : client.Text("initialClass");
            windows.Add((new DesktopWindow(id, client.Number("pid"), app, client.Flag("mapped")), client.Text("title")));

            // Rang dans l'historique : 0 pour la fenêtre utilisée en ce moment.
            if (client.TryGetProperty("focusHistoryID", out var rank) && rank.TryGetInt32(out var value) && value == 0)
            {
                active = id;
            }
        }

        return new WindowSnapshot(windows, active);
    }

    private async Task<string> AskAsync(string question, CancellationToken stop)
    {
        using var stream = await UnixSocket.ConnectAsync(Path.Combine(folder, ".socket.sock"), stop).ConfigureAwait(false);
        await stream.WriteAsync(Encoding.UTF8.GetBytes(question), stop).ConfigureAwait(false);
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(stop).ConfigureAwait(false);
    }
}

/// <summary>Sway : chaque message porte un en-tête de 14 octets. À chaque changement, l'arbre des fenêtres est relu.</summary>
internal sealed class SwayFeed(string path, WindowSink sink) : IWindowFeed
{
    private const uint Subscribe = 2;
    private const uint GetTree = 4;
    private const uint WindowEvent = 0x80000003;
    private const int HeaderSize = 14;

    private static readonly byte[] s_magic = "i3-ipc"u8.ToArray();

    public async Task ListenAsync(CancellationToken stop)
    {
        using var stream = await UnixSocket.ConnectAsync(path, stop).ConfigureAwait(false);
        await SendAsync(stream, Subscribe, """["window","workspace"]""", stop).ConfigureAwait(false);
        await SendAsync(stream, GetTree, string.Empty, stop).ConfigureAwait(false);
        HashSet<string> titled = [];
        var isAsked = true;
        while (await ReadAsync(stream, stop).ConfigureAwait(false) is var (type, text))
        {
            if (type == GetTree)
            {
                isAsked = false;
                var tree = Parse(text);
                titled = await sink.ReplaceAsync(tree.Windows, tree.Active).ConfigureAwait(false);
            }
            else if (!isAsked && type >= WindowEvent - 3 && Matters(type, text, titled))
            {
                isAsked = true;
                await SendAsync(stream, GetTree, string.Empty, stop).ConfigureAwait(false);
            }
        }
    }

    internal static WindowSnapshot Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var result = new WindowSnapshot([], null);
        return Collect(document.RootElement, result);
    }

    // Une page web qui change de titre ne regarde pas RedTime.
    private static bool Matters(uint type, string text, HashSet<string> titled)
    {
        if (type != WindowEvent)
        {
            return true;
        }

        using var document = JsonDocument.Parse(text);
        return document.RootElement.Text("change") != "title"
            || (document.RootElement.TryGetProperty("container", out var window) && titled.Contains(IdOf(window)));
    }

    private static WindowSnapshot Collect(JsonElement node, WindowSnapshot found)
    {
        if (node.Number("pid") is > 0 and var pid)
        {
            // Une app X11 donne une classe au lieu d'un identifiant.
            var app = node.Text("app_id");
            if (app.Length == 0 && node.TryGetProperty("window_properties", out var x11))
            {
                app = x11.Text("class");
            }

            found.Windows.Add((new DesktopWindow(IdOf(node), pid, app), node.Text("name")));
            if (node.Flag("focused"))
            {
                found = found with { Active = IdOf(node) };
            }
        }

        foreach (var list in (ReadOnlySpan<string>)["nodes", "floating_nodes"])
        {
            if (node.TryGetProperty(list, out var children))
            {
                foreach (var child in children.EnumerateArray())
                {
                    found = Collect(child, found);
                }
            }
        }

        return found;
    }

    private static string IdOf(JsonElement node) => node.GetProperty("id").GetInt64().ToString(CultureInfo.InvariantCulture);

    private static async Task SendAsync(NetworkStream stream, uint type, string text, CancellationToken stop)
    {
        var body = Encoding.UTF8.GetBytes(text);
        var message = new byte[HeaderSize + body.Length];
        s_magic.CopyTo(message, 0);
        BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(6), body.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(message.AsSpan(10), type);
        body.CopyTo(message, HeaderSize);
        await stream.WriteAsync(message, stop).ConfigureAwait(false);
    }

    private static async Task<(uint Type, string Text)?> ReadAsync(NetworkStream stream, CancellationToken stop)
    {
        var header = new byte[HeaderSize];
        if (await stream.ReadAtLeastAsync(header, HeaderSize, throwOnEndOfStream: false, stop).ConfigureAwait(false) < HeaderSize)
        {
            return null;
        }

        var body = new byte[BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(6))];
        await stream.ReadExactlyAsync(body, stop).ConfigureAwait(false);
        return (BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(10)), Encoding.UTF8.GetString(body));
    }
}

/// <summary>Niri : une question, puis un événement par ligne.</summary>
internal sealed class NiriFeed(string path, WindowSink sink) : IWindowFeed
{
    public async Task ListenAsync(CancellationToken stop)
    {
        using var stream = await UnixSocket.ConnectAsync(path, stop).ConfigureAwait(false);
        await stream.WriteAsync("\"EventStream\"\n"u8.ToArray(), stop).ConfigureAwait(false);
        using var reader = new StreamReader(stream);
        while (await reader.ReadLineAsync(stop).ConfigureAwait(false) is { } line)
        {
            Handle(line);
        }
    }

    private void Handle(string line)
    {
        using var document = JsonDocument.Parse(line);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var message in document.RootElement.EnumerateObject())
        {
            switch (message.Name)
            {
                case "WindowsChanged":
                    var all = message.Value.GetProperty("windows").EnumerateArray().Select(Read).ToList();
                    _ = sink.ReplaceAsync([.. all.Select(w => (w.Window, w.Title))], all.Find(w => w.IsFocused).Window?.Id);
                    break;

                case "WindowOpenedOrChanged":
                    var (window, title, isFocused) = Read(message.Value.GetProperty("window"));
                    sink.Add(window, wanted =>
                    {
                        if (wanted)
                        {
                            sink.SetTitle(window.Id, title);
                        }
                    });
                    if (isFocused)
                    {
                        sink.Activate(window.Id);
                    }

                    break;

                case "WindowClosed":
                    sink.Remove(IdOf(message.Value));
                    break;

                case "WindowFocusChanged":
                    sink.Activate(message.Value.GetProperty("id").ValueKind == JsonValueKind.Null ? null : IdOf(message.Value));
                    break;
            }
        }
    }

    private static (DesktopWindow Window, string Title, bool IsFocused) Read(JsonElement window) =>
        (new DesktopWindow(IdOf(window), window.Number("pid"), window.Text("app_id")), window.Text("title"), window.Flag("is_focused"));

    private static string IdOf(JsonElement element) => element.GetProperty("id").GetUInt64().ToString(CultureInfo.InvariantCulture);
}
