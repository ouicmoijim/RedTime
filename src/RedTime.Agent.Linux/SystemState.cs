using Tmds.DBus.Protocol;

namespace RedTime.Agent;

/// <summary>Veille et verrouillage, annoncés par systemd-logind.</summary>
/// <param name="suspended">Appelé sur un autre fil que celui de l'agent, comme <paramref name="locked"/>.</param>
internal sealed class SystemState(DBusConnection system, Action<bool> suspended, Action<bool> locked)
{
    private const string Service = "org.freedesktop.login1";
    private const string Root = "/org/freedesktop/login1";
    private const string Session = "org.freedesktop.login1.Session";

    public async Task ListenAsync(CancellationToken stop)
    {
        using var sleep = await system.WatchAsync(
            Service, Root, "org.freedesktop.login1.Manager", "PrepareForSleep", static (message, _) => message.GetBodyReader().ReadBool(), suspended)
            .ConfigureAwait(false);

        var path = await FindSessionAsync().ConfigureAwait(false);
        using var change = await system.WatchAsync(
            Service,
            path,
            "org.freedesktop.DBus.Properties",
            "PropertiesChanged",
            static (message, _) => message.GetBodyReader().ReadString(),
            name =>
            {
                if (name == Session)
                {
                    _ = ReadLockAsync(path);
                }
            }).ConfigureAwait(false);
        await ReadLockAsync(path).ConfigureAwait(false);
        await Task.WhenAny(system.DisconnectedAsync(), Task.Delay(Timeout.Infinite, stop)).ConfigureAwait(false);
    }

    /// <summary>Session graphique de l'utilisateur, même si l'agent a été lancé hors d'elle.</summary>
    private async Task<string> FindSessionAsync()
    {
        var display = await system.GetAsync(Service, Root + "/user/self", "org.freedesktop.login1.User", "Display").ConfigureAwait(false);
        var path = display.GetItem(1).GetObjectPathAsString();
        return path.Length > 1 ? path : Root + "/session/auto";
    }

    private async Task ReadLockAsync(string path)
    {
        try
        {
            locked((await system.GetAsync(Service, path, Session, "LockedHint").ConfigureAwait(false)).GetBool());
        }
        catch (Exception e) when (e is DBusErrorReplyException or DBusConnectionClosedException)
        {
            // La session se ferme.
        }
    }
}

/// <summary>GNOME : inactivité mesurée par le bureau, qui prévient après un délai puis au premier geste.</summary>
internal sealed class MutterIdle(DBusConnection bus, Action idled, Action resumed)
{
    private const string Service = "org.gnome.Mutter.IdleMonitor";
    private const string Path = "/org/gnome/Mutter/IdleMonitor/Core";

    public async Task ListenAsync(TimeSpan delay, CancellationToken stop)
    {
        uint idleWatch = 0, activeWatch = 0;
        using var fired = await bus.WatchAsync(
            Service,
            Path,
            Service,
            "WatchFired",
            static (message, _) => message.GetBodyReader().ReadUInt32(),
            async id =>
            {
                if (id == idleWatch)
                {
                    idled();
                    activeWatch = await AddAsync("AddUserActiveWatch", null).ConfigureAwait(false);
                }
                else if (id == activeWatch)
                {
                    resumed();
                }
            }).ConfigureAwait(false);
        using var owner = await bus.WatchNameOwnerAsync(Service).ConfigureAwait(false);
        var name = await owner.WaitForOwnerAsync(stop).ConfigureAwait(false);
        using var gone = CancellationTokenSource.CreateLinkedTokenSource(stop, owner.GetOwnerChangedCancellationToken(name));
        idleWatch = await AddAsync("AddIdleWatch", (ulong)delay.TotalMilliseconds).ConfigureAwait(false);
        await Task.Delay(Timeout.Infinite, gone.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        resumed();
    }

    private Task<uint> AddAsync(string member, ulong? milliseconds) => bus.CallAsync(
        Service,
        Path,
        Service,
        member,
        static (message, _) => message.GetBodyReader().ReadUInt32(),
        milliseconds is null ? null : "t",
        milliseconds is null ? null : (ref MessageWriter writer) => writer.WriteUInt64(milliseconds.Value));
}

/// <summary>Une app demande de garder l'écran allumé : vidéo ou appel.</summary>
internal static class DisplayInhibition
{
    private const uint ChangeScreen = 4;
    private const uint MarkIdle = 8;

    public static Task<bool> IsActiveAsync(DBusConnection bus, bool isGnome) => isGnome
        ? AskAsync(bus, "org.gnome.SessionManager", "/org/gnome/SessionManager", "IsInhibited", MarkIdle)
        : AskAsync(bus, "org.kde.Solid.PowerManagement.PolicyAgent", "/org/kde/Solid/PowerManagement/PolicyAgent", "HasInhibition", ChangeScreen);

    private static Task<bool> AskAsync(DBusConnection bus, string service, string path, string member, uint kind) => bus.CallAsync(
        service, path, service, member, static (message, _) => message.GetBodyReader().ReadBool(), "u", (ref MessageWriter writer) => writer.WriteUInt32(kind));
}

internal static class Notifications
{
    private const string Service = "org.freedesktop.Notifications";

    public static Task ShowAsync(DBusConnection bus, string title, string text) => bus.CallAsync(
        Service, "/org/freedesktop/Notifications", Service, "Notify", "susssasa{sv}i", (ref MessageWriter writer) =>
        {
            writer.WriteString(Strings.AppName);
            writer.WriteUInt32(0);
            writer.WriteString(Tray.IconName);
            writer.WriteString(title);
            writer.WriteString(text);
            writer.WriteArray(Array.Empty<string>());
            writer.WriteDictionary(new Dictionary<string, VariantValue> { ["desktop-entry"] = VariantValue.String(Tray.IconName) });
            writer.WriteInt32(-1);
        });
}
