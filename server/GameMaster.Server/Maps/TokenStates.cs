using System.Text.Json.Serialization;
using GameMaster.Server.Characters;
using GameMaster.Server.Teams;

namespace GameMaster.Server.Maps;

/// <summary>Something that helps or hinders someone for a while, seen around their token.</summary>
/// <param name="Good">Whether it helps.</param>
/// <param name="Own">Whether the game master made it up.</param>
public sealed record TokenState(string Id, string Name, bool Good, bool Own = false)
{
    /// <summary>The rounds that remain, on a token. Null when nobody counts them.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Left { get; init; }

    /// <summary>What the game master counts with it on a character: doses, charges, a severity. Null without a counter.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Count { get; init; }
}

public static class TokenStates
{
    /// <summary>More would not be told apart around a token.</summary>
    public const int MaxPerToken = 8;

    public const int MaxCount = 999;

    /// <summary>In the language of the table. The screens draw each one by its id.</summary>
    public static IReadOnlyList<TokenState> Common =>
    [
        new("blessed", Texts.Say($"Béni"), true),
        new("protected", Texts.Say($"Protégé"), true),
        new("strong", Texts.Say($"Renforcé"), true),
        new("fast", Texts.Say($"Accéléré"), true),
        new("invisible", Texts.Say($"Invisible"), true),
        new("poisoned", Texts.Say($"Empoisonné"), false),
        new("burning", Texts.Say($"En feu"), false),
        new("bleeding", Texts.Say($"Saignement"), false),
        new("stunned", Texts.Say($"Étourdi"), false),
        new("prone", Texts.Say($"À terre"), false),
        new("held", Texts.Say($"Immobilisé"), false),
        new("slow", Texts.Say($"Ralenti"), false),
        new("blind", Texts.Say($"Aveuglé"), false),
        new("afraid", Texts.Say($"Effrayé"), false),
        new("bewitched", Texts.Say($"Ensorcelé"), false),
        new("unconscious", Texts.Say($"Inconscient"), false),
    ];

    /// <summary>All those that can be given in a team.</summary>
    public static IEnumerable<TokenState> For(Team team) => Common.Concat(team.States);

    /// <summary>Those that a character carries, in the order in which they came.</summary>
    public static IReadOnlyList<TokenState> Of(Team team, Character character)
    {
        TokenState[] known = [.. For(team)];
        return [.. character.States
            .Select(id => Array.Find(known, state => state.Id == id)).OfType<TokenState>()
            .Select(state => state with { Count = character.CountOf(state.Id) })];
    }
}
