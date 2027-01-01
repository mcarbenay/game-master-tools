using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Atelier.Server.Assistant;

/// <summary>A single document. Nothing answers on the assistant port until <see cref="Address"/> is known.</summary>
[BsonIgnoreExtraElements]
public sealed class AssistantSettings
{
    public const string OnlyId = "settings";

    public string Id { get; init; } = OnlyId;

    /// <summary>How the assistants reach the port from the Internet, such as <c>https://mcp.example.org</c>.</summary>
    public string? Address { get; init; }

    /// <summary>Signs the identifiers given to the applications.</summary>
    public byte[] Key { get; init; } = [];

    public string? CodeHash { get; init; }

    public DateTime CodeExpiresAt { get; init; }

    public int CodeTries { get; init; }
}

/// <summary>An application that someone let in.</summary>
[BsonIgnoreExtraElements]
public sealed record AssistantAccess(string Id, string Name, DateTime CreatedAt, DateTime LastUsedAt);

/// <param name="Id">The hash of the token, which is not kept.</param>
/// <param name="Client">The only application that may use it.</param>
public sealed record AssistantToken(string Id, string AccessId, string Client, bool Refresh, DateTime ExpiresAt);

/// <summary>What an assistant wrote, with what was there before.</summary>
/// <param name="Before">The former values of the changed fields. Empty for a new document.</param>
/// <param name="After">Their new values.</param>
[BsonIgnoreExtraElements]
public sealed record AssistantChange(
    string Id,
    string CampaignId,
    DateTime At,
    string By,
    string Kind,
    string DocumentId,
    string Name,
    bool Created,
    BsonDocument Before,
    BsonDocument After,
    DateTime? UndoneAt = null);
