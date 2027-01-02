using System.Text.Json;
using System.Text.Json.Serialization;

namespace Viginti.Rules;

/// <summary>
/// The rules of a game, as far as the table needs them: what a character is made of, how the dice are read and what follows.
/// A pack is a JSON file written by hand. It holds settings and formulas, never code. See PACKS.md.
/// </summary>
/// <param name="Id">What the campaigns keep. Importing the same id again replaces the pack.</param>
/// <param name="Dice">The ways to throw dice, by id.</param>
/// <param name="Initiative">The roll, or the trait, that tells who acts first in a fight. Null for the roll called "initiative".</param>
/// <param name="Groups">The kinds of characters that a team sorts, such as mages and servants. Null for a simple list.</param>
/// <param name="Lists">What is written on the sheet in words, such as weapons. Null for nothing.</param>
/// <param name="Kinds">What a character may be, such as an elf, when it changes the numbers of the sheet.</param>
/// <param name="TeamGauges">Points that the whole team shares.</param>
/// <param name="Damage">What a blow does, by kind of damage.</param>
/// <param name="Rules">What changes some of the rolls.</param>
public sealed record SystemPack(
    int Format,
    string Id,
    int Version,
    LocalText Name,
    List<TraitGroup> Traits,
    List<Gauge> Gauges,
    Dictionary<string, DiceMethod> Dice,
    List<Roll> Rolls,
    List<CharacterGroup>? Groups = null,
    string? Initiative = null,
    List<EntryList>? Lists = null,
    KindChoice? Kinds = null,
    List<TeamGauge>? TeamGauges = null,
    List<DamageType>? Damage = null,
    List<RollRule>? Rules = null)
{
    /// <summary>To raise when an older application would misread the pack.</summary>
    public const int CurrentFormat = 4;

    /// <summary>Before this one, the rules were not formulas.</summary>
    public const int OldestFormat = 4;

    [JsonIgnore]
    public IEnumerable<Trait> AllTraits => Traits.SelectMany(group => group.Traits);

    /// <summary>Null when the sheet tells it, or when nothing does.</summary>
    [JsonIgnore]
    public Roll? InitiativeRoll => Rolls.Find(roll => roll.Id == (Initiative ?? "initiative"));

    /// <summary>Id of the trait, or null when the dice tell it.</summary>
    [JsonIgnore]
    public string? InitiativeTrait => AllTraits.FirstOrDefault(trait => trait.Id == Initiative)?.Id;
}

public sealed record CharacterGroup(string Id, LocalText Name);

/// <summary>One of these for each character. Without a choice, the first one.</summary>
public sealed record KindChoice(LocalText Name, List<Kind> Options);

/// <param name="Max">By trait id, when it is not that of the group.</param>
/// <param name="Start">By gauge id, when it is not that of the gauge.</param>
public sealed record Kind(string Id, LocalText Name, Dictionary<string, int>? Max = null, Dictionary<string, int>? Start = null);

/// <param name="StandsFor">Id of a gauge of points: these may be spent in their place.</param>
public sealed record TeamGauge(string Id, LocalText Name, string? StandsFor = null);

/// <summary>Either wounds, which depend on how hard the blow is, or what it always does.</summary>
/// <param name="Resists">What resists, added up.</param>
/// <param name="Wounds">From the lightest.</param>
/// <param name="Gives">By gauge id. The blow is called "blow", and what resists "resists".</param>
public sealed record DamageType(
    string Id, LocalText Name, Formula? Resists = null, List<DamageWound>? Wounds = null, Dictionary<string, Formula>? Gives = null);

/// <param name="Gauge">Boxes, of which one is ticked.</param>
/// <param name="Over">The damage must be more than what resists plus this.</param>
public sealed record DamageWound(string Gauge, int Over);

/// <summary>Applies to some rolls. Without any, it only tells its name on the sheet.</summary>
/// <param name="Name">What to tell the player.</param>
/// <param name="For">Ids of rolls, or of traits that they use, or of groups of traits.</param>
/// <param name="Except">Ids of rolls left out.</param>
/// <param name="When">Null for always.</param>
/// <param name="Add">What is added, by setting of the dice. Also to "difficulty" and to "base".</param>
/// <param name="Start">Where some choices start from, by choice id.</param>
/// <param name="Notes">What to tell next to the result, and what it gives.</param>
public sealed record RollRule(
    LocalText Name, List<string>? For = null, List<string>? Except = null, Formula? When = null,
    Dictionary<string, Formula>? Add = null, Dictionary<string, Formula>? Start = null, List<Note>? Notes = null);

/// <param name="When">Null for always.</param>
/// <param name="Gives">What it adds, by gauge id. Negative to take away.</param>
public sealed record Note(LocalText Name, Formula? When = null, Dictionary<string, Formula>? Gives = null);

/// <summary>A part of the sheet where the player adds as many lines as needed. Each has a name, and these fields.</summary>
public sealed record EntryList(string Id, LocalText Name, List<EntryField>? Fields = null);

