using System.Net.Sockets;

namespace RedTime.Platform;

/// <summary>
/// Communication entre les deux programmes. Chacun attend sur une connexion au nom connu; l'autre y écrit un octet.
/// Rien ne tourne en attendant.
/// </summary>
public static class InstanceSignal
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);

    public static bool IsRunning(InstanceRole role, string instanceId)
    {
        using var socket = Connect(role, instanceId);
        return socket is not null;
    }

    /// <param name="wait">Temps laissé à un programme qui démarre pour ouvrir sa connexion.</param>
    /// <returns><c>false</c> si le destinataire est introuvable.</returns>
    public static bool Send(InstanceRole role, string instanceId, InstanceCommand command, TimeSpan wait = default)
    {
        var deadline = Environment.TickCount64 + (long)wait.TotalMilliseconds;
        while (true)
        {
            using (var socket = Connect(role, instanceId))
            {
                if (socket is not null)
                {
                    try
                    {
                        return socket.Send([(byte)command]) == 1;
                    }
                    catch (SocketException)
                    {
                        return false;
                    }
                }
            }

            if (Environment.TickCount64 >= deadline)
            {
                return false;
            }

            Thread.Sleep(RetryDelay);
        }
    }

    internal static string NameOf(InstanceRole role, string instanceId) => $"{(role == InstanceRole.Agent ? "agent" : "ui")}-{instanceId}";

    internal static string PathOf(InstanceRole role, string instanceId) =>
        Path.Combine(RuntimeFolder.Path, $"{NameOf(role, instanceId)}.sock");

    private static Socket? Connect(InstanceRole role, string instanceId)
    {
        var path = PathOf(role, instanceId);
        if (!File.Exists(path))
        {
            return null;
        }

        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            socket.Connect(new UnixDomainSocketEndPoint(path));
            return socket;
        }
        catch (SocketException)
        {
            // Un fichier laissé par un plantage : personne n'écoute.
            socket.Dispose();
            return null;
        }
    }
}
