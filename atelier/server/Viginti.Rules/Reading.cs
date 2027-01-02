using System.Text.Json.Serialization;

namespace Viginti.Rules;

/// <summary>How a result sounds: what color it gets on the screens.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<RollTone>))]
public enum RollTone
{
    [JsonStringEnumMemberName("neutral")]
    Neutral,

    [JsonStringEnumMemberName("good")]
    Good,

    [JsonStringEnumMemberName("bad")]
    Bad,

    [JsonStringEnumMemberName("disaster")]
    Disaster,
}

/// <param name="Total">What to show in large.</param>
/// <param name="Verdict">In a few words.</param>
/// <param name="Note">How the dice led there.</param>
/// <param name="Faces">Everything that was thrown or typed, in order.</param>
/// <param name="Dice">What to draw, or null when the total says it all, or when nobody typed each die.</param>
/// <param name="Expected">What was needed, in words, or null when nothing was.</param>
/// <param name="ExpectedHidden">Whether only the game master may read what was needed.</param>
/// <param name="Thrown">Each die as an object that rolls, or null when nobody typed each die.</param>
public sealed record Reading(
    string Total, string Verdict, RollTone Tone, string Note, IReadOnlyList<int> Faces, IReadOnlyList<Die>? Dice = null,
    string? Expected = null, bool ExpectedHidden = false, IReadOnlyList<ThrownDie>? Thrown = null)
{
    public Reading ForPlayers() => ExpectedHidden ? this with { Expected = null } : this;
}

/// <param name="Tone">Good when it helps: a hit, a double. Bad when it may hurt.</param>
/// <param name="Risk">Whether it looks different from the others, as the risk dice do.</param>
public sealed record Die(int Face, RollTone Tone = RollTone.Neutral, bool Risk = false);

/// <param name="Sides">100 for the one that gives the tens, next to a ten-sided die.</param>
/// <param name="Face">From 1, or from 0 to 90 for the tens.</param>
/// <param name="Wave">0 for the first throw. Those of wave 1 were called for by the first ones, and so on.</param>
/// <param name="Risk">See <see cref="Die"/>.</param>
public sealed record ThrownDie(int Sides, int Face, RollTone Tone = RollTone.Neutral, int Wave = 0, bool Risk = false);

/// <summary>A real die to throw and type, before the result can be read.</summary>
/// <param name="Die">Its faces, or null for a count.</param>
public sealed record NeededDie(string Text, int Min, int Max, int? Die);
