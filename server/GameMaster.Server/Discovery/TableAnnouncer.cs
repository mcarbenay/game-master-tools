using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace GameMaster.Server.Discovery;

/// <summary>Tells the local network where the table is, by multicast DNS, so that the televisions find it without its address.</summary>
public sealed class TableAnnouncer(IServer server, IHostApplicationLifetime life, ILogger<TableAnnouncer> logger) : BackgroundService
{
    private const int Port = 5353;
    private static readonly IPEndPoint Everyone = new(IPAddress.Parse("224.0.0.251"), Port);
    /// <summary>The Wi-Fi may come up long after the table, or change its address.</summary>
    private static readonly TimeSpan LookAgain = TimeSpan.FromSeconds(10);
    /// <summary>Once may be lost.</summary>
    private const int Hellos = 2;

    /// <summary>One network card, with its address there.</summary>
    private sealed record Place(int Card, IPAddress Address);

    private sealed record Listening(Socket Socket, Task Task);

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        if (await ListenedPortAsync(stopping) is not { } port)
            return;
        TableRecords records = new(Environment.MachineName, port);
        Dictionary<Place, Listening> open = [];
        using PeriodicTimer timer = new(LookAgain);
        try
        {
            do
            {
                HashSet<Place> places = [.. Places()];
                foreach (Place gone in open.Keys.Where(place => !places.Contains(place) || open[place].Task.IsCompleted).ToList())
                {
                    open.Remove(gone, out Listening? closed);
                    closed!.Socket.Dispose();
                }
                foreach (Place place in places.Where(place => !open.ContainsKey(place)))
                {
                    if (Open(place) is not { } socket)
                        continue;
                    open[place] = new Listening(socket, AnswerAsync(socket, place, records, stopping));
                    logger.LogInformation("La table s'annonce sur {Address}, port {Port}", place.Address, port);
                }
            }
            while (await timer.WaitForNextTickAsync(stopping));
        }
        catch (OperationCanceledException)
        {
            // The table closes.
        }
        finally
        {
            foreach ((Place place, Listening listening) in open)
            {
                try
                {
                    listening.Socket.SendTo(records.Goodbye(place.Address), Everyone);
                }
                catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
                {
                    // The network left first.
                }
                listening.Socket.Dispose();
            }
        }
    }

    /// <summary>Null when nothing listens to the network, as in the tests.</summary>
    private async Task<int?> ListenedPortAsync(CancellationToken stopping)
    {
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using (life.ApplicationStarted.Register(started.SetResult))
        using (stopping.Register(() => started.TrySetCanceled()))
        {
            try
            {
                await started.Task;
            }
            catch (OperationCanceledException)
            {
                return null;
            }
        }
        return server.Features.Get<IServerAddressesFeature>()?.Addresses
            .Select(address => BindingAddress.Parse(address))
            .Where(address => address.Scheme == "http" && address.Host is not ("localhost" or "127.0.0.1" or "[::1]"))
            .Select(address => (int?)address.Port)
            .FirstOrDefault();
    }

    private static IEnumerable<Place> Places() =>
        from card in NetworkInterface.GetAllNetworkInterfaces()
        where card.OperationalStatus is OperationalStatus.Up or OperationalStatus.Unknown
            && card.SupportsMulticast && card.NetworkInterfaceType != NetworkInterfaceType.Loopback
        let addresses = card.GetIPProperties()
        from address in addresses.UnicastAddresses
        where address.Address.AddressFamily == AddressFamily.InterNetwork
        select new Place(addresses.GetIPv4Properties().Index, address.Address);

    private Socket? Open(Place place)
    {
        Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            // Avahi listens to the same port on the Raspberry Pi.
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.PacketInformation, true);
            socket.Bind(new IPEndPoint(IPAddress.Any, Port));
            socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, place.Address.GetAddressBytes());
            socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 255);
            socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership, new MulticastOption(Everyone.Address, place.Address));
            return socket;
        }
        catch (SocketException exception)
        {
            logger.LogDebug(exception, "La table ne peut pas s'annoncer sur {Address}", place.Address);
            socket.Dispose();
            return null;
        }
    }

    private async Task AnswerAsync(Socket socket, Place place, TableRecords records, CancellationToken stopping)
    {
        byte[] message = new byte[9000];
        try
        {
            for (int hello = 0; hello < Hellos; hello++)
            {
                if (hello > 0)
                    await Task.Delay(TimeSpan.FromSeconds(1), stopping);
                await socket.SendToAsync(records.Hello(place.Address), Everyone, stopping);
            }
            while (true)
            {
                SocketReceiveMessageFromResult received =
                    await socket.ReceiveMessageFromAsync(message, new IPEndPoint(IPAddress.Any, 0), stopping);
                // Every socket of this port hears all the cards. Each answers for its own.
                if (received.PacketInformation.Interface != place.Card)
                    continue;
                IPEndPoint sender = (IPEndPoint)received.RemoteEndPoint;
                bool direct = sender.Port != Port;
                if (records.Answer(message.AsSpan(0, received.ReceivedBytes), place.Address, direct) is { } answer)
                    await socket.SendToAsync(answer, direct ? sender : Everyone, stopping);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // Opened again at the next look, unless the table closes.
        }
    }
}
