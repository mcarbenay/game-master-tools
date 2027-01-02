using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Atelier.Server.Data;
using MongoDB.Driver;

namespace Atelier.Server.Assistant;

public sealed record IssuedTokens(string Access, string Refresh, TimeSpan Lifetime);

/// <summary>What a person has just agreed to, until the application fetches its tokens.</summary>
public sealed record Agreement(string Client, string ClientName, string RedirectUri, string Challenge, DateTime ExpiresAt);

/// <summary>
/// Decides who may come in from the Internet. There is no password: the workshop, which is only reachable from home,
/// gives a code that works once. Codes and tokens are only kept as hashes.
/// </summary>
public sealed class AssistantDoor(AtelierDatabase database)
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan AgreementLifetime = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan AccessLifetime = TimeSpan.FromHours(1);
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(90);

    /// <summary>An application whose connection dropped may ask again with the token it has just used.</summary>
    private static readonly TimeSpan SecondChance = TimeSpan.FromMinutes(1);

    private const int MaxTries = 10;

    /// <summary>Without the letters and digits that look alike.</summary>
    private const string CodeLetters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 8;

    private static readonly FilterDefinition<AssistantSettings> Only =
        Builders<AssistantSettings>.Filter.Eq(settings => settings.Id, AssistantSettings.OnlyId);

    private readonly ConcurrentDictionary<string, Agreement> _agreements = new();

    public async Task<AssistantSettings> SettingsAsync(CancellationToken cancellation) =>
        await database.AssistantSettings.Find(Only).FirstOrDefaultAsync(cancellation) ?? new AssistantSettings();

    /// <summary>The tokens were given for the former address, so everyone has to come in again.</summary>
    public async Task SetAddressAsync(string? address, CancellationToken cancellation)
    {
        if ((await SettingsAsync(cancellation)).Address == address)
            return;
        await database.AssistantSettings.UpdateOneAsync(
            Only,
            Builders<AssistantSettings>.Update
                .Set(settings => settings.Address, address)
                .Set(settings => settings.Key, RandomNumberGenerator.GetBytes(32))
                .Unset(settings => settings.CodeHash),
            new UpdateOptions { IsUpsert = true },
            cancellation);
        _agreements.Clear();
        await database.AssistantTokens.DeleteManyAsync(Builders<AssistantToken>.Filter.Empty, cancellation);
        await database.AssistantAccesses.DeleteManyAsync(Builders<AssistantAccess>.Filter.Empty, cancellation);
    }

    /// <summary>Replaces the code given before, if it was not used.</summary>
    public async Task<(string Code, DateTime ExpiresAt)> NewCodeAsync(CancellationToken cancellation)
    {
        string code = RandomNumberGenerator.GetString(CodeLetters, CodeLength);
        DateTime expiresAt = DateTime.UtcNow + CodeLifetime;
        await database.AssistantSettings.UpdateOneAsync(
            Only,
            Builders<AssistantSettings>.Update
                .Set(settings => settings.CodeHash, Hash(code))
                .Set(settings => settings.CodeExpiresAt, expiresAt)
                .Set(settings => settings.CodeTries, 0),
            cancellationToken: cancellation);
        return (code, expiresAt);
    }

    /// <summary>Uses up the code. After too many wrong ones, even the right one is refused.</summary>
    public async Task<bool> UseCodeAsync(string typed, CancellationToken cancellation)
    {
        string code = string.Concat(typed.Where(char.IsAsciiLetterOrDigit)).ToUpperInvariant();
        FilterDefinition<AssistantSettings> usable = Only
            & Builders<AssistantSettings>.Filter.Gt(settings => settings.CodeExpiresAt, DateTime.UtcNow)
            & Builders<AssistantSettings>.Filter.Lt(settings => settings.CodeTries, MaxTries);
        UpdateResult used = await database.AssistantSettings.UpdateOneAsync(
            usable & Builders<AssistantSettings>.Filter.Eq(settings => settings.CodeHash, Hash(code)),
            Builders<AssistantSettings>.Update.Unset(settings => settings.CodeHash),
            cancellationToken: cancellation);
        if (used.ModifiedCount > 0)
            return true;
        await database.AssistantSettings.UpdateOneAsync(
            Only, Builders<AssistantSettings>.Update.Inc(settings => settings.CodeTries, 1), cancellationToken: cancellation);
        return false;
    }

    public string Agree(string client, string clientName, string redirectUri, string challenge)
    {
        foreach ((string old, Agreement agreement) in _agreements)
        {
            if (agreement.ExpiresAt < DateTime.UtcNow)
                _agreements.TryRemove(old, out _);
        }
        string code = NewSecret();
        _agreements[Hash(code)] = new Agreement(client, clientName, redirectUri, challenge, DateTime.UtcNow + AgreementLifetime);
        return code;
    }

    /// <param name="verifier">Proves that the application is the one that started, as in RFC 7636.</param>
    public async Task<IssuedTokens?> OpenAsync(string code, string client, string redirectUri, string verifier, CancellationToken cancellation)
    {
        if (!_agreements.TryRemove(Hash(code), out Agreement? agreement)
            || agreement.ExpiresAt < DateTime.UtcNow
            || agreement.Client != client
            || agreement.RedirectUri != redirectUri
            || agreement.Challenge != Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))))
            return null;
        AssistantAccess access = new(Guid.CreateVersion7().ToString(), agreement.ClientName, DateTime.UtcNow, DateTime.UtcNow);
        await database.AssistantAccesses.InsertOneAsync(access, cancellationToken: cancellation);
        return await IssueAsync(access.Id, client, cancellation);
    }

    public async Task<IssuedTokens?> RenewAsync(string refresh, string client, CancellationToken cancellation)
    {
        string hash = Hash(refresh);
        AssistantToken? token = await database.AssistantTokens
            .Find(one => one.Id == hash && one.Refresh && one.Client == client && one.ExpiresAt > DateTime.UtcNow)
            .FirstOrDefaultAsync(cancellation);
        if (token is null || !await database.AssistantAccesses.Find(one => one.Id == token.AccessId).AnyAsync(cancellation))
            return null;
        await database.AssistantTokens.UpdateOneAsync(
            one => one.Id == hash,
            Builders<AssistantToken>.Update.Min(one => one.ExpiresAt, DateTime.UtcNow + SecondChance),
            cancellationToken: cancellation);
        return await IssueAsync(token.AccessId, client, cancellation);
    }

    /// <summary>Null when the token is unknown, too old, or belongs to an access that was taken back.</summary>
    public async Task<AssistantAccess?> RecogniseAsync(string bearer, CancellationToken cancellation)
    {
        string hash = Hash(bearer);
        AssistantToken? token = await database.AssistantTokens
            .Find(one => one.Id == hash && !one.Refresh && one.ExpiresAt > DateTime.UtcNow)
            .FirstOrDefaultAsync(cancellation);
        if (token is null)
            return null;
        AssistantAccess? access = await database.AssistantAccesses.Find(one => one.Id == token.AccessId).FirstOrDefaultAsync(cancellation);
        if (access is not null && access.LastUsedAt < DateTime.UtcNow.AddMinutes(-1))
        {
            await database.AssistantAccesses.UpdateOneAsync(
                one => one.Id == access.Id,
                Builders<AssistantAccess>.Update.Set(one => one.LastUsedAt, DateTime.UtcNow),
                cancellationToken: cancellation);
        }
        return access;
    }

    /// <summary>Whether this access was not taken back.</summary>
    public Task<bool> IsKnownAsync(string accessId, CancellationToken cancellation) =>
        database.AssistantAccesses.Find(access => access.Id == accessId).AnyAsync(cancellation);

    public Task<List<AssistantAccess>> AccessesAsync(CancellationToken cancellation) => database.AssistantAccesses
        .Find(Builders<AssistantAccess>.Filter.Empty).SortBy(access => access.CreatedAt).ToListAsync(cancellation);

    public async Task CloseAsync(string accessId, CancellationToken cancellation)
    {
        await database.AssistantAccesses.DeleteOneAsync(access => access.Id == accessId, cancellation);
        await database.AssistantTokens.DeleteManyAsync(token => token.AccessId == accessId, cancellation);
    }

    public static string Base64Url(ReadOnlySpan<byte> bytes) => System.Buffers.Text.Base64Url.EncodeToString(bytes);

    private async Task<IssuedTokens> IssueAsync(string accessId, string client, CancellationToken cancellation)
    {
        IssuedTokens tokens = new(NewSecret(), NewSecret(), AccessLifetime);
        await database.AssistantTokens.InsertManyAsync(
            [
                new AssistantToken(Hash(tokens.Access), accessId, client, false, DateTime.UtcNow + AccessLifetime),
                new AssistantToken(Hash(tokens.Refresh), accessId, client, true, DateTime.UtcNow + RefreshLifetime),
            ],
            cancellationToken: cancellation);
        return tokens;
    }

    private static string NewSecret() => Base64Url(RandomNumberGenerator.GetBytes(32));

    private static string Hash(string secret) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
}
