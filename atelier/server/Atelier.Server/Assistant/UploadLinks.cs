using System.Collections.Concurrent;
using System.Security.Cryptography;
using Atelier.Server.Library;

namespace Atelier.Server.Assistant;

/// <summary>Where files may be sent for a while, without any other proof than the address itself.</summary>
/// <param name="AccessId">The application that asked. Taking back its access closes the link.</param>
/// <param name="Sound">What the sounds sent there are.</param>
public sealed class UploadLink(string campaignId, MediaKind sound, string accessId, string by, DateTime expiresAt)
{
    private const int MaxTries = 200;

    private int _tries;

    public string CampaignId => campaignId;

    public MediaKind Sound => sound;

    public string AccessId => accessId;

    public string By => by;

    public bool IsOpen => expiresAt > DateTime.UtcNow && _tries < MaxTries;

    public ConcurrentQueue<Media> Received { get; } = new();

    public bool Try() => expiresAt > DateTime.UtcNow && Interlocked.Increment(ref _tries) <= MaxTries;
}

/// <summary>
/// An assistant cannot write the bytes of a file in a call, so it gets an address to send them to, or to give to the person.
/// Kept in memory: a restart closes them all.
/// </summary>
public sealed class UploadLinks
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    /// <summary>What was received can still be read once the link is closed.</summary>
    private static readonly TimeSpan Memory = TimeSpan.FromHours(6);

    private readonly ConcurrentDictionary<string, (UploadLink Link, DateTime ForgetAt)> _links = new();

    public string Open(string campaignId, MediaKind sound, string accessId, string by)
    {
        foreach ((string old, (UploadLink _, DateTime forgetAt)) in _links)
        {
            if (forgetAt < DateTime.UtcNow)
                _links.TryRemove(old, out _);
        }
        string key = AssistantDoor.Base64Url(RandomNumberGenerator.GetBytes(32));
        _links[key] = (new UploadLink(campaignId, sound, accessId, by, DateTime.UtcNow + Lifetime), DateTime.UtcNow + Memory);
        return key;
    }

    public UploadLink? Find(string key) => _links.TryGetValue(key, out (UploadLink Link, DateTime _) found) ? found.Link : null;
}
