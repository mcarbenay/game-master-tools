using System.Collections;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Viginti.Rules;

/// <summary>A pack that cannot be used, with the reason and the place to show to whoever wrote it.</summary>
public sealed class PackException(string reason) : Exception(reason);

/// <summary>Reads and checks the packs, strictly: a spelling mistake must not pass for a missing rule.</summary>
public static partial class PackFile
{
    public const int MaxLength = 1_000_000;
    private const int MaxName = 200;
    private const int MaxPoints = 10_000;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonSerializerOptions Indented = new(Options) { WriteIndented = true };

    public static SystemPack Read(string json)
    {
        SystemPack pack;
        try
        {
            using JsonDocument document = JsonDocument.Parse(
                json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (document.RootElement is { ValueKind: JsonValueKind.Object } root
                && root.TryGetProperty("format", out JsonElement format)
                && format.ValueKind == JsonValueKind.Number)
                CheckFormat(format.GetDouble());
            pack = JsonSerializer.Deserialize<SystemPack>(json, Options) ?? throw new PackException(Texts.Say($"Ce fichier est vide."));
        }
        catch (JsonException error)
        {
            long line = (error.LineNumber ?? 0) + 1;
            throw new PackException(string.IsNullOrEmpty(error.Path) || error.Path == "$"
                ? Texts.Say($"Ligne {line} : le fichier est mal écrit, ou il manque quelque chose. {error.Message}")
                : Texts.Say($"Ligne {line}, « {error.Path[2..]} » : cette valeur est inconnue ou mal écrite."));
        }
        Check(pack);
        return pack;
    }

    /// <summary>Reads the pack of a campaign. Null when it was written before the rules were formulas.</summary>
    public static SystemPack? ReadFrom(JsonElement pack)
    {
        if (pack.ValueKind == JsonValueKind.Object && pack.TryGetProperty("format", out JsonElement format)
            && format.ValueKind == JsonValueKind.Number && format.GetDouble() < SystemPack.OldestFormat)
            return null;
        return pack.ValueKind == JsonValueKind.Null ? null : Read(pack.GetRawText());
    }

    private static void CheckFormat(double format)
    {
        if (format > SystemPack.CurrentFormat)
            throw new PackException(Texts.Say($"Ce pack vient d’une version plus récente de Viginti. Fais la mise à jour, puis réessaie."));
        if (format < SystemPack.OldestFormat)
            throw new PackException(Texts.Say($"Ce pack est écrit dans un ancien format. Le guide des packs explique le nouveau."));
    }

    public static string Write(SystemPack pack) => JsonSerializer.Serialize(pack, Options);

    /// <summary>On several lines, to be read and changed.</summary>
    public static string WriteForPeople(SystemPack pack) => JsonSerializer.Serialize(pack, Indented);

    /// <summary>Throws a <see cref="PackException"/> that names the first mistake.</summary>
    public static void Check(SystemPack pack)
    {
        Require(IsWhole(pack), pack.Id, Texts.Say($"une liste contient un élément vide"));
        Require(pack.Format is >= SystemPack.OldestFormat and <= SystemPack.CurrentFormat, "format", OutOfRange());
        Require(pack.Version >= 1, "version", OutOfRange());
        CheckId(pack.Id, "id");
        CheckName(pack.Name, "name");
        Require(pack.Traits.Count <= 50 && pack.Gauges.Count <= 50 && pack.Rolls.Count <= 200 && pack.Dice.Count <= 50, pack.Id, Texts.Say($"la liste est trop longue"));

        // A roll and a formula name them all the same way.
        HashSet<string> ids = [];
        foreach ((TraitGroup group, int index) in pack.Traits.Select((group, index) => (group, index)))
        {
            string place = $"traits[{index}]";
            CheckNew(ids, group.Id, $"{place}.id");
            CheckName(group.Name, $"{place}.name");
            Require(group.Min is >= -MaxPoints and <= MaxPoints && group.Max is >= -MaxPoints and <= MaxPoints && group.Min <= group.Max, $"{place}.max", OutOfRange());
            Require(group.Start >= group.Min && group.Start <= group.Max, $"{place}.start", OutOfRange());
            Require(group.Traits.Count is > 0 and <= 500, $"{place}.traits", OutOfRange());
            foreach ((Trait trait, int rank) in group.Traits.Select((trait, rank) => (trait, rank)))
            {
                CheckNew(ids, trait.Id, $"{place}.traits[{rank}].id");
                CheckName(trait.Name, $"{place}.traits[{rank}].name");
                Require(trait.Start?.Number is not { } start || (start >= group.Min && start <= group.Max), $"{place}.traits[{rank}].start", OutOfRange());
            }
        }
        foreach ((Gauge gauge, int index) in pack.Gauges.Select((gauge, index) => (gauge, index)))
            CheckGauge(gauge, $"gauges[{index}]", ids);
        CheckLists(pack, ids);
        CheckTeamGauges(pack, ids);
        CheckKinds(pack);

        PackNames sheet = new(pack, null);
        foreach ((TraitGroup group, int index) in pack.Traits.Select((group, index) => (group, index)))
        {
            for (int rank = 0; rank < group.Traits.Count; rank++)
                sheet.Check(group.Traits[rank].Start, $"traits[{index}].traits[{rank}].start");
        }
        for (int index = 0; index < pack.Gauges.Count; index++)
        {
            sheet.Check(pack.Gauges[index].Start, $"gauges[{index}].start");
            sheet.Check(pack.Gauges[index].Max, $"gauges[{index}].max");
            sheet.Check(pack.Gauges[index].Penalty, $"gauges[{index}].penalty");
        }
        sheet.Check(Names.Penalty, "gauges");
        CheckDamage(pack, sheet);

        Dictionary<string, PackNames> dice = [];
        foreach ((string id, DiceMethod method) in pack.Dice)
        {
            CheckId(id, $"dice.{id}");
            dice[id] = CheckDice(pack, method, $"dice.{id}", ids);
        }

        Require(pack.Groups is null or { Count: > 0 and <= 20 }, "groups", OutOfRange());
        HashSet<string> groups = [];
        foreach ((CharacterGroup group, int index) in (pack.Groups ?? []).Select((group, index) => (group, index)))
        {
            CheckNew(groups, group.Id, $"groups[{index}].id");
            CheckName(group.Name, $"groups[{index}].name");
        }

        HashSet<string> rolls = [];
        foreach ((Roll roll, int index) in pack.Rolls.Select((roll, index) => (roll, index)))
            CheckRoll(pack, roll, $"rolls[{index}]", ids, rolls, dice);
        if (pack.Initiative is { } initiative)
            Require(rolls.Contains(initiative) || HasTrait(pack, initiative), "initiative", Unknown(initiative));
        CheckRules(pack, rolls, sheet, dice);
    }

    /// <summary>A list written by hand may hold nothing where something is needed.</summary>
    private static bool IsWhole(object value) => value switch
    {
        string or Formula or LocalText => true,
        IDictionary all => all.Values.Cast<object?>().All(one => one is not null && IsWhole(one)),
        IEnumerable all => all.Cast<object?>().All(one => one is not null && IsWhole(one)),
        _ when value.GetType().IsPrimitive || value.GetType().IsEnum => true,
        _ => value.GetType().GetProperties().Where(property => property.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition != JsonIgnoreCondition.Always)
            .Select(property => property.GetValue(value)).All(one => one is null || IsWhole(one)),
    };

    private static void CheckRoll(
        SystemPack pack, Roll roll, string place, HashSet<string> ids, HashSet<string> rolls, Dictionary<string, PackNames> dice)
    {
        CheckNew(rolls, roll.Id, $"{place}.id");
        CheckName(roll.Name, $"{place}.name");
        Require(dice.ContainsKey(roll.Dice), $"{place}.dice", Unknown(roll.Dice));
        Require(roll.Add.Count <= 10, $"{place}.add", OutOfRange());
        for (int rank = 0; rank < roll.Add.Count; rank++)
        {
            List<string> from = roll.Add[rank].From;
            Require(from.Count > 0, $"{place}.add[{rank}]", OutOfRange());
            foreach (string id in from)
            {
                Require(ids.Contains(id) && pack.TeamGauges?.Exists(gauge => gauge.Id == id) != true && pack.Lists?.Exists(list => list.Id == id) != true,
                    $"{place}.add[{rank}]", Unknown(id));
                Require(from.Count == 1 || pack.Traits.Any(group => group.Id == id), $"{place}.add[{rank}]", Texts.Say($"« {id} » n’est pas un groupe"));
            }
        }
        if (roll.Limit is { } limit)
            Require(pack.Traits.Any(group => group.Id == limit) || HasTrait(pack, limit), $"{place}.limit", Unknown(limit));
        foreach ((string id, Formula value) in roll.Set ?? [])
        {
            Require(pack.Dice[roll.Dice].Settings?.ContainsKey(id) == true, $"{place}.set", Unknown(id));
            // The settings come first: everything else may depend on them.
            new PackNames(pack, null).Check(value, $"{place}.set.{id}");
        }
        CheckGives(pack, roll.Gives, dice[roll.Dice], $"{place}.gives");
    }

    private static void CheckGives(SystemPack pack, Dictionary<string, Formula>? gives, PackNames names, string place, params string[] more)
    {
        foreach ((string id, Formula count) in gives ?? [])
        {
            Require(pack.Gauges.Exists(gauge => gauge.Id == id && gauge.Type is GaugeType.Points or GaugeType.Boxes)
                || pack.TeamGauges?.Exists(gauge => gauge.Id == id) == true, place, Unknown(id));
            names.Check(count, $"{place}.{id}", null, more);
        }
    }

    private static void CheckNote(SystemPack pack, Note note, PackNames names, string place)
    {
        CheckText(note.Name, names, $"{place}.name");
        names.Check(note.When, $"{place}.when");
        CheckGives(pack, note.Gives, names, $"{place}.gives");
    }

    private static void CheckText(LocalText text, PackNames names, string place, IReadOnlyCollection<string>? thrown = null)
    {
        CheckName(text, place);
        foreach (Formula formula in text.Formulas)
            names.Check(formula, place, thrown);
    }

    /// <summary>Everything that reads the dice of a method.</summary>
    public static IEnumerable<Formula> FormulasOf(DiceMethod dice) => (dice.Values ?? []).Values.Append(dice.Total)
        .Concat(dice.Outcomes.SelectMany(one => new[] { one.When }.OfType<Formula>()
            .Concat(one.Name.Formulas).Concat(one.Total?.Formulas ?? []).Concat((one.Gives ?? []).Values)))
        .Concat((dice.Also ?? []).Concat(dice.Notes ?? []).Concat(new[] { dice.Expected }.OfType<Note>()).SelectMany(FormulasOf))
        .Concat(dice.Throws.SelectMany(one => new[] { one.Count, one.Tens, one.Again, one.Zero, one.Good, one.Bad }).OfType<Formula>());

    public static IEnumerable<Formula> FormulasOf(Note note) =>
        new[] { note.When }.OfType<Formula>().Concat(note.Name.Formulas).Concat((note.Gives ?? []).Values);

    private static void CheckKinds(SystemPack pack)
    {
        if (pack.Kinds is not { } kinds)
            return;
        CheckName(kinds.Name, "kinds.name");
        Require(kinds.Options.Count is > 0 and <= 100, "kinds.options", OutOfRange());
        HashSet<string> ids = [];
        foreach ((Kind kind, int index) in kinds.Options.Select((kind, index) => (kind, index)))
        {
            string place = $"kinds.options[{index}]";
            CheckNew(ids, kind.Id, $"{place}.id");
            CheckName(kind.Name, $"{place}.name");
            foreach ((string id, int max) in kind.Max ?? [])
            {
                TraitGroup? group = pack.Traits.Find(group => group.Traits.Any(trait => trait.Id == id));
                Require(group is not null, $"{place}.max", Unknown(id));
                Require(max >= group!.Min && max <= MaxPoints, $"{place}.max", OutOfRange());
            }
            foreach ((string id, int start) in kind.Start ?? [])
            {
                Gauge? gauge = pack.Gauges.Find(gauge => gauge.Id == id && gauge.Type is GaugeType.Points or GaugeType.Boxes);
                Require(gauge is not null, $"{place}.start", Unknown(id));
                Require(start >= 0 && start <= (gauge!.Max is null ? MaxPoints : gauge.Max.Number ?? MaxPoints), $"{place}.start", OutOfRange());
            }
        }
    }

    private static void CheckTeamGauges(SystemPack pack, HashSet<string> ids)
    {
        Require(pack.TeamGauges is null or { Count: > 0 and <= 20 }, "teamGauges", OutOfRange());
        foreach ((TeamGauge gauge, int index) in (pack.TeamGauges ?? []).Select((gauge, index) => (gauge, index)))
        {
            CheckNew(ids, gauge.Id, $"teamGauges[{index}].id");
            CheckName(gauge.Name, $"teamGauges[{index}].name");
            if (gauge.StandsFor is { } other)
                Require(pack.Gauges.Exists(one => one.Id == other && one.Type == GaugeType.Points), $"teamGauges[{index}].standsFor", Unknown(other));
        }
    }

    private static void CheckDamage(SystemPack pack, PackNames sheet)
    {
        Require(pack.Damage is null or { Count: > 0 and <= 20 }, "damage", OutOfRange());
        HashSet<string> ids = [];
        foreach ((DamageType damage, int index) in (pack.Damage ?? []).Select((damage, index) => (damage, index)))
        {
            string place = $"damage[{index}]";
            CheckNew(ids, damage.Id, $"{place}.id");
            CheckName(damage.Name, $"{place}.name");
            sheet.Check(damage.Resists, $"{place}.resists");
            Require(damage.Wounds is null or { Count: > 0 and <= 20 }, $"{place}.wounds", OutOfRange());
            Require(damage.Wounds is null != damage.Gives is null, place, Texts.Say($"demande « wounds » ou « gives », et pas les deux"));
            for (int rank = 0; rank < damage.Wounds?.Count; rank++)
            {
                (string gauge, int over) = damage.Wounds[rank];
                Require(pack.Gauges.Exists(one => one.Id == gauge && one.Type == GaugeType.Boxes), $"{place}.wounds[{rank}].gauge", Unknown(gauge));
                Require(over is >= 0 and <= MaxPoints && (rank == 0 || over > damage.Wounds[rank - 1].Over), $"{place}.wounds[{rank}].over", OutOfRange());
            }
            if (damage.Gives?.Keys.FirstOrDefault(id => !pack.Gauges.Exists(gauge => gauge.Id == id)) is { } missing)
                Require(false, $"{place}.gives", Unknown(missing));
            CheckGives(pack, damage.Gives, sheet, $"{place}.gives", Names.Blow, Names.Resists);
        }
    }

    private static void CheckRules(SystemPack pack, HashSet<string> rolls, PackNames sheet, Dictionary<string, PackNames> dice)
    {
        Require(pack.Rules is null or { Count: > 0 and <= 100 }, "rules", OutOfRange());
        foreach ((RollRule rule, int index) in (pack.Rules ?? []).Select((rule, index) => (rule, index)))
        {
            string place = $"rules[{index}]";
            CheckText(rule.Name, sheet, $"{place}.name");
            Require(rule.For is null or { Count: > 0 and <= 100 }, $"{place}.for", OutOfRange());
            foreach (string id in rule.For ?? [])
                Require(rolls.Contains(id) || HasTrait(pack, id) || pack.Traits.Exists(group => group.Id == id), $"{place}.for", Unknown(id));
            foreach (string id in rule.Except ?? [])
                Require(rolls.Contains(id), $"{place}.except", Unknown(id));
            sheet.Check(rule.When, $"{place}.when");
            foreach ((string id, Formula value) in rule.Add ?? [])
                sheet.Check(value, $"{place}.add.{id}");
            foreach ((string id, Formula value) in rule.Start ?? [])
                sheet.Check(value, $"{place}.start.{id}");

            // It must make sense for the dice of every roll that it may change.
            foreach (string method in pack.Rolls.Where(roll => MayConcern(pack, rule, roll)).Select(roll => roll.Dice).Distinct())
            {
                DiceMethod changed = pack.Dice[method];
                foreach (string id in (rule.Add ?? []).Keys)
                    Require(id is Names.Base or Names.Difficulty || changed.Settings?.ContainsKey(id) == true, $"{place}.add", Unknown(id));
                foreach (string id in (rule.Start ?? []).Keys)
                    Require(changed.Choices?.Exists(choice => choice.Id == id) == true, $"{place}.start", Unknown(id));
                foreach ((Note note, int rank) in (rule.Notes ?? []).Select((note, rank) => (note, rank)))
                    CheckNote(pack, note, dice[method], $"{place}.notes[{rank}]");
            }
        }
    }

    private static bool MayConcern(SystemPack pack, RollRule rule, Roll roll) => rule.For is { } wanted && rule.Except?.Contains(roll.Id) != true
        && (wanted.Contains(roll.Id) || roll.Add.SelectMany(part => part.From).Any(from =>
            wanted.Contains(from)
            || pack.Traits.Any(group => (group.Id == from && group.Traits.Exists(trait => wanted.Contains(trait.Id)))
                || (wanted.Contains(group.Id) && group.Traits.Exists(trait => trait.Id == from)))));

    private static bool HasTrait(SystemPack pack, string id) => pack.Traits.Any(group => group.Traits.Any(trait => trait.Id == id));

    private static void CheckLists(SystemPack pack, HashSet<string> ids)
    {
        Require(pack.Lists is null or { Count: > 0 and <= 20 }, "lists", OutOfRange());
        foreach ((EntryList list, int index) in (pack.Lists ?? []).Select((list, index) => (list, index)))
        {
            string place = $"lists[{index}]";
            CheckNew(ids, list.Id, $"{place}.id");
            CheckName(list.Name, $"{place}.name");
            Require(list.Fields is null or { Count: <= 10 }, $"{place}.fields", OutOfRange());
            HashSet<string> fields = [];
            foreach ((EntryField field, int rank) in (list.Fields ?? []).Select((field, rank) => (field, rank)))
            {
                CheckNew(fields, field.Id, $"{place}.fields[{rank}].id");
                CheckName(field.Name, $"{place}.fields[{rank}].name");
                Require(field.Max is null || (field.Type is EntryFieldType.Number && field.Max is >= 1 and <= MaxPoints) || (field.Type is EntryFieldType.Boxes && field.Max is >= 1 and <= 20), $"{place}.fields[{rank}].max", OutOfRange());
                Require(field.Type == EntryFieldType.Trait ? field.From is { Count: > 0 } : field.From is null, $"{place}.fields[{rank}].from", OutOfRange());
                Require(field.Type != EntryFieldType.Boxes || field.Max is not null, $"{place}.fields[{rank}].max", OutOfRange());
                Require(field.Over is null || (field.Type == EntryFieldType.Boxes && field.Over.Count is > 0 and <= 20), $"{place}.fields[{rank}].over", OutOfRange());
                foreach (string over in field.Over ?? [])
                    Require(list.Fields!.Exists(one => one.Id == over && one.Type == EntryFieldType.Number), $"{place}.fields[{rank}].over", Unknown(over));
                foreach (string from in field.From ?? [])
                    Require(pack.Traits.Any(group => group.Id == from), $"{place}.fields[{rank}].from", Unknown(from));
            }
        }
    }

    private static void CheckSource(SystemPack pack, EntrySource source, string place)
    {
        EntryList? list = pack.Lists?.Find(list => list.Id == source.List);
        Require(list is not null, $"{place}.list", Unknown(source.List));
        Require(list!.Fields?.Exists(field => field.Id == source.Trait && field.Type == EntryFieldType.Trait) == true, $"{place}.trait", Unknown(source.Trait));
        if (source.Value is { } value)
            Require(list.Fields!.Exists(field => field.Id == value && field.Type == EntryFieldType.Number), $"{place}.value", Unknown(value));
        if (source.Only is { } only)
            Require(list.Fields!.Exists(field => field.Id == only && field.Type == EntryFieldType.Text), $"{place}.only", Unknown(only));
    }

    private static void CheckGauge(Gauge gauge, string place, HashSet<string> ids)
    {
        CheckNew(ids, gauge.Id, $"{place}.id");
        CheckName(gauge.Name, $"{place}.name");
        Require(gauge.Fresh is null || gauge.Type == GaugeType.Boxes, $"{place}.fresh", Texts.Say($"ne va qu’avec des cases"));
        if (gauge.Fresh is { } fresh)
            CheckName(fresh, $"{place}.fresh");
        Require(gauge.For is null || ids.Contains(gauge.For), $"{place}.for", Unknown(gauge.For ?? ""));
        if (gauge.Type is GaugeType.Points or GaugeType.Boxes)
        {
            Require(gauge.Max is null ? gauge.Type == GaugeType.Points : gauge.Max.Number is null or (>= 1 and <= MaxPoints), $"{place}.max", OutOfRange());
            Require(gauge.Start?.Number is not { } start || (start >= 0 && start <= (gauge.Max?.Number ?? MaxPoints)), $"{place}.start", OutOfRange());
            Require(gauge.Limit is null || (gauge.Limit >= (gauge.Max?.Number ?? 1) && gauge.Limit <= MaxPoints), $"{place}.limit", OutOfRange());
            return;
        }
        Require(gauge.Levels is { Count: > 0 and <= 20 }, $"{place}.levels", OutOfRange());
        foreach ((GaugeLevel level, int rank) in gauge.Levels!.Select((level, rank) => (level, rank)))
            CheckName(level.Name, $"{place}.levels[{rank}].name");
    }

    private static PackNames CheckDice(SystemPack pack, DiceMethod dice, string place, HashSet<string> sheetIds)
    {
        CheckName(dice.Name, $"{place}.name");
        HashSet<string> ids = [.. sheetIds];
        Require(dice.Throws.Count is > 0 and <= 20, $"{place}.throws", OutOfRange());
        foreach ((Throw one, int rank) in dice.Throws.Select((one, rank) => (one, rank)))
            CheckNew(ids, one.Id, $"{place}.throws[{rank}].id");
        foreach (string id in (dice.Settings ?? []).Keys)
            CheckNew(ids, id, $"{place}.settings.{id}");
        foreach ((Choice choice, int rank) in (dice.Choices ?? []).Select((choice, rank) => (choice, rank)))
            CheckNew(ids, choice.Id, $"{place}.choices[{rank}].id");
        foreach (string id in (dice.Values ?? []).Keys)
            CheckNew(ids, id, $"{place}.values.{id}");

        PackNames names = new(pack, dice);
        string[] none = [];
        foreach ((string id, Formula value) in dice.Settings ?? [])
            new PackNames(pack, null).Check(value, $"{place}.settings.{id}");
        if (dice.Score is { } score)
        {
            CheckName(score.Name, $"{place}.score.name");
            names.Check(score.Value, $"{place}.score.value", none);
        }
        if (dice.Difficulty is { } difficulty)
        {
            CheckName(difficulty.Name, $"{place}.difficulty.name");
            Require(difficulty.Levels is null or { Count: > 0 and <= 20 }, $"{place}.difficulty.levels", OutOfRange());
            foreach ((DifficultyLevel level, int rank) in (difficulty.Levels ?? []).Select((level, rank) => (level, rank)))
                CheckName(level.Name, $"{place}.difficulty.levels[{rank}].name");
            Require(difficulty.Levels?.Exists(level => level.Value == difficulty.Start) != false, $"{place}.difficulty.start", OutOfRange());
        }
        foreach ((Choice choice, int rank) in (dice.Choices ?? []).Select((choice, rank) => (choice, rank)))
            CheckChoice(pack, choice, names, $"{place}.choices[{rank}]");
        foreach ((string id, Formula value) in dice.Values ?? [])
            names.Check(value, $"{place}.values.{id}");
        List<string> thrown = [];
        foreach ((Throw one, int rank) in dice.Throws.Select((one, rank) => (one, rank)))
        {
            string where = $"{place}.throws[{rank}]";
            Require(one.Die is >= 2 and <= 1000, $"{where}.die", OutOfRange());
            if (one.Name is { } name)
                CheckName(name, $"{where}.name");
            Require(one.Tens is null || (one.Die == 100 && one.Count is null), $"{where}.tens", Texts.Say($"ne va qu’avec un seul dé à cent faces"));
            Require(!one.Doubles || one.Again is not null, $"{where}.doubles", Texts.Say($"ne va qu’avec « again »"));
            names.Check(one.Count, $"{where}.count", thrown);
            names.Check(one.Tens, $"{where}.tens", thrown);
            names.Check(one.Again, $"{where}.again", thrown, Names.Face);
            names.Check(one.Zero, $"{where}.zero", thrown, Names.Face);
            names.Check(one.Good, $"{where}.good", thrown, Names.Face);
            names.Check(one.Bad, $"{where}.bad", thrown, Names.Face);
            thrown.Add(one.Id);
        }
        names.Check(dice.Total, $"{place}.total");
        Require(dice.Outcomes.Count is > 0 and <= 50, $"{place}.outcomes", OutOfRange());
        foreach ((Outcome outcome, int rank) in dice.Outcomes.Select((outcome, rank) => (outcome, rank)))
        {
            string where = $"{place}.outcomes[{rank}]";
            // A simple total needs no comment.
            if (outcome.Name.Fr.Length + outcome.Name.En.Length > 0)
                CheckText(outcome.Name, names, $"{where}.name");
            names.Check(outcome.When, $"{where}.when");
            if (outcome.Total is { } total)
                CheckText(total, names, $"{where}.total");
            CheckGives(pack, outcome.Gives, names, $"{where}.gives");
        }
        foreach ((Note note, int rank) in (dice.Also ?? []).Select((note, rank) => (note, rank)))
            CheckNote(pack, note, names, $"{place}.also[{rank}]");
        foreach ((Note note, int rank) in (dice.Notes ?? []).Select((note, rank) => (note, rank)))
            CheckNote(pack, note, names, $"{place}.notes[{rank}]");
        if (dice.Expected is { } expected)
            CheckNote(pack, expected, names, $"{place}.expected");
        if (dice.Rethrow is { } rethrow)
        {
            Require(pack.Gauges.Exists(gauge => gauge.Id == rethrow.With && gauge.Type == GaugeType.Points), $"{place}.rethrow.with", Unknown(rethrow.With));
            Require(rethrow.Cost is >= 1 and <= MaxPoints, $"{place}.rethrow.cost", OutOfRange());
            foreach (string id in rethrow.Keep ?? [])
                Require(dice.Values?.ContainsKey(id) == true, $"{place}.rethrow.keep", Unknown(id));
        }
        return names;
    }

    private static void CheckChoice(SystemPack pack, Choice choice, PackNames names, string place)
    {
        string[] none = [];
        CheckName(choice.Name, $"{place}.name");
        names.Check(choice.Start, $"{place}.start", none);
        names.Check(choice.Min, $"{place}.min", none);
        names.Check(choice.Max, $"{place}.max", none);
        Require(choice.Options is null ? choice.Type != ChoiceType.Pick : choice.Options.Count is > 0 and <= 20 && choice.Type != ChoiceType.Check,
            $"{place}.options", OutOfRange());
        Require(choice.Usual is null || (choice.Usual >= 0 && choice.Usual < choice.Options?.Count), $"{place}.usual", OutOfRange());
        foreach ((ChoiceOption option, int rank) in (choice.Options ?? []).Select((option, rank) => (option, rank)))
        {
            CheckName(option.Name, $"{place}.options[{rank}].name");
            names.Check(option.Value, $"{place}.options[{rank}].value", none);
        }
        if (choice.From is { } source)
            CheckSource(pack, source, $"{place}.from");
    }

    private static void CheckNew(HashSet<string> ids, string id, string place)
    {
        CheckId(id, place);
        Require(!Names.All.Contains(id) && id is not ("and" or "or" or "not"), place, Texts.Say($"« {id} » a déjà un sens dans les formules"));
        Require(ids.Add(id), place, Texts.Say($"« {id} » sert déjà ailleurs"));
    }

    private static void CheckId(string id, string place) =>
        Require(Identifier().IsMatch(id), place, Texts.Say($"n’accepte que des lettres minuscules sans accent, des chiffres et des tirets"));

    private static void CheckName(LocalText name, string place) =>
        Require(new[] { name.Fr, name.En }.All(text => !string.IsNullOrWhiteSpace(text) && text.Length <= MaxName), place, Texts.Say($"est vide ou trop long"));

    internal static string Unknown(string id) => Texts.Say($"« {id} » n’existe pas dans ce pack");

    private static string OutOfRange() => Texts.Say($"est absent ou hors limites");

    internal static void Require(bool condition, string place, string problem)
    {
        if (!condition)
            throw new PackException(Texts.Say($"« {place} » : {problem}."));
    }

    public static bool IsIdentifier(string id) => Identifier().IsMatch(id);

    [GeneratedRegex(@"\A[a-z0-9]([a-z0-9-]{0,58}[a-z0-9])?\z")]
    private static partial Regex Identifier();
}