/// <param name="Max">Of a number, or how many boxes.</param>
/// <param name="From">The groups where a trait is picked.</param>
/// <param name="Over">Fields of the line, added up: these boxes are ticked by any damage above. A field may be there twice.</param>
public sealed record EntryField(
    string Id, LocalText Name, EntryFieldType Type = EntryFieldType.Text, int? Max = null, List<string>? From = null, List<string>? Over = null);

[JsonConverter(typeof(JsonStringEnumConverter<EntryFieldType>))]
public enum EntryFieldType
{
    [JsonStringEnumMemberName("text")]
    Text,

    [JsonStringEnumMemberName("number")]
    Number,

    /// <summary>One of the traits of the sheet, or none.</summary>
    [JsonStringEnumMemberName("trait")]
    Trait,

    /// <summary>Boxes to tick, one after the other.</summary>
    [JsonStringEnumMemberName("boxes")]
    Boxes,
}

/// <summary>A line of a list: a weapon, a contact…</summary>
/// <param name="Id">Empty for a new one.</param>
/// <param name="Values">By field id. A trait is its id. A field left empty is not there.</param>
public sealed record SheetEntry(string Id, string Name, IReadOnlyDictionary<string, string> Values);

/// <summary>Lines of a list that matter to the rolls made with a trait.</summary>
/// <param name="Trait">The field that names this trait.</param>
/// <param name="Value">The field that holds the number, or null when there is none.</param>
/// <param name="Only">The field that tells, in words, when the line applies.</param>
public sealed record EntrySource(string List, string Trait, string? Value = null, string? Only = null);

public sealed record TraitGroup(string Id, LocalText Name, List<Trait> Traits, int Min = 0, int Max = 100, int Start = 0);

/// <param name="Start">Null for that of the group. With a formula, the trait follows the others, and what the player changes is added.</param>
public sealed record Trait(string Id, LocalText Name, Formula? Start = null)
{
    [JsonIgnore]
    public bool IsComputed => Start is { Number: null };
}

[JsonConverter(typeof(JsonStringEnumConverter<GaugeType>))]
public enum GaugeType
{
    /// <summary>A number that goes up and down.</summary>
    [JsonStringEnumMemberName("points")]
    Points,

    /// <summary>One state at a time, such as being tired.</summary>
    [JsonStringEnumMemberName("levels")]
    Levels,

    /// <summary>States that add up, each one counted.</summary>
    [JsonStringEnumMemberName("wounds")]
    Wounds,

    /// <summary>Boxes ticked one after the other.</summary>
    [JsonStringEnumMemberName("boxes")]
    Boxes,
}

/// <param name="Start">Of points and boxes.</param>
/// <param name="Max">Of points and boxes. Each character may have its own. Null for points without any.</param>
/// <param name="Penalty">What points or boxes add to "penalty", so usually negative.</param>
/// <param name="Fresh">What to tell when a box was just ticked, until the player says that it is over. Null when it does not matter.</param>
/// <param name="Limit">The most that a character may have as their own maximum.</param>
/// <param name="For">The trait without which this gauge is of no use, and hidden.</param>
/// <param name="Overflow">The gauge that receives what no longer fits.</param>
public sealed record Gauge(
    string Id, LocalText Name, GaugeType Type, Formula? Start = null, Formula? Max = null, Formula? Penalty = null, List<GaugeLevel>? Levels = null,
    LocalText? Fresh = null, int? Limit = null, string? For = null, string? Overflow = null)
{
    /// <summary>Whether the maximum follows the sheet. What the player changes is then added.</summary>
    [JsonIgnore]
    public bool IsComputed => Max is { Number: null };
}

/// <param name="Penalty">Added to "penalty", so usually negative.</param>
public sealed record GaugeLevel(LocalText Name, int Penalty = 0);

/// <summary>A way to throw dice, from what the player chooses to what the result is worth.</summary>
/// <param name="Throws">The dice, in the order in which they are thrown.</param>
/// <param name="Total">What to show in large.</param>
/// <param name="Outcomes">The first one that holds tells the result.</param>
/// <param name="Score">What the character brings. Null for the simple sum of what the roll adds.</param>
/// <param name="Difficulty">What the game master may ask for.</param>
/// <param name="Settings">Numbers that a roll may set, and that the rules may change, with their usual value.</param>
/// <param name="Choices">What the player decides before the throw.</param>
/// <param name="Values">What the dice are worth, by name. Each may use the others.</param>
/// <param name="Also">Each one that holds is added to the result.</param>
/// <param name="Notes">Each one that holds is told under the result.</param>
/// <param name="Expected">What was needed.</param>
/// <param name="Rethrow">How to throw all the dice again. Null when this is not allowed.</param>
public sealed record DiceMethod(
    LocalText Name,
    List<Throw> Throws,
    Formula Total,
    List<Outcome> Outcomes,
    ScoreField? Score = null,
    DifficultyField? Difficulty = null,
    Dictionary<string, Formula>? Settings = null,
    List<Choice>? Choices = null,
    Dictionary<string, Formula>? Values = null,
    List<Note>? Also = null,
    List<Note>? Notes = null,
    Note? Expected = null,
    Rethrow? Rethrow = null);

