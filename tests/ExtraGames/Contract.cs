using System.Text.Json;

namespace ExtraGames;

/// <summary>What the table says and expects, the same for every game. See the README of game-server-template.</summary>
public sealed record Player(string Id, string Name);

/// <param name="Options">One value for each option of games.json.</param>
/// <param name="Language">"fr" or "en".</param>
public sealed record StartRequest(IReadOnlyList<Player> Players, IReadOnlyDictionary<string, string> Options, string Language);

/// <param name="State">As this game left it.</param>
public sealed record PlayRequest(
    JsonElement State, IReadOnlyList<Player> Players, string PlayerId, bool GameMaster, JsonElement Move, string Language);

/// <param name="State">Everything needed to go on. No screen receives it.</param>
/// <param name="Table">What everyone may see.</param>
/// <param name="Views">By player id, what that one alone may see.</param>
public sealed record Turn(object State, object? Table, IReadOnlyDictionary<string, object>? Views, bool Finished = false);

/// <summary>A move against the rules. The player reads the reason.</summary>
public sealed class Refusal(string french, string english) : Exception(french)
{
    public string In(string language) => language == "en" ? english : Message;
}
