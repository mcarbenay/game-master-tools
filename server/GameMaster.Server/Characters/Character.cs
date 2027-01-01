namespace GameMaster.Server.Characters;

/// <summary>What a player wrote on their sheet. Only what differs from the pack is kept.</summary>
public sealed class Character
{
    public string Name { get; set; } = "";

    /// <summary>By trait id.</summary>
    public Dictionary<string, int> Traits { get; set; } = [];

    /// <summary>By gauge id.</summary>
    public Dictionary<string, GaugeState> Gauges { get; set; } = [];
}

/// <param name="Value">The points, the rank of the level, or the boxes ticked.</param>
/// <param name="Max">Null for that of the pack.</param>
/// <param name="Counts">How many wounds of each level.</param>
public sealed record GaugeState(int Value, int? Max = null, IReadOnlyList<int>? Counts = null);

/// <summary>A sheet with every value filled in, for its player and for the game master.</summary>
/// <param name="Penalty">What the gauges take away from the rolls.</param>
/// <param name="Ask">The roll the game master waits for, or null.</param>
public sealed record CharacterSheet(
    string PersonId, string Player, string Name,
    IReadOnlyDictionary<string, int> Traits, IReadOnlyDictionary<string, GaugeState> Gauges, int Penalty, AskedRoll? Ask);

/// <summary>Without the difficulty, which only the game master knows.</summary>
public sealed record AskedRoll(string RollId, string Name);

/// <param name="System">Address of the pack, different for each version, or null when the campaign has none.</param>
public sealed record SheetState(string? System, CharacterSheet? Sheet);

/// <summary>For the game master alone.</summary>
/// <param name="Journal">The last rolls, the latest first, secret ones included.</param>
public sealed record CharactersState(string? System, IReadOnlyList<CharacterSheet> Sheets, IReadOnlyList<JournalEntry> Journal);

/// <param name="Secret">Made by the game master, for nobody else.</param>
public sealed record JournalEntry(string Id, string Who, string Roll, Reading Reading, bool Secret);

/// <summary>What everyone may see of a roll.</summary>
public sealed record PublicRoll(string Id, string Who, string Roll, string Total, string Verdict, RollTone Tone);

/// <param name="Picks">One trait for each part of the roll, in order.</param>
/// <param name="Limit">The trait that limits the hits, when the roll leaves the choice.</param>
/// <param name="Typed">What was read on real dice so far, or null for the dice of the application.</param>
public sealed record RollRequest(string RollId, IReadOnlyList<string> Picks, string? Limit, RollOptions Options, IReadOnlyList<int>? Typed);

/// <summary>Either the result, or the next real die to throw.</summary>
public sealed record RollAnswer(JournalEntry? Entry, NeededDie? Next);
