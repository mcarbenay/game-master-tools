using System.Text.Json.Serialization;
using MongoDB.Bson.Serialization.Attributes;

namespace Atelier.Server.Data;

/// <summary>
/// A document edited by several people. <see cref="Version"/> grows with every change,
/// so that a save made from an outdated copy is refused instead of overwriting.
/// </summary>
[BsonIgnoreExtraElements(Inherited = true)]
public abstract class VersionedDocument
{
    /// <summary>A GUID rather than an ObjectId: it stays valid when a campaign moves to another server.</summary>
    [BsonId]
    public string Id { get; init; } = Guid.CreateVersion7().ToString();

    public int Version { get; init; } = 1;

    public DateTime UpdatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>Deleted documents are kept, so that a deletion can be undone.</summary>
    [JsonIgnore]
    public DateTime? DeletedAt { get; init; }
}
