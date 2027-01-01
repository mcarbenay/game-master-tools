using System.Text.Json.Serialization;
using Atelier.Server.Campaigns;

namespace Atelier.Server.Ambiances;

[JsonConverter(typeof(JsonStringEnumConverter<MusicMode>))]
public enum MusicMode
{
    /// <summary>The music already playing goes on.</summary>
    [JsonStringEnumMemberName("garder")]
    Keep,

    [JsonStringEnumMemberName("silence")]
    Silence,

    [JsonStringEnumMemberName("jouer")]
    Play,
}

/// <param name="Volume">From 0 to 100.</param>
public sealed record AmbianceMusic(MusicMode Mode, string? MediaId, int Volume);

/// <param name="Volume">From 0 to 100.</param>
public sealed record AmbianceBackground(string MediaId, int Volume);

[JsonConverter(typeof(JsonStringEnumConverter<LightMovement>))]
public enum LightMovement
{
    [JsonStringEnumMemberName("fixe")]
    Fixed,

    [JsonStringEnumMemberName("bougie")]
    Candle,

    [JsonStringEnumMemberName("flammes")]
    Flames,

    [JsonStringEnumMemberName("orage")]
    Storm,

    [JsonStringEnumMemberName("respiration")]
    Breathing,

    [JsonStringEnumMemberName("eau")]
    Water,
}

/// <summary>One to three colours and a movement, not lamps: each table sends them to its own.</summary>
/// <param name="Color">As #rrggbb.</param>
/// <param name="Power">From 0 to 100.</param>
/// <param name="Color2">Never null when there is a third one.</param>
public sealed record AmbianceLight(string Color, int Power, LightMovement Movement = LightMovement.Fixed, string? Color2 = null, string? Color3 = null);

/// <summary>What starts together at the table, and the effects to keep at hand.</summary>
public sealed class Ambiance : CampaignDocument
{
    public AmbianceMusic Music { get; init; } = new(MusicMode.Keep, null, 70);

    public List<AmbianceBackground> Backgrounds { get; init; } = [];

    /// <summary>Shown as buttons, never started on their own.</summary>
    public List<string> EffectIds { get; init; } = [];

    /// <summary>Null leaves the lamps as they are.</summary>
    public AmbianceLight? Light { get; init; }

    /// <summary>Offered in every scene, for when the game takes an unexpected turn.</summary>
    public bool General { get; init; }
}
