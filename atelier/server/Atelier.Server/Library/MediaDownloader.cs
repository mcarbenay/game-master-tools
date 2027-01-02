using System.Net;
using System.Net.Sockets;

namespace Atelier.Server.Library;

/// <summary>
/// Fetches files from the public Internet only. The workshop lives in a home: a link that an assistant was
/// talked into following must not reach the router, the NAS or the workshop itself.
/// </summary>
public sealed class MediaDownloader(HttpMessageHandler handler, MediaIntake intake)
{
    public const long MaxSize = 200_000_000;
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(3);

    private static readonly IPNetwork[] Reserved =
    [
        .. new[]
        {
            "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16", "172.16.0.0/12", "192.0.0.0/24", "192.0.2.0/24",
            "192.88.99.0/24", "192.168.0.0/16", "198.18.0.0/15", "198.51.100.0/24", "203.0.113.0/24", "224.0.0.0/3",
        }.Select(IPNetwork.Parse),
    ];

    private readonly HttpClient _http = new(handler) { Timeout = Timeout.InfiniteTimeSpan };

    /// <param name="name">What to call it, or null for the name it has there.</param>
    /// <returns>The media, or the reason why not.</returns>
    public async Task<(Media? Media, string? Refusal)> FetchAsync(string link, string? name, MediaKind sound, CancellationToken cancellation)
    {
        if (!Uri.TryCreate(link, UriKind.Absolute, out Uri? address) || address.Scheme != Uri.UriSchemeHttps || address.UserInfo.Length > 0)
            return (null, Texts.Say($"Il faut un lien public qui commence par https."));
        using CancellationTokenSource patience = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        patience.CancelAfter(Patience);
        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, address);
            request.Headers.UserAgent.ParseAdd("Viginti/1.0");
            using HttpResponseMessage answer = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, patience.Token);
            if (!answer.IsSuccessStatusCode)
                return (null, Texts.Say($"Le site a répondu {(int)answer.StatusCode}."));
            await using Stream body = await answer.Content.ReadAsStreamAsync(patience.Token);
            return await intake.ReceiveUnknownAsync(body, name ?? NameOf(answer, address), sound, MaxSize, patience.Token);
        }
        catch (HttpRequestException)
        {
            return (null, Texts.Say($"Impossible de joindre ce site, ou son adresse n’est pas publique."));
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            return (null, Texts.Say($"Le site met trop longtemps à répondre."));
        }
    }

    /// <summary>Checks the address at the time of connecting, for each redirect too: a name may lead anywhere.</summary>
    public static HttpMessageHandler PublicOnly() => new SocketsHttpHandler
    {
        // A proxy would connect in our place, unchecked.
        UseProxy = false,
        UseCookies = false,
        MaxAutomaticRedirections = 5,
        ConnectTimeout = TimeSpan.FromSeconds(15),
        ConnectCallback = async (context, cancellation) =>
        {
            // Not IPv6: there, the devices of the home have public addresses too.
            IPAddress[] found = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, AddressFamily.InterNetwork, cancellation);
            if (found.Length == 0 || !found.All(IsPublic))
                throw new HttpRequestException("Not a public address.");
            Socket socket = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(found, context.DnsEndPoint.Port, cancellation);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        },
    };

    public static bool IsPublic(IPAddress address) =>
        address.AddressFamily == AddressFamily.InterNetwork && !Reserved.Any(network => network.Contains(address));

    private static string NameOf(HttpResponseMessage answer, Uri address) =>
        answer.Content.Headers.ContentDisposition is { } given && (given.FileNameStar ?? given.FileName?.Trim('"')) is { Length: > 0 } name
            ? name
            : Uri.UnescapeDataString(address.Segments[^1]);
}
