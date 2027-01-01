using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace GameMaster.Server.Ambiance.Lights;

public interface ILampFinder
{
    /// <summary>The addresses where there may be a WLED.</summary>
    Task<IReadOnlyList<string>> SearchAsync(CancellationToken cancellation);
}

/// <summary>Every WLED announces itself on the local network, by multicast DNS. Who answers is all we need to know.</summary>
public sealed class LampFinder(ILogger<LampFinder> logger) : ILampFinder
{
    private const int Port = 5353;
    private static readonly IPAddress Group = IPAddress.Parse("224.0.0.251");
    private static readonly TimeSpan AskAgain = TimeSpan.FromSeconds(1);
    private const int Questions = 3;

    private static readonly byte[] Service = [5, .. "_wled"u8];

    /// <summary>"Who offers _wled._tcp.local?"</summary>
    private static readonly byte[] Question =
        [0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, .. Service, 4, .. "_tcp"u8, 5, .. "local"u8, 0, 0, 12, 0, 1];

    public async Task<IReadOnlyList<string>> SearchAsync(CancellationToken cancellation)
    {
        HashSet<string> found = [];
        List<Socket> sockets = [];
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        try
        {
            foreach (IPAddress local in LocalAddresses())
            {
                // From the usual port, the answers come to everyone. From another one, they come straight back.
                foreach (int port in new[] { Port, 0 })
                {
                    if (Open(local, port) is { } socket)
                        sockets.Add(socket);
                }
            }
            Task[] listening = [.. sockets.Select(socket => ListenAsync(socket, found, stop.Token))];
            for (int question = 0; question < Questions; question++)
            {
                foreach (Socket socket in sockets)
                {
                    try
                    {
                        await socket.SendToAsync(Question, new IPEndPoint(Group, Port), cancellation);
                    }
                    catch (SocketException exception)
                    {
                        logger.LogDebug(exception, "Une interface réseau refuse la recherche des lampes");
                    }
                }
                await Task.Delay(AskAgain, cancellation);
            }
            stop.Cancel();
            await Task.WhenAll(listening);
        }
        finally
        {
            stop.Cancel();
            sockets.ForEach(socket => socket.Dispose());
        }
        return [.. found];
    }

    private static IEnumerable<IPAddress> LocalAddresses() =>
        from card in NetworkInterface.GetAllNetworkInterfaces()
        where card.OperationalStatus == OperationalStatus.Up && card.SupportsMulticast && card.NetworkInterfaceType != NetworkInterfaceType.Loopback
        from address in card.GetIPProperties().UnicastAddresses
        where address.Address.AddressFamily == AddressFamily.InterNetwork
        select address.Address;

    private Socket? Open(IPAddress local, int port)
    {
        Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.Bind(new IPEndPoint(IPAddress.Any, port));
            socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, local.GetAddressBytes());
            if (port == Port)
                socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership, new MulticastOption(Group, local));
            return socket;
        }
        catch (SocketException exception)
        {
            logger.LogDebug(exception, "Pas de recherche de lampes depuis {Address}:{Port}", local, port);
            socket.Dispose();
            return null;
        }
    }

    private static async Task ListenAsync(Socket socket, HashSet<string> found, CancellationToken cancellation)
    {
        byte[] message = new byte[9000];
        try
        {
            while (true)
            {
                SocketReceiveFromResult received = await socket.ReceiveFromAsync(message, new IPEndPoint(IPAddress.Any, 0), cancellation);
                ReadOnlySpan<byte> content = message.AsSpan(0, received.ReceivedBytes);
                bool answers = content.Length > 12 && (content[2] & 0x80) != 0;
                if (answers && content.IndexOf(Service) >= 0)
                {
                    lock (found)
                        found.Add(((IPEndPoint)received.RemoteEndPoint).Address.ToString());
                }
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // The search is over.
        }
    }
}
