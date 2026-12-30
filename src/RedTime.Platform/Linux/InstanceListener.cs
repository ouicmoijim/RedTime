using System.Net.Sockets;

namespace RedTime.Platform;

/// <summary>Reçoit les messages de l'autre programme. À ouvrir après avoir obtenu <see cref="SingleInstance"/>.</summary>
public sealed class InstanceListener : IDisposable
{
    private readonly Socket _socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    private readonly string _path;
    private readonly Action<InstanceCommand> _received;

    /// <param name="received">Appelé sur un autre fil que celui de l'appelant.</param>
    public InstanceListener(InstanceRole role, string instanceId, Action<InstanceCommand> received)
    {
        _received = received;
        _path = InstanceSignal.PathOf(role, instanceId);

        // Reste d'un plantage : une seule instance tourne, donc ce fichier n'est à personne.
        File.Delete(_path);
        _socket.Bind(new UnixDomainSocketEndPoint(_path));
        _socket.Listen(8);
        _ = ListenAsync();
    }

    public void Dispose()
    {
        _socket.Dispose();
        File.Delete(_path);
    }

    private async Task ListenAsync()
    {
        var buffer = new byte[1];
        while (true)
        {
            try
            {
                using var other = await _socket.AcceptAsync().ConfigureAwait(false);
                using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(1));

                // Rien d'écrit : l'autre programme voulait seulement savoir si celui-ci tourne.
                if (await other.ReceiveAsync(buffer, patience.Token).ConfigureAwait(false) == 1
                    && (InstanceCommand)buffer[0] is >= InstanceCommand.Show and <= InstanceCommand.Restore and var command)
                {
                    _received(command);
                }
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException e) when (e.SocketErrorCode is SocketError.OperationAborted or SocketError.Interrupted or SocketError.NotSocket)
            {
                return;
            }
            catch (Exception e) when (e is SocketException or OperationCanceledException)
            {
                // Cet appel a échoué, pas les suivants.
            }
        }
    }
}
