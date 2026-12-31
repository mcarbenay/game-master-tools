using System.Text.Json.Serialization;
using Atelier.Server.Data;

namespace Atelier.Server.Campaigns;

[JsonConverter(typeof(JsonStringEnumConverter<GameSystem>))]
public enum GameSystem
{
    [JsonStringEnumMemberName("ars-magica")]
    ArsMagica,

    [JsonStringEnumMemberName("cthulhu")]
    Cthulhu,

    [JsonStringEnumMemberName("shadowrun")]
    Shadowrun,

    [JsonStringEnumMemberName("autre")]
    Other,
}

public sealed class Campaign : VersionedDocument
{
    public required string Name { get; init; }

    public required GameSystem Game { get; init; }

    /// <summary>Markdown.</summary>
    public string Text { get; init; } = "";
}
