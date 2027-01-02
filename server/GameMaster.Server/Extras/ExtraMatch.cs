using System.Text.Json;
using GameMaster.Server.Characters;
using Viginti.Rules;

namespace GameMaster.Server.Extras;

/// <summary>The match being played. The table keeps it all: the game server remembers nothing.</summary>
/// <param name="State">What the game needs to go on, secrets included. Only the game server ever gets it.</param>
/// <param name="Table">What everyone may see.</param>
/// <param name="Views">What each player sees on top of that, by person id.</param>
public sealed record ExtraMatch(
    string Id, string PackageId, string GameId, LocalText Title, string Page, IReadOnlyList<ExtraPlayer> Players,
    int Step, JsonElement State, JsonElement? Table, IReadOnlyDictionary<string, JsonElement>? Views, bool Finished)
{
    public ExtraMatch After(ExtraTurn turn) => this with
    {
        Step = Step + 1,
        State = turn.State!.Value,
        Table = turn.Table,
        Views = turn.Views,
        Finished = turn.Finished,
    };
}

public sealed record ExtraPlayer(string Id, string Name);

/// <summary>What every screen of the house may know of the match.</summary>
/// <param name="Page">Address of its page.</param>
public sealed record ExtraState(
    string Id, string Title, string Page, IReadOnlyList<ExtraPlayer> Players, int Step, JsonElement? Table, bool Finished)
{
    public static ExtraState Of(ExtraMatch match) => new(
        match.Id, match.Title.ToString(), $"{ExtraEndpoints.PagesPath}/{match.Id}/{match.Page}", match.Players, match.Step, match.Table, match.Finished);
}

/// <summary>To each device, what its holder alone may see. Null for someone who does not play.</summary>
/// <param name="Step">To show it with the <see cref="ExtraState"/> of the same step.</param>
public sealed record ExtraView(string Id, int Step, JsonElement? View);

// What the table and a game server say to each other, described in https://github.com/viginti-app/game-server-template.

public sealed record ExtraStart(IReadOnlyList<ExtraPlayer> Players, IReadOnlyDictionary<string, string> Options, string Language);

/// <param name="GameMaster">Whether the move comes from the game master, who may also be a player.</param>
public sealed record ExtraMove(
    JsonElement State, IReadOnlyList<ExtraPlayer> Players, string PlayerId, bool GameMaster, JsonElement Move, string Language);

public sealed record ExtraTurn(JsonElement? State, JsonElement? Table, Dictionary<string, JsonElement>? Views, bool Finished = false);
