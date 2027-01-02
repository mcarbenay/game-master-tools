using System.Text.Json.Serialization;
using GameMaster.Server.Maps;
using GameMaster.Server.Teams;

namespace GameMaster.Server.Characters;

/// <summary>Someone of a team, and what was written on their sheet. Only what differs from the pack is kept.</summary>
public sealed class Character
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    /// <summary>What they do, in a word or two: "médecin", "Bonisagus".</summary>
    public string Role { get; set; } = "";

    /// <summary>One of the groups of the game system, or null.</summary>
    public string? Group { get; set; }

    /// <summary>What they are, among the kinds of the game system, or null for the first one.</summary>
    public string? Kind { get; set; }

    /// <summary>Nobody, one person or several.</summary>
    public List<PlayerRef> Players { get; set; } = [];

    /// <summary>Whether any player of the team may take it, such as a servant that they share.</summary>
    public bool Everyone { get; set; }

    /// <summary>By trait id.</summary>
    public Dictionary<string, int> Traits { get; set; } = [];

    /// <summary>By gauge id.</summary>
    public Dictionary<string, GaugeState> Gauges { get; set; } = [];

    /// <summary>What was written in each list, by list id.</summary>
    public Dictionary<string, List<SheetEntry>> Lists { get; set; } = [];

    public List<Media> Medias { get; set; } = [];

    /// <summary>Id of the chosen picture, or null for the first one.</summary>
    public string? Portrait { get; set; }

    /// <summary>Id of the picture that stands for them on the maps, or null for the portrait.</summary>
    public string? Pawn { get; set; }

    /// <summary>Ids of what helps or hinders them, from one map to the next. See <see cref="Maps.TokenStates"/>.</summary>
    public List<string> States { get; set; } = [];

    /// <summary>The counters of some of them, by state id.</summary>
    public Dictionary<string, int> StateCounts { get; set; } = [];

    public int? CountOf(string stateId) => StateCounts.TryGetValue(stateId, out int count) ? count : null;

    [JsonIgnore]
    public Media? PawnMedia => Medias.Find(media => media.Id == Pawn && media.Kind == MediaKind.Image) ?? PortraitMedia;

    [JsonIgnore]
    public Media? PortraitMedia => Medias.Find(media => media.Id == Portrait && media.Kind == MediaKind.Image)
        ?? Medias.Find(media => media.Kind == MediaKind.Image);
}

/// <param name="Value">The points, the rank of the level, or the boxes ticked.</param>
/// <param name="Max">Null for that of the pack, or when there is none.</param>
/// <param name="Counts">How many wounds of each level.</param>
/// <param name="Fresh">A box was just ticked, and its player has not said yet that the effect is over.</param>
public sealed record GaugeState(int Value, int? Max = null, IReadOnlyList<int>? Counts = null, bool Fresh = false);

/// <summary>A line of a list: a weapon, a contact…</summary>
/// <param name="Id">Empty for a new one.</param>
/// <param name="Values">By field id. A trait is its id. A field left empty is not there.</param>
public sealed record SheetEntry(string Id, string Name, IReadOnlyDictionary<string, string> Values);

/// <summary>A sheet with every value filled in, for its player and for the game master.</summary>
/// <param name="Penalty">What the gauges take away from the rolls.</param>
/// <param name="Ask">The roll the game master waits for, or null.</param>
/// <param name="States">What helps or hinders them, until the game master takes it away.</param>
/// <param name="Kind">Null when the game has none.</param>
public sealed record CharacterSheet(
    string Id, string Name, string Role, IReadOnlyList<PlayerRef> Players,
    IReadOnlyDictionary<string, int> Traits, IReadOnlyDictionary<string, GaugeState> Gauges, int Penalty, AskedRoll? Ask,
    IReadOnlyList<ShownMedia> Medias, IReadOnlyDictionary<string, IReadOnlyList<SheetEntry>> Lists,
    IReadOnlyList<TokenState> States, string? Kind = null);