/// <param name="Value">The sum of what the roll adds is called "base".</param>
/// <param name="Usual">Proposed to the game master, who throws without any sheet.</param>
/// <param name="Signed">Whether it is a bonus, rather than a number of dice or a target.</param>
public sealed record ScoreField(
    LocalText Name, Formula Value, int Usual = 0, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Signed = false);

/// <param name="Start">Proposed to the game master.</param>
/// <param name="Levels">When it is chosen by name.</param>
/// <param name="Told">Whether the player must know it before the throw, to choose.</param>
public sealed record DifficultyField(
    LocalText Name, int Start = 0, List<DifficultyLevel>? Levels = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Told = false);

public sealed record DifficultyLevel(LocalText Name, int Value);

/// <param name="Die">How many faces. 100 is thrown with two ten-sided dice.</param>
/// <param name="Count">How many dice. Null for one.</param>
/// <param name="Name">What these dice are, for whoever throws real ones.</param>
/// <param name="Again">For which faces, called "face", another die is thrown and added.</param>
/// <param name="Doubles">That other die replaces the first one instead, and counts twice as much.</param>
/// <param name="Zero">For which faces the die counts for nothing, unless another one called for it.</param>
/// <param name="Tens">For a die of 100, how many tens dice are added. Each gives another result.</param>
/// <param name="Good">Which faces help, to show them.</param>
/// <param name="Bad">Which faces hurt, to show them.</param>
/// <param name="Accent">Whether these dice look different from the others.</param>
public sealed record Throw(
    string Id, int Die, Formula? Count = null, LocalText? Name = null, Formula? Again = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Doubles = false,
    Formula? Zero = null, Formula? Tens = null, Formula? Good = null, Formula? Bad = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Accent = false);

[JsonConverter(typeof(JsonStringEnumConverter<ChoiceType>))]
public enum ChoiceType
{
    /// <summary>1 when it is ticked, 0 otherwise.</summary>
    [JsonStringEnumMemberName("check")]
    Check,

    [JsonStringEnumMemberName("number")]
    Number,

    /// <summary>One of the options.</summary>
    [JsonStringEnumMemberName("pick")]
    Pick,
}

/// <param name="Options">The values to pick. For a number, those proposed above it.</param>
/// <param name="Usual">Rank of the option chosen at first, from zero. Null for the one that is worth <paramref name="Start"/>.</param>
/// <param name="From">Lines of the sheet that fit the roll. Those with a value can be ticked, and add it.</param>
/// <param name="PlayersOnly">Whether the game master does without it, when they throw without any sheet.</param>
public sealed record Choice(
    string Id, LocalText Name, ChoiceType Type, Formula? Start = null, Formula? Min = null, Formula? Max = null,
    List<ChoiceOption>? Options = null, int? Usual = null, EntrySource? From = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool PlayersOnly = false);

public sealed record ChoiceOption(LocalText Name, Formula Value);

/// <param name="When">Null for always.</param>
/// <param name="Total">Shown instead of the number.</param>
/// <param name="Gives">What it adds, by gauge id. Negative to take away.</param>
public sealed record Outcome(
    LocalText Name, Formula? When = null, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] RollTone Tone = RollTone.Neutral,
    LocalText? Total = null, Dictionary<string, Formula>? Gives = null);

/// <param name="With">The gauge of points that pays for it.</param>
/// <param name="Keep">The values of the first throw that stay.</param>
public sealed record Rethrow(string With, int Cost = 1, List<string>? Keep = null);

/// <param name="Dice">One of the ways to throw dice.</param>
/// <param name="Add">What makes the score: traits, gauges, or groups where the player picks one trait.</param>
/// <param name="Limit">The trait called "limit", or a group to pick it from.</param>
/// <param name="Set">The settings of the dice, by id, when they are not the usual ones.</param>
/// <param name="Gives">What it adds, by gauge id, of the character or of the team.</param>
public sealed record Roll(
    string Id, LocalText Name, string Dice, List<RollPart> Add, string? Limit = null,
    Dictionary<string, Formula>? Set = null, Dictionary<string, Formula>? Gives = null);

/// <summary>Written as one id, or as a list of groups to pick from.</summary>
[JsonConverter(typeof(RollPartConverter))]
public sealed record RollPart(List<string> From);

public sealed class RollPartConverter : JsonConverter<RollPart>
{
    public override RollPart Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String
            ? new RollPart([reader.GetString()!])
            : new RollPart(JsonSerializer.Deserialize<List<string>>(ref reader, options) ?? throw new JsonException());

    public override void Write(Utf8JsonWriter writer, RollPart value, JsonSerializerOptions options)
    {
        if (value.From is [string only])
            writer.WriteStringValue(only);
        else
            JsonSerializer.Serialize(writer, value.From, options);
    }
}
