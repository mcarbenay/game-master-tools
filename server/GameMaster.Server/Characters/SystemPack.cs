using System.Text.Json;
using System.Text.Json.Serialization;

namespace GameMaster.Server.Characters;

/// <summary>
/// The rules of a game, as far as the table needs them: what a character is made of, and how the dice are read.
/// Written in a pack, which the workshop checks and puts in the campaign. Same shape as there.
/// </summary>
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
    public IEnumerable<Trait> AllTraits => Traits.SelectMany(group => group.Traits);

    /// <summary>Null when the sheet tells it, or when nothing does.</summary>
    [JsonIgnore]
    public Roll? InitiativeRoll => Rolls.Find(roll => roll.Id == (Initiative ?? "initiative"));

    /// <summary>Id of the trait, or null when the dice tell it.</summary>
    [JsonIgnore]
    public string? InitiativeTrait => AllTraits.FirstOrDefault(trait => trait.Id == Initiative)?.Id;
}

/// <summary>Written as a text, or as one text by language: <c>{ "fr": "Force", "en": "Strength" }</c>.</summary>
[JsonConverter(typeof(LocalTextConverter))]
public sealed record LocalText(string Fr, string En)
{
    /// <summary>In the language of the table.</summary>
    public override string ToString() => Texts.Language == Texts.English ? En : Fr;
}

public sealed record CharacterGroup(string Id, LocalText Name);

/// <summary>One of these for each character. Without a choice, the first one.</summary>
public sealed record KindChoice(LocalText Name, List<Kind> Options);

/// <param name="Max">By trait id, when it is not that of the group.</param>
/// <param name="Start">By gauge id, when it is not that of the gauge.</param>
public sealed record Kind(string Id, LocalText Name, Dictionary<string, int>? Max = null, Dictionary<string, int>? Start = null);

/// <param name="StandsFor">Id of a gauge of points: these may be spent in their place.</param>
public sealed record TeamGauge(string Id, LocalText Name, string? StandsFor = null);

/// <param name="Add">The traits that resist.</param>
/// <param name="Wounds">From the lightest.</param>
public sealed record DamageType(string Id, LocalText Name, List<string> Add, List<DamageWound> Wounds);

/// <param name="Gauge">Boxes. Once they are all ticked, the next wound takes over.</param>
/// <param name="Over">The damage must be more than what resists plus this.</param>
public sealed record DamageWound(string Gauge, int Over);

/// <summary>Applies to some rolls. Without any, it only tells its name on the sheet.</summary>
/// <param name="Name">What to tell the player.</param>
/// <param name="For">Ids of rolls, or of traits that they use.</param>
/// <param name="Except">Ids of rolls left out.</param>
/// <param name="When">Null for always.</param>
/// <param name="Hits">Added to those of the roll, so usually negative.</param>
/// <param name="Advantage">-1 to offer the disadvantage at first, 1 for the advantage.</param>
/// <param name="MinRisk">The gauge that tells how many risk dice must be taken at least.</param>
/// <param name="Harder">The gauge that is added to the hits needed.</param>
/// <param name="Complications">What each complication brings besides its usual effect.</param>
public sealed record RollRule(
    LocalText Name, List<string>? For = null, List<string>? Except = null, RuleCondition? When = null,
    int Hits = 0,
    int Advantage = 0,
    string? MinRisk = null, string? Harder = null, List<Complication>? Complications = null);

public sealed record RuleCondition(string Trait, int AtMost);

/// <summary>A part of the sheet where the player adds as many lines as needed. Each has a name, and these fields.</summary>
public sealed record EntryList(string Id, LocalText Name, List<EntryField>? Fields = null);

/// <param name="Max">Of a number, or how many boxes.</param>
/// <param name="From">The groups where a trait is picked.</param>
/// <param name="Over">Fields of the line, added up: these boxes are ticked by any damage above. A field may be there twice.</param>
public sealed record EntryField(string Id, LocalText Name, EntryFieldType Type = EntryFieldType.Text, int? Max = null, List<string>? From = null,
    List<string>? Over = null);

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

/// <summary>Lines of a list that matter to the rolls made with a trait.</summary>
/// <param name="Trait">The field that names this trait.</param>
/// <param name="Value">The field that holds the number, or null when there is none.</param>
/// <param name="Only">The field that tells, in words, when the line applies.</param>
public sealed record EntrySource(string List, string Trait, string? Value = null, string? Only = null);

public sealed record TraitGroup(string Id, LocalText Name, List<Trait> Traits, int Min = 0, int Max = 100, int Start = 0);

/// <param name="Start">Null for that of the group.</param>
public sealed record Trait(string Id, LocalText Name, int? Start = null);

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

/// <param name="Max">Of points and boxes. Each character may have its own. Null for points without any.</param>
/// <param name="PenaltyEvery">One less to every roll each time that many boxes are ticked.</param>
/// <param name="Hinders">A ticked box puts the rolls at a disadvantage, until the player says otherwise.</param>
/// <param name="HindersAtFirst">The same, but only until the player says that it is over.</param>
/// <param name="Limit">The most that a character may have as their own maximum.</param>
/// <param name="For">The trait without which this gauge is of no use, and hidden.</param>
public sealed record Gauge(
    string Id, LocalText Name, GaugeType Type, int Start = 0, int? Max = null, int? PenaltyEvery = null, List<GaugeLevel>? Levels = null,
    bool Hinders = false,
    bool HindersAtFirst = false, int? Limit = null, string? For = null);