/// <param name="Difficulty">Only when the player needs it to choose their risk, and when it is not hidden.
/// In the other games, the players learn it with the result.</param>
public sealed record AskedRoll(string RollId, string Name, int? Difficulty = null);

/// <summary>To a player.</summary>
/// <param name="System">Address of the pack, different for each version, or null when the campaign has none.</param>
/// <param name="Sheet">The character being played, or null without one.</param>
/// <param name="Characters">All those of this player.</param>
/// <param name="Team">Null when no team is playing.</param>
/// <param name="Journal">Changes with the journal.</param>
/// <param name="Mine">Every character of this player, in every team, even when nobody plays: what can be prepared.</param>
/// <param name="TeamMedias">Those of the whole team. Those of the character are on the sheet.</param>
/// <param name="TeamGauges">What the team shares, by gauge id.</param>
public sealed record SheetState(
    string? System, CharacterSheet? Sheet, IReadOnlyList<OwnCharacter> Characters, string? Team, int Journal,
    IReadOnlyList<ShownMedia> TeamMedias, PlayerVoices Voices, IReadOnlyList<OwnMedias> Mine,
    IReadOnlyDictionary<string, int> TeamGauges);

public sealed record OwnMedias(string Id, string Name, string Team, IReadOnlyList<ShownMedia> Medias);

/// <param name="Ask">The roll the game master waits for, or null.</param>
public sealed record OwnCharacter(string Id, string Name, AskedRoll? Ask);

/// <summary>For the game master alone.</summary>
/// <param name="Journal">The last rolls, the latest first, secret ones included.</param>
/// <param name="Sheets">Those of the characters in play, not of the whole team.</param>
/// <param name="TeamId">Null when no team is playing.</param>
/// <param name="PlayedScenes">Identifiers of those that the team has already played.</param>
/// <param name="JournalVersion">Changes with the whole journal.</param>
/// <param name="TeamGauges">What the team shares, by gauge id.</param>
public sealed record CharactersState(
    string? System, IReadOnlyList<CharacterSheet> Sheets, IReadOnlyList<JournalEntry> Journal,
    string? TeamId, IReadOnlyList<string> PlayedScenes, int JournalVersion,
    IReadOnlyList<ShownMedia> TeamMedias, VoicesState Voices, IReadOnlyDictionary<string, int> TeamGauges);

/// <summary>To fill in a sheet away from the game.</summary>
/// <param name="System">Address of the pack.</param>
/// <param name="States">All those that can be given to them.</param>
public sealed record OpenSheet(string System, CharacterSheet Sheet, IReadOnlyList<TokenState> States);

/// <param name="Secret">Made by the game master, for nobody else.</param>
/// <param name="Age">In seconds, when this was sent: the clock of a screen may be wrong.</param>
public sealed record JournalEntry(string Id, string Who, string Roll, Reading Reading, bool Secret, double Age);

/// <summary>What everyone may see of a roll.</summary>
/// <param name="Age">In seconds, when this was sent.</param>
public sealed record PublicRoll(string Id, string Who, string Roll, string Total, string Verdict, RollTone Tone, IReadOnlyList<Die>? Dice, string? Expected, double Age,
    IReadOnlyList<ThrownDie>? Thrown = null);

/// <param name="Picks">One trait for each part of the roll, in order.</param>
/// <param name="Limit">The trait that limits the hits, when the roll leaves the choice.</param>
/// <param name="Typed">What was read on real dice so far, or null for the dice of the application.</param>
/// <param name="Again">Throws all the dice of the last roll again, against a point of a gauge. Only <paramref name="Typed"/> and <paramref name="Price"/> then count.</param>
/// <param name="Price">The gauge that pays for it. Null for that of the character.</param>
public sealed record RollRequest(
    string RollId, IReadOnlyList<string> Picks, string? Limit, RollOptions Options, IReadOnlyList<int>? Typed, bool Again = false,
    string? Price = null);

/// <summary>Either the result, or the next real die to throw.</summary>
public sealed record RollAnswer(JournalEntry? Entry, NeededDie? Next);
