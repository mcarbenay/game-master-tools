using System.Text.Json.Serialization;
using Atelier.Server.Campaigns;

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

public sealed class LoreEntry : CampaignDocument
{
    public required LoreType Type { get; init; }

    /// <summary>Markdown. A link to another entry is written <c>[@Name](fiche:id)</c>.</summary>
    public string Text { get; init; } = "";

    /// <summary>The players see the name of a known entry, never its texts.</summary>
    public bool KnownToPlayers { get; init; }

    /// <summary>For an NPC: voice, gestures, habits. Kept when the type changes, in case it changes back.</summary>
    public string Acting { get; init; } = "";

    /// <summary>For an NPC: useful rolls, one per line.</summary>
    public string Rolls { get; init; } = "";

    /// <summary>Pictures among the medias of the campaign, in order.</summary>
    public List<string> ImageIds { get; init; } = [];

    /// <summary>The one of these pictures that stands for it on the maps, or null.</summary>
    public string? PawnId { get; init; }
}