/// <param name="Penalty">Added to the rolls, so usually negative.</param>
public sealed record GaugeLevel(LocalText Name, int Penalty = 0);

[JsonConverter(typeof(JsonStringEnumConverter<ReadingMethod>))]
public enum ReadingMethod
{
    /// <summary>Dice plus a bonus, against a difficulty.</summary>
    [JsonStringEnumMemberName("sum")]
    Sum,

    /// <summary>At most the score of the character.</summary>
    [JsonStringEnumMemberName("under")]
    Under,

    /// <summary>As many dice as the score, of which some are hits.</summary>
    [JsonStringEnumMemberName("pool")]
    Pool,
}

/// <param name="Count">How many dice are added up.</param>
/// <param name="DoubleOn">This face is thrown again, and the result doubled.</param>
/// <param name="BotchOn">This face counts for nothing and calls for botch dice, where it is a disaster.</param>
/// <param name="Levels">Degrees of success, from the easiest.</param>
/// <param name="Critical">At most this is always the best success.</param>
/// <param name="BonusDice">How many bonus or penalty dice may be added to a percentile die.</param>
/// <param name="HitOn">This face or more is a hit.</param>
/// <param name="GlitchOn">More than half of the dice on this face is a glitch.</param>
/// <param name="ExplodeOn">When the player goes all out, this face is thrown again and the limit does not count.</param>
/// <param name="Advantage">How much easier a hit is with an advantage, and harder with a disadvantage. 0 when the game has neither.</param>
/// <param name="Risk">Null when the game has no risk dice.</param>
/// <param name="RerollWith">The gauge that loses a point to throw all the dice again. Null when this is not allowed.</param>
public sealed record DiceMethod(
    LocalText Name,
    ReadingMethod Method,
    int Die,
    int Count = 1,
    int? DoubleOn = null,
    int? BotchOn = null,
    List<SuccessLevel>? Levels = null,
    int? Critical = null,
    List<Fumble>? Fumble = null,
    int BonusDice = 0,
    int? HitOn = null,
    int? GlitchOn = null,
    int? ExplodeOn = null,
    int Advantage = 0,
    RiskDice? Risk = null,
    string? RerollWith = null);

/// <summary>Some dice of a pool that the player may swap for others, which bring more hits, and trouble.</summary>
/// <param name="Hits">How many hits one of them is worth.</param>
/// <param name="ComplicationOn">This face brings a complication.</param>
/// <param name="MaxReduction">How many complications a character may ignore at most.</param>
/// <param name="Levels">How many dice to take, from the most careful.</param>
/// <param name="Start">Rank of the usual level.</param>
/// <param name="ReductionFrom">Lines of the sheet that reduce the risk, offered with the rolls that they fit.</param>
/// <param name="Complications">What happens with one, two… From the last one on, it no longer gets worse.</param>
public sealed record RiskDice(
    int ComplicationOn, List<Complication> Complications, List<RiskLevel> Levels, int Hits = 2, int MaxReduction = 0, int Start = 0,
    EntrySource? ReductionFrom = null);

/// <param name="Dice">How many dice, for each reduction of the risk, from none. Past the end, all of them.</param>
public sealed record RiskLevel(LocalText Name, List<int> Dice);

/// <param name="Fails">The roll fails, whatever the hits.</param>
/// <param name="Gives">What it adds, by gauge id. A wound that no longer fits ticks the next one.</param>
public sealed record Complication(LocalText Name, bool Fails = false, Dictionary<string, int>? Gives = null);

/// <param name="Divide">What the score is divided by.</param>
public sealed record SuccessLevel(LocalText Name, int Divide);

/// <param name="Below">Only when the score is below this. Null for always.</param>
public sealed record Fumble(int From, int? Below = null);

/// <param name="Dice">One of the ways to throw dice.</param>
/// <param name="Add">What makes the score: traits, gauges, or groups where the player picks one trait.</param>
/// <param name="Limit">The most hits that count: a trait, or a group to pick from.</param>
/// <param name="Divide">What the total is divided by.</param>
/// <param name="Bonus">A bonus that the player claims or not. It replaces the free one.</param>
/// <param name="Gives">The gauge of the team that receives the hits.</param>
public sealed record Roll(
    string Id, LocalText Name, string Dice, List<RollPart> Add, string? Limit = null, int Divide = 1, RollBonus? Bonus = null,
    string? Gives = null);

/// <param name="From">Lines of the sheet that remind the player of this bonus.</param>
public sealed record RollBonus(LocalText Name, int Value, EntrySource? From = null);

/// <summary>Written as one id, or as a list of groups to pick from.</summary>
[JsonConverter(typeof(RollPartConverter))]
public sealed record RollPart(List<string> From);

public sealed class LocalTextConverter : JsonConverter<LocalText>
{
    public override LocalText Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
            return new LocalText(reader.GetString()!, reader.GetString()!);
        Dictionary<string, string>? texts = JsonSerializer.Deserialize<Dictionary<string, string>>(ref reader, options);
        string? french = texts?.GetValueOrDefault("fr");
        string? english = texts?.GetValueOrDefault("en");
        return new LocalText(french ?? english ?? throw new JsonException(), english ?? french!);
    }

    public override void Write(Utf8JsonWriter writer, LocalText value, JsonSerializerOptions options)
    {
        if (value.Fr == value.En)
        {
            writer.WriteStringValue(value.Fr);
            return;
        }
        writer.WriteStartObject();
        writer.WriteString("fr", value.Fr);
        writer.WriteString("en", value.En);
        writer.WriteEndObject();
    }
}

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
