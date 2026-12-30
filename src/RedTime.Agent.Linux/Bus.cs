using Tmds.DBus.Protocol;

namespace RedTime.Agent;

/// <summary>Raccourcis pour parler aux autres programmes par D-Bus.</summary>
internal static class Bus
{
    public delegate void Arguments(ref MessageWriter writer);

    public static Task CallAsync(
        this DBusConnection bus, string service, string path, string iface, string member, string? signature = null, Arguments? arguments = null) =>
        bus.CallMethodAsync(Message(bus, service, path, iface, member, signature, arguments));

    public static Task<T> CallAsync<T>(
        this DBusConnection bus,
        string service,
        string path,
        string iface,
        string member,
        MessageValueReader<T> reader,
        string? signature = null,
        Arguments? arguments = null) =>
        bus.CallMethodAsync(Message(bus, service, path, iface, member, signature, arguments), reader, null);

    public static Task<VariantValue> GetAsync(this DBusConnection bus, string service, string path, string iface, string property) =>
        bus.CallAsync(
            service,
            path,
            "org.freedesktop.DBus.Properties",
            "Get",
            static (message, _) => message.GetBodyReader().ReadVariantValue(),
            "ss",
            (ref MessageWriter writer) =>
            {
                writer.WriteString(iface);
                writer.WriteString(property);
            });

    /// <param name="received">Appelé sur un autre fil que celui de l'agent.</param>
    public static ValueTask<IDisposable> WatchAsync<T>(
        this DBusConnection bus, string service, string? path, string iface, string signal, MessageValueReader<T> reader, Action<T> received) =>
        bus.WatchSignalAsync(
            service,
            path,
            iface,
            signal,
            reader,
            (Notification<T> notification) =>
            {
                if (notification.HasValue)
                {
                    received(notification.Value);
                }
            },
            ObserverFlags.None,
            false,
            null);

    public static void Emit(this DBusConnection bus, string path, string iface, string signal, string? signature = null, Arguments? arguments = null)
    {
        var writer = bus.GetMessageWriter();
        writer.WriteSignalHeader(null, path, iface, signal, signature);
        arguments?.Invoke(ref writer);
        bus.TrySendMessage(writer.CreateMessage());
    }

    private static MessageBuffer Message(
        DBusConnection bus, string service, string path, string iface, string member, string? signature, Arguments? arguments)
    {
        var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(service, path, iface, member, signature, MessageFlags.None);
        arguments?.Invoke(ref writer);
        return writer.CreateMessage();
    }
}
