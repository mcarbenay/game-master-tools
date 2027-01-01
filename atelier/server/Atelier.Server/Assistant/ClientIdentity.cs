using System.Security.Cryptography;
using System.Text.Json;

namespace Atelier.Server.Assistant;

/// <summary>
/// An application that asked to be known. Anyone on the Internet may ask, so nothing is stored:
/// its identifier carries what it said, signed.
/// </summary>
public sealed record ClientIdentity(string Name, List<string> RedirectUris)
{
    /// <summary>Claude on the web, on a phone and on a computer all come back through its own server.</summary>
    private static readonly string[] Hosted = ["https://claude.ai/api/mcp/auth_callback", "https://claude.com/api/mcp/auth_callback"];

    /// <summary>An answer never leaves for anywhere else than Claude, or the computer of the person.</summary>
    public static bool IsTrusted(string redirectUri) => Hosted.Contains(redirectUri) || Loopback(redirectUri) is not null;

    public bool Accepts(string redirectUri) =>
        IsTrusted(redirectUri)
        && (RedirectUris.Contains(redirectUri)
            // A program on a computer takes the port that is free at that moment.
            || (Loopback(redirectUri) is { } wanted && RedirectUris.Any(known => Loopback(known) == wanted)));

    public string Sign(byte[] key)
    {
        byte[] content = JsonSerializer.SerializeToUtf8Bytes(this);
        return $"{AssistantDoor.Base64Url(content)}.{AssistantDoor.Base64Url(HMACSHA256.HashData(key, content))}";
    }

    public static ClientIdentity? Read(string? id, byte[] key)
    {
        if (id?.Split('.') is not [string content, string signature])
            return null;
        try
        {
            byte[] bytes = System.Buffers.Text.Base64Url.DecodeFromChars(content);
            return CryptographicOperations.FixedTimeEquals(
                HMACSHA256.HashData(key, bytes), System.Buffers.Text.Base64Url.DecodeFromChars(signature))
                ? JsonSerializer.Deserialize<ClientIdentity>(bytes)
                : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>The address without its port, or null when it is not on the computer itself.</summary>
    private static string? Loopback(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out Uri? uri)
        && uri is { Scheme: "http", Host: "localhost" or "127.0.0.1" or "[::1]", UserInfo: "", Fragment: "" }
            ? uri.Host + uri.PathAndQuery
            : null;
}
