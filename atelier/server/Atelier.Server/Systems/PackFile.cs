using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Atelier.Server.Data;

namespace Atelier.Server.Systems;

/// <summary>A pack that cannot be used, with the reason and the place to show to whoever wrote it.</summary>
public sealed class PackException(string reason) : Exception(reason);

/// <summary>Reads and checks the packs, strictly: a spelling mistake must not pass for a missing rule.</summary>
public static partial class PackFile
{
    public const int MaxLength = 1_000_000;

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
                && format.ValueKind == JsonValueKind.Number && format.GetDouble() > SystemPack.CurrentFormat)
                throw new PackException(Texts.Say($"Ce pack vient d’une version plus récente de Viginti. Mets cet atelier à jour, puis réessaie."));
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

    public static string Write(SystemPack pack) => JsonSerializer.Serialize(pack, Options);

    /// <summary>On several lines, to be read and changed.</summary>
    public static string WriteForPeople(SystemPack pack) => JsonSerializer.Serialize(pack, Indented);

    /// <summary>Throws a <see cref="PackException"/> that names the first mistake.</summary>
    public static void Check(SystemPack pack)
    {
        bool whole = pack.Traits.All(group => group is not null && group.Traits.All(trait => trait is not null))
            && pack.Gauges.All(gauge => gauge is not null && gauge.Levels?.Contains(null!) != true)
            && pack.Dice.Values.All(dice => dice is not null && dice.Levels?.Contains(null!) != true && dice.Fumble?.Contains(null!) != true
                && dice.Risk?.Levels.Contains(null!) != true && dice.Risk?.Complications.Contains(null!) != true)
            && pack.Rolls.All(roll => roll is not null && roll.Add.All(part => part is not null && !part.From.Contains(null!)))
            && pack.Groups?.Contains(null!) != true
            && pack.Lists?.All(list => list is not null && list.Fields?.Contains(null!) != true) != false
            && pack.Kinds?.Options.Contains(null!) != true
            && pack.TeamGauges?.Contains(null!) != true
            && pack.Damage?.All(damage => damage is not null && !damage.Wounds.Contains(null!)) != false
            && pack.Rules?.All(rule => rule is not null && rule.Complications?.Contains(null!) != true) != false;
        Require(whole, pack.Id, Texts.Say($"une liste contient un élément vide"));
        Require(pack.Format is >= 1 and <= SystemPack.CurrentFormat, "format", OutOfRange());
        Require(pack.Version >= 1, "version", OutOfRange());
        CheckId(pack.Id, "id");
        CheckName(pack.Name, "name");
        Require(pack.Traits.Count <= 50 && pack.Gauges.Count <= 50 && pack.Rolls.Count <= 200 && pack.Dice.Count <= 50, pack.Id, Texts.Say($"la liste est trop longue"));

        // A roll names them all the same way.
        HashSet<string> ids = [];
        foreach ((TraitGroup group, int index) in pack.Traits.Select((group, index) => (group, index)))
        {
            string place = $"traits[{index}]";
            CheckNew(ids, group.Id, $"{place}.id");
            CheckName(group.Name, $"{place}.name");
            Require(group.Min is >= -10_000 and <= 10_000 && group.Max is >= -10_000 and <= 10_000 && group.Min <= group.Max, $"{place}.max", OutOfRange());
            Require(group.Start >= group.Min && group.Start <= group.Max, $"{place}.start", OutOfRange());
            Require(group.Traits.Count is > 0 and <= 500, $"{place}.traits", OutOfRange());
            foreach ((Trait trait, int rank) in group.Traits.Select((trait, rank) => (trait, rank)))
            {
                CheckNew(ids, trait.Id, $"{place}.traits[{rank}].id");
                CheckName(trait.Name, $"{place}.traits[{rank}].name");
                Require(trait.Start is null || (trait.Start >= group.Min && trait.Start <= group.Max), $"{place}.traits[{rank}].start", OutOfRange());
            }
        }
        foreach ((Gauge gauge, int index) in pack.Gauges.Select((gauge, index) => (gauge, index)))
            CheckGauge(gauge, $"gauges[{index}]", ids);
        CheckLists(pack, ids);
        foreach ((string id, DiceMethod dice) in pack.Dice)
        {
            CheckId(id, $"dice.{id}");
            CheckDice(dice, $"dice.{id}");
            if (dice.RerollWith is { } gauge)
                Require(pack.Gauges.Any(one => one.Id == gauge && one.Type == GaugeType.Points), $"dice.{id}.rerollWith", Unknown(gauge));
            if (dice.Risk?.ReductionFrom is { } source)
                CheckSource(pack, source, $"dice.{id}.risk.reductionFrom", withValue: true);
            foreach ((Complication complication, int rank) in (dice.Risk?.Complications ?? []).Select((complication, rank) => (complication, rank)))
                CheckComplication(pack, complication, $"dice.{id}.risk.complications[{rank}]");
        }

        CheckTeamGauges(pack, ids);
        CheckKinds(pack);
        CheckDamage(pack);

        Require(pack.Groups is null or { Count: > 0 and <= 20 }, "groups", OutOfRange());
        HashSet<string> groups = [];
        foreach ((CharacterGroup group, int index) in (pack.Groups ?? []).Select((group, index) => (group, index)))
        {
            CheckNew(groups, group.Id, $"groups[{index}].id");
            CheckName(group.Name, $"groups[{index}].name");
        }

        HashSet<string> rolls = [];
        foreach ((Roll roll, int index) in pack.Rolls.Select((roll, index) => (roll, index)))
        {
            string place = $"rolls[{index}]";
            CheckNew(rolls, roll.Id, $"{place}.id");
            CheckName(roll.Name, $"{place}.name");
            Require(pack.Dice.ContainsKey(roll.Dice), $"{place}.dice", Unknown(roll.Dice));
            Require(roll.Add.Count <= 10, $"{place}.add", OutOfRange());
            Require(roll.Divide is >= 1 and <= 100, $"{place}.divide", OutOfRange());
            for (int rank = 0; rank < roll.Add.Count; rank++)
            {
                List<string> from = roll.Add[rank].From;
                Require(from.Count > 0, $"{place}.add[{rank}]", OutOfRange());
                foreach (string id in from)
                {
                    Require(ids.Contains(id), $"{place}.add[{rank}]", Unknown(id));
                    Require(from.Count == 1 || pack.Traits.Any(group => group.Id == id), $"{place}.add[{rank}]", Texts.Say($"« {id} » n’est pas un groupe"));
                }
            }
            if (roll.Bonus is { } bonus)
            {
                CheckName(bonus.Name, $"{place}.bonus.name");
                Require(bonus.Value is >= -99 and <= 99, $"{place}.bonus.value", OutOfRange());
                if (bonus.From is { } source)
                    CheckSource(pack, source, $"{place}.bonus.from", withValue: false);
            }
            if (roll.Gives is { } gives)
                Require(pack.TeamGauges?.Exists(gauge => gauge.Id == gives) == true && pack.Dice[roll.Dice].Method == ReadingMethod.Pool, $"{place}.gives", Unknown(gives));
            if (roll.Limit is { } limit)
                Require(pack.Traits.Any(group => group.Id == limit || group.Traits.Any(trait => trait.Id == limit)), $"{place}.limit", Unknown(limit));
        }
        if (pack.Initiative is { } initiative)
            Require(rolls.Contains(initiative) || pack.Traits.Any(group => group.Traits.Any(trait => trait.Id == initiative)), "initiative", Unknown(initiative));
        CheckRules(pack, rolls);
    }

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
                Require(max >= group!.Min && max <= 10_000, $"{place}.max", OutOfRange());
            }
            foreach ((string id, int start) in kind.Start ?? [])
            {
                Gauge? gauge = pack.Gauges.Find(gauge => gauge.Id == id && gauge.Type is GaugeType.Points or GaugeType.Boxes);
                Require(gauge is not null, $"{place}.start", Unknown(id));
                Require(start >= 0 && start <= (gauge!.Max ?? 10_000), $"{place}.start", OutOfRange());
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

    private static void CheckDamage(SystemPack pack)
    {
        Require(pack.Damage is null or { Count: > 0 and <= 20 }, "damage", OutOfRange());
        HashSet<string> ids = [];
        foreach ((DamageType damage, int index) in (pack.Damage ?? []).Select((damage, index) => (damage, index)))
        {
            string place = $"damage[{index}]";
            CheckNew(ids, damage.Id, $"{place}.id");
            CheckName(damage.Name, $"{place}.name");
            Require(damage.Add.Count is > 0 and <= 10, $"{place}.add", OutOfRange());
            foreach (string id in damage.Add)
                Require(HasTrait(pack, id), $"{place}.add", Unknown(id));
            Require(damage.Wounds.Count is > 0 and <= 20, $"{place}.wounds", OutOfRange());
            for (int rank = 0; rank < damage.Wounds.Count; rank++)
            {
                (string gauge, int over) = damage.Wounds[rank];
                Require(pack.Gauges.Exists(one => one.Id == gauge && one.Type == GaugeType.Boxes), $"{place}.wounds[{rank}].gauge", Unknown(gauge));
                Require(over is >= 0 and <= 10_000 && (rank == 0 || over > damage.Wounds[rank - 1].Over), $"{place}.wounds[{rank}].over", OutOfRange());
            }
        }
    }

    private static void CheckRules(SystemPack pack, HashSet<string> rolls)
    {
        Require(pack.Rules is null or { Count: > 0 and <= 100 }, "rules", OutOfRange());
        foreach ((RollRule rule, int index) in (pack.Rules ?? []).Select((rule, index) => (rule, index)))
        {
            string place = $"rules[{index}]";
            CheckName(rule.Name, $"{place}.name");
            Require(rule.For is null or { Count: > 0 and <= 100 }, $"{place}.for", OutOfRange());
            foreach (string id in rule.For ?? [])
                Require(HasTrait(pack, id) || rolls.Contains(id), $"{place}.for", Unknown(id));
            foreach (string id in rule.Except ?? [])
                Require(rolls.Contains(id), $"{place}.except", Unknown(id));
            if (rule.When is { } condition)
                Require(HasTrait(pack, condition.Trait), $"{place}.when.trait", Unknown(condition.Trait));
            Require(rule.Hits is >= -99 and <= 99, $"{place}.hits", OutOfRange());
            Require(rule.Advantage is >= -1 and <= 1, $"{place}.advantage", OutOfRange());
            CheckPoints(rule.MinRisk, "minRisk");
            CheckPoints(rule.Harder, "harder");
            foreach ((Complication complication, int rank) in (rule.Complications ?? []).Select((complication, rank) => (complication, rank)))
                CheckComplication(pack, complication, $"{place}.complications[{rank}]");

            void CheckPoints(string? id, string name) => Require(
                id is null || pack.Gauges.Exists(gauge => gauge.Id == id && gauge.Type == GaugeType.Points), $"{place}.{name}", Unknown(id ?? ""));
        }
    }

    private static void CheckComplication(SystemPack pack, Complication complication, string place)
    {
        CheckName(complication.Name, $"{place}.name");
        foreach ((string id, int count) in complication.Gives ?? [])
        {
            Require(pack.Gauges.Exists(gauge => gauge.Id == id && gauge.Type is GaugeType.Points or GaugeType.Boxes), $"{place}.gives", Unknown(id));
            Require(count is >= 1 and <= 100, $"{place}.gives", OutOfRange());
        }
    }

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
                Require(field.Max is null || (field.Type is EntryFieldType.Number && field.Max is >= 1 and <= 10_000) || (field.Type is EntryFieldType.Boxes && field.Max is >= 1 and <= 20), $"{place}.fields[{rank}].max", OutOfRange());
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

    private static void CheckSource(SystemPack pack, EntrySource source, string place, bool withValue)
    {
        EntryList? list = pack.Lists?.Find(list => list.Id == source.List);
        Require(list is not null, $"{place}.list", Unknown(source.List));
        Require(list!.Fields?.Exists(field => field.Id == source.Trait && field.Type == EntryFieldType.Trait) == true, $"{place}.trait", Unknown(source.Trait));
        Require(withValue == source.Value is not null, $"{place}.value", OutOfRange());
        if (source.Value is { } value)
            Require(list.Fields!.Exists(field => field.Id == value && field.Type == EntryFieldType.Number), $"{place}.value", Unknown(value));
        if (source.Only is { } only)
            Require(list.Fields!.Exists(field => field.Id == only && field.Type == EntryFieldType.Text), $"{place}.only", Unknown(only));
    }

    private static void CheckGauge(Gauge gauge, string place, HashSet<string> ids)
    {
        CheckNew(ids, gauge.Id, $"{place}.id");
        CheckName(gauge.Name, $"{place}.name");
        Require(!(gauge.Hinders || gauge.HindersAtFirst) || gauge.Type == GaugeType.Boxes, $"{place}.hinders", Texts.Say($"ne va qu’avec des cases"));
        Require(gauge.For is null || ids.Contains(gauge.For), $"{place}.for", Unknown(gauge.For ?? ""));
        if (gauge.Type is GaugeType.Points or GaugeType.Boxes)
        {
            Require(gauge.Max is >= 1 and <= 10_000 || (gauge.Max is null && gauge.Type == GaugeType.Points), $"{place}.max", OutOfRange());
            Require(gauge.Start >= 0 && gauge.Start <= (gauge.Max ?? 10_000), $"{place}.start", OutOfRange());
            Require(gauge.Limit is null || (gauge.Limit >= gauge.Max && gauge.Limit <= 10_000), $"{place}.limit", OutOfRange());
            Require(gauge.PenaltyEvery is null or >= 1, $"{place}.penaltyEvery", OutOfRange());
            return;
        }
        Require(gauge.Levels is { Count: > 0 and <= 20 }, $"{place}.levels", OutOfRange());
        foreach ((GaugeLevel level, int rank) in gauge.Levels!.Select((level, rank) => (level, rank)))
            CheckName(level.Name, $"{place}.levels[{rank}].name");
    }

    private static void CheckDice(DiceMethod dice, string place)
    {
        CheckName(dice.Name, $"{place}.name");
        Require(dice.Die is >= 2 and <= 1000, $"{place}.die", OutOfRange());
        Require(dice.Count is >= 1 and <= 50, $"{place}.count", OutOfRange());
        CheckFace(dice.DoubleOn, "doubleOn");
        CheckFace(dice.BotchOn, "botchOn");
        CheckFace(dice.HitOn, "hitOn");
        CheckFace(dice.GlitchOn, "glitchOn");
        CheckFace(dice.ExplodeOn, "explodeOn");
        Require(dice.Count == 1 || (dice.DoubleOn ?? dice.BotchOn) is null, $"{place}.count", Texts.Say($"doit valoir {1} avec « doubleOn » ou « botchOn »"));
        Require(dice.Method == ReadingMethod.Pool || (dice.Advantage == 0 && dice.Risk is null), place, Texts.Say($"« advantage » et « risk » ne vont qu’avec « pool »"));
        switch (dice.Method)
        {
            case ReadingMethod.Under:
                Require(dice.Levels is { Count: > 0 and <= 20 }, $"{place}.levels", OutOfRange());
                foreach ((SuccessLevel level, int rank) in dice.Levels!.Select((level, rank) => (level, rank)))
                {
                    CheckName(level.Name, $"{place}.levels[{rank}].name");
                    Require(level.Divide is >= 1 and <= 1000, $"{place}.levels[{rank}].divide", OutOfRange());
                }
                Require(dice.BonusDice is >= 0 and <= 5 && (dice.BonusDice == 0 || dice.Die == 100), $"{place}.bonusDice", OutOfRange());
                break;
            case ReadingMethod.Pool:
                Require(dice.HitOn is not null, $"{place}.hitOn", OutOfRange());
                Require(dice.Advantage >= 0 && dice.Advantage < dice.HitOn && dice.Advantage <= dice.Die - dice.HitOn, $"{place}.advantage", OutOfRange());
                if (dice.Risk is { } risk)
                    CheckRisk(risk);
                break;
        }

        void CheckRisk(RiskDice risk)
        {
            CheckFace(risk.ComplicationOn, "risk.complicationOn");
            Require(risk.Hits is >= 1 and <= 10, $"{place}.risk.hits", OutOfRange());
            Require(risk.MaxReduction is >= 0 and <= 20, $"{place}.risk.maxReduction", OutOfRange());
            Require(risk.Levels.Count is > 0 and <= 10, $"{place}.risk.levels", OutOfRange());
            Require(risk.Start >= 0 && risk.Start < risk.Levels.Count, $"{place}.risk.start", OutOfRange());
            foreach ((RiskLevel level, int rank) in risk.Levels.Select((level, rank) => (level, rank)))
            {
                CheckName(level.Name, $"{place}.risk.levels[{rank}].name");
                Require(level.Dice.Count <= risk.MaxReduction + 1 && level.Dice.All(count => count is >= 0 and <= 100), $"{place}.risk.levels[{rank}].dice", OutOfRange());
            }
            Require(risk.Complications.Count is > 0 and <= 20, $"{place}.risk.complications", OutOfRange());
        }

        void CheckFace(int? face, string name) =>
            Require(face is null || (face >= 1 && face <= dice.Die), $"{place}.{name}", OutOfRange());
    }

    private static void CheckNew(HashSet<string> ids, string id, string place)
    {
        CheckId(id, place);
        Require(ids.Add(id), place, Texts.Say($"« {id} » sert déjà ailleurs"));
    }

    private static void CheckId(string id, string place) =>
        Require(Identifier().IsMatch(id), place, Texts.Say($"n’accepte que des lettres minuscules sans accent, des chiffres et des tirets"));

    private static void CheckName(LocalText name, string place) =>
        Require(TextRules.Check(name.Fr) is null && TextRules.Check(name.En) is null, place, Texts.Say($"est vide ou trop long"));

    private static string Unknown(string id) => Texts.Say($"« {id} » n’existe pas dans ce pack");

    private static string OutOfRange() => Texts.Say($"est absent ou hors limites");

    private static void Require(bool condition, string place, string problem)
    {
        if (!condition)
            throw new PackException(Texts.Say($"« {place} » : {problem}."));
    }

    public static bool IsIdentifier(string id) => Identifier().IsMatch(id);

    [GeneratedRegex(@"\A[a-z0-9]([a-z0-9-]{0,58}[a-z0-9])?\z")]
    private static partial Regex Identifier();
}
