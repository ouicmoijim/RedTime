using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using RedTime.Agent.Windows;

namespace RedTime.Agent;

/// <summary>
/// Inactivité annoncée par Wayland (<c>ext-idle-notify-v1</c>) : KDE, Hyprland, Sway, Niri, COSMIC. Une vidéo qui garde
/// l'écran allumé y compte déjà comme une présence.
/// </summary>
internal sealed class WaylandIdle(string socketPath, Action idled, Action resumed)
{
    // Numéros que nous donnons aux objets. Le premier est fixé par Wayland.
    private const uint Display = 1;
    private const uint Registry = 2;
    private const uint Seat = 3;
    private const uint Notifier = 4;
    private const uint Notification = 5;

    /// <returns>Faux si ce bureau ne connaît pas ce protocole. Sinon, écoute jusqu'à la fin.</returns>
    public async Task<bool> ListenAsync(TimeSpan delay, CancellationToken stop)
    {
        using var stream = await UnixSocket.ConnectAsync(socketPath, stop).ConfigureAwait(false);

        // wl_display.get_registry, puis wl_display.sync : la réponse au second dit que la liste est complète.
        const uint Synced = 6;
        await SendAsync(stream, Display, 1, [.. Number(Registry)], stop).ConfigureAwait(false);
        await SendAsync(stream, Display, 0, [.. Number(Synced)], stop).ConfigureAwait(false);

        uint? seat = null, notifier = null;
        var header = new byte[8];
        while (await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, stop).ConfigureAwait(false) == header.Length)
        {
            var sender = BinaryPrimitives.ReadUInt32LittleEndian(header);
            var word = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
            var body = new byte[(word >> 16) - 8];
            await stream.ReadExactlyAsync(body, stop).ConfigureAwait(false);
            switch (sender, word & 0xFFFF)
            {
                case (Display, 0):
                    throw new IOException("Le bureau a refusé une demande Wayland.");

                // wl_registry.global(nom, interface, version)
                case (Registry, 0):
                    var name = BinaryPrimitives.ReadUInt32LittleEndian(body);
                    var length = BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(4));
                    switch (Encoding.UTF8.GetString(body, 8, length - 1))
                    {
                        case "wl_seat":
                            seat ??= name;
                            break;
                        case "ext_idle_notifier_v1":
                            notifier = name;
                            break;
                    }

                    break;

                case (Synced, 0):
                    if (seat is null || notifier is null)
                    {
                        return false;
                    }

                    await SendAsync(stream, Registry, 0, Bind(seat.Value, "wl_seat", Seat), stop).ConfigureAwait(false);
                    await SendAsync(stream, Registry, 0, Bind(notifier.Value, "ext_idle_notifier_v1", Notifier), stop).ConfigureAwait(false);

                    // ext_idle_notifier_v1.get_idle_notification
                    byte[] request = [.. Number(Notification), .. Number((uint)delay.TotalMilliseconds), .. Number(Seat)];
                    await SendAsync(stream, Notifier, 1, request, stop).ConfigureAwait(false);
                    break;

                case (Notification, 0):
                    idled();
                    break;

                case (Notification, 1):
                    resumed();
                    break;
            }
        }

        return true;
    }

    // La version 1 suffit : elle est dans toutes les suivantes.
    private static byte[] Bind(uint name, string type, uint id)
    {
        // Un texte se termine par un zéro et occupe un multiple de 4 octets.
        var text = new byte[(type.Length + 4) / 4 * 4];
        Encoding.UTF8.GetBytes(type, text);
        return [.. Number(name), .. Number((uint)type.Length + 1), .. text, .. Number(1), .. Number(id)];
    }

    private static byte[] Number(uint value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        return bytes;
    }

    private static async Task SendAsync(NetworkStream stream, uint target, uint operation, byte[] body, CancellationToken stop) =>
        await stream.WriteAsync((byte[])[.. Number(target), .. Number(((uint)body.Length + 8) << 16 | operation), .. body], stop).ConfigureAwait(false);
}
