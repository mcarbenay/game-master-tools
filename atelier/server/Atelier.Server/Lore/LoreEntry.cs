using System.Text.Json.Serialization;
using Atelier.Server.Data;

namespace Atelier.Server.Lore;

[JsonConverter(typeof(JsonStringEnumConverter<LoreType>))]
public enum LoreType
{
    [JsonStringEnumMemberName("lieu")]
    Place,

    [JsonStringEnumMemberName("pnj")]
    Npc,

    [JsonStringEnumMemberName("groupe")]
    Group,

    [JsonStringEnumMemberName("secret")]
    Secret,
}

public sealed class LoreEntry : VersionedDocument
{
    public required string CampaignId { get; init; }

    public required LoreType Type { get; init; }

    public required string Name { get; init; }

    /// <summary>Markdown. A link to another entry is written <c>[@Name](fiche:id)</c>.</summary>
    public string Text { get; init; } = "";

    /// <summary>The players see the name of a known entry, never its texts.</summary>
    public bool KnownToPlayers { get; init; }

    /// <summary>For an NPC: voice, gestures, habits. Kept when the type changes, in case it changes back.</summary>
    public string Acting { get; init; } = "";

    /// <summary>For an NPC: useful rolls, one per line.</summary>
    public string Rolls { get; init; } = "";
}
