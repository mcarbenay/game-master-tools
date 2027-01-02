using System.Text.Json.Serialization;

namespace GameMaster.Server.Characters;

/// <summary>How a result sounds: what color it gets on the screens.</summary>
public enum RollTone
{
    Neutral,
    Good,
    Bad,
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
    /// <summary>How many were left once the risk was reduced. They stay when the dice are thrown again.</summary>
    [JsonIgnore]
    public int Complications { get; init; }

    /// <summary>Those that count in the end: none when the roll fails whatever they are.</summary>
    [JsonIgnore]
    public int Hits { get; init; }

    public Reading ForPlayers() => ExpectedHidden ? this with { Expected = null } : this;
}

/// <param name="Tone">Good when it helps: a hit, a double. Bad when it may hurt.</param>
/// <param name="Risk">Whether it is one of the risk dice.</param>
public sealed record Die(int Face, RollTone Tone = RollTone.Neutral, bool Risk = false);

/// <param name="Sides">100 for the one that gives the tens, next to a ten-sided die.</param>
/// <param name="Face">From 1, or from 0 to 90 for the tens.</param>
/// <param name="Wave">0 for the first throw. Those of wave 1 were called for by the first ones, and so on.</param>
public sealed record ThrownDie(int Sides, int Face, RollTone Tone = RollTone.Neutral, int Wave = 0, bool Risk = false);

/// <summary>A real die to throw and type, before the result can be read.</summary>
/// <param name="Die">Its faces, or null for a count.</param>
public sealed record NeededDie(string Text, int Min, int Max, int? Die);

/// <param name="Bonus">Given by the circumstances. In a pool, dice.</param>
/// <param name="BotchDice">How many dice look for a disaster, when one must be looked for.</param>
/// <param name="BonusDice">Bonus dice, or penalty dice when negative. Only for the dice of the application.</param>
/// <param name="AllOut">Goes all out: dice explode, and no limit counts.</param>
/// <param name="Advantage">1 for an advantage, -1 for a disadvantage.</param>
/// <param name="Risk">How many dice of the pool are risk dice.</param>
/// <param name="Reduction">How many complications are ignored.</param>
public sealed record RollOptions(
    int Bonus = 0, int BotchDice = 1, int BonusDice = 0, bool AllOut = false, int Advantage = 0, int Risk = 0, int Reduction = 0);

/// <summary>Throws the dice and reads them, whether they are real or not: the rules are the same.</summary>
public static class Dice
{
    private const int MaxDice = 100;
    private const int MaxRethrows = 50;

    /// <param name="score">What the character brings, penalties included.</param>
    /// <param name="required">The difficulty, the degree of success or the number of hits asked for. Null when nothing was asked.</param>
    /// <param name="typed">What was read on real dice so far, or null to throw the dice here.</param>
    /// <param name="complications">Those of the first throw, when the dice are thrown again.</param>
    /// <param name="bonusHits">Added to the hits of a pool, or taken away.</param>
    /// <returns>The result, or the next real die to throw.</returns>
    public static (Reading? Result, NeededDie? Next) Throw(
        DiceMethod dice, int score, int divide, int? limit, int? required, RollOptions options, IReadOnlyList<int>? typed,
        int? complications = null, int bonusHits = 0)
    {
        Source source = new(typed);
        try
        {
            Reading reading = dice.Method switch
            {
                ReadingMethod.Under => Under(dice, score + options.Bonus, required, options, source),
                ReadingMethod.Pool => Pool(dice, score + options.Bonus, options.AllOut ? null : limit, required, options, source, complications, bonusHits),
                _ => Sum(dice, score + options.Bonus, divide, required, options, source),
            };
            return (required is null ? reading : reading with { Note = $"{reading.Note} {Texts.Say($"Jet demandé par le MJ.")}".Trim() }, null);
        }
        catch (MissingDie missing)
        {
            return (null, missing.Needed);
        }
    }

    private static Reading Sum(DiceMethod dice, int score, int divide, int? required, RollOptions options, Source source)
    {
        string? expected = required is null ? null : Texts.Say($"Il fallait atteindre {required}.");
        int thrown = 0;
        int factor = 1;
        string note = "";
        for (int i = 0; i < dice.Count; i++)
        {
            int wave = 0;
            int face = source.Next(Texts.Say($"Lance le dé."), 1, dice.Die);
            if (face == dice.BotchOn)
            {
                int count = Math.Clamp(options.BotchDice, 1, 20);
                int botches = 0;
                for (int n = 1; n <= count; n++)
                {
                    if (source.Next(Texts.Say($"Désastre ? Lance le dé {n} sur {count}."), 1, dice.Die, wave: 1) == dice.BotchOn)
                        botches++;
                }
                if (botches > 0)
                    return new Reading(
                        Texts.Say($"Désastre"), botches > 1 ? Texts.Say($"Désastre, {botches} fois") : Texts.Say($"Échec catastrophique"),
                        RollTone.Disaster, "", source.Faces, DrawSum(dice, source), expected, Thrown: ThrownSum(dice, source));
                note = Texts.Say($"Le dé compte pour zéro. Pas de désastre.");
                face = 0;
            }
            for (int again = 0; face == dice.DoubleOn && again < MaxRethrows; again++)
            {
                factor *= 2;
                face = source.Next(Texts.Say($"Relance : le résultat comptera {factor} fois."), 1, dice.Die, ++wave);
                if (face != dice.DoubleOn)
                    note = Texts.Say($"{face} compte {factor} fois.");
            }
            thrown += face * factor;
        }

        string sum = divide == 1
            ? Texts.Say($"Dés : {thrown}, score : {score}.")
            : Texts.Say($"Dés : {thrown}, score : {score}, le tout divisé par {divide}.");
        note = $"{sum} {note}".Trim();
        IReadOnlyList<Die> drawn = DrawSum(dice, source);
        IReadOnlyList<ThrownDie> thrownDice = ThrownSum(dice, source);
        int total = (int)Math.Floor((double)(score + thrown) / divide);
        if (required is not { } difficulty)
            return new Reading($"{total}", "", RollTone.Neutral, note, source.Faces, drawn, Thrown: thrownDice);
        return total >= difficulty
            ? new Reading($"{total}", Texts.Say($"Réussi"), RollTone.Good, note, source.Faces, drawn, expected, Thrown: thrownDice)
            : new Reading($"{total}", Texts.Say($"Raté"), RollTone.Bad, note, source.Faces, drawn, expected, Thrown: thrownDice);
    }

    private static IReadOnlyList<Die> DrawSum(DiceMethod dice, Source source) => [.. source.Faces.Select(face =>
        face == dice.BotchOn ? new Die(dice.Die == 10 && face == 10 ? 0 : face, RollTone.Bad) // ten-sided dice have a zero
            : new Die(face, face == dice.DoubleOn ? RollTone.Good : RollTone.Neutral))];

    private static IReadOnlyList<ThrownDie> ThrownSum(DiceMethod dice, Source source) =>
        [.. source.Faces.Zip(DrawSum(dice, source), (face, drawn) => new ThrownDie(dice.Die, face, drawn.Tone))
            .Zip(source.Waves, (die, wave) => die with { Wave = wave })];

    private static Reading Under(DiceMethod dice, int score, int? required, RollOptions options, Source source)
    {
        int bonusDice = source.Typed ? 0 : Math.Clamp(options.BonusDice, -dice.BonusDice, dice.BonusDice);
        // Each result that was possible. Alone, it is already the total.
        int[] values = bonusDice == 0 ? [source.Next(Texts.Say($"Quel est le résultat des dés ?"), 1, dice.Die)] : WithBonusDice(bonusDice, source);
        int value = bonusDice > 0 ? values.Min() : values.Max();
        Die[]? drawn = values.Length > 1 ? [.. values.Select(one => new Die(one))] : null;
        IReadOnlyList<ThrownDie> thrown = dice.Die == 100
            ? [.. values.Select(one => new ThrownDie(100, one % 100 / 10 * 10)), new ThrownDie(10, value % 10 == 0 ? 10 : value % 10)]
            : [new ThrownDie(dice.Die, value)];
        IReadOnlyList<SuccessLevel> levels = dice.Levels!;
        int asked = Math.Clamp(required ?? 0, 0, levels.Count - 1);
        int target = score / levels[asked].Divide;
        string expected = Texts.Say($"Il fallait {target} ou moins.");

        if (value <= dice.Critical)
            return new Reading($"{value}", Texts.Say($"Réussite critique"), RollTone.Good, "", source.Faces, drawn, expected, Thrown: thrown);
        if (dice.Fumble?.Any(fumble => value >= fumble.From && (fumble.Below is null || target < fumble.Below)) == true)
            return new Reading($"{value}", Texts.Say($"Maladresse"), RollTone.Disaster, "", source.Faces, drawn, expected, Thrown: thrown);
        SuccessLevel? reached = levels.Where(level => value <= score / level.Divide).MaxBy(level => level.Divide);
        return value <= target
            ? new Reading($"{value}", $"{reached!.Name}", RollTone.Good, "", source.Faces, drawn, expected, Thrown: thrown)
            : new Reading($"{value}", Texts.Say($"Raté"), RollTone.Bad, "", source.Faces, drawn, expected, Thrown: thrown);
    }

    /// <summary>One more tens die for each: the best counts, or the worst.</summary>
    private static int[] WithBonusDice(int bonusDice, Source source)
    {
        int units = source.Next("", 1, 10) % 10;
        return [.. Enumerable.Range(0, 1 + Math.Abs(bonusDice)).Select(_ =>
        {
            int value = source.Next("", 1, 10) % 10 * 10 + units;
            return value == 0 ? 100 : value;
        })];
    }

    private static Reading Pool(DiceMethod dice, int score, int? limit, int? required, RollOptions options, Source source, int? complicationsBefore, int bonusHits)
    {
        string? expected = required is null ? null : Texts.Say($"Il fallait {required} succès.");
        int hitOn = dice.HitOn!.Value - Math.Clamp(options.Advantage, -1, 1) * dice.Advantage;
        int count = Math.Clamp(score, 0, MaxDice);
        int risky = dice.Risk is null ? 0 : Math.Clamp(options.Risk, 0, count);
        int hits = 0;
        int ones = 0;
        int trouble = 0;
        // Whether each face is that of a risk die.
        List<bool> risks = [];
        if (source.Typed)
        {
            // Nobody wants to type twelve dice one by one.
            if (dice.Risk is not { } risk)
            {
                hits = source.Count(Texts.Say($"Lance {count} dés. Combien de succès, à partir de {hitOn} ?"), options.AllOut ? MaxDice : count);
                ones = dice.GlitchOn is { } glitch ? source.Count(Texts.Say($"Combien de {glitch} ?"), count) : 0;
            }
            else
            {
                if (count > risky)
                    hits = source.Count(Texts.Say($"Dés ordinaires à lancer : {count - risky}. Combien de succès, à partir de {hitOn} ?"), count - risky);
                if (risky > 0)
                {
                    int lucky = source.Count(Texts.Say($"Dés de risque à lancer : {risky}. Combien de succès, à partir de {hitOn} ?"), risky);
                    hits += lucky * risk.Hits;
                    if (complicationsBefore is null && lucky < risky)
                        trouble = source.Count(Texts.Say($"Combien de {risk.ComplicationOn} sur les dés de risque ?"), risky - lucky);
                }
            }
        }
        else
        {
            for (int i = 0; i < count; i++)
            {
                RiskDice? risk = i >= count - risky ? dice.Risk : null;
                int face = source.Next("", 1, dice.Die);
                if (face == dice.GlitchOn)
                    ones++;
                if (complicationsBefore is null && face == risk?.ComplicationOn)
                    trouble++;
                for (int again = 0; ; again++)
                {
                    risks.Add(risk is not null);
                    if (face >= hitOn)
                        hits += risk?.Hits ?? 1;
                    if (!options.AllOut || face != dice.ExplodeOn || again >= MaxRethrows)
                        break;
                    face = source.Next("", 1, dice.Die, again + 1);
                }
            }
        }

        Die[]? drawn = source.Typed ? null : [.. source.Faces.Zip(risks, (face, risk) => new Die(
            face,
            face >= hitOn ? RollTone.Good
                : face == dice.GlitchOn || (risk && complicationsBefore is null && face == dice.Risk!.ComplicationOn) ? RollTone.Bad
                : RollTone.Neutral,
            risk))];
        ThrownDie[]? thrown = drawn is null ? null
            : [.. drawn.Zip(source.Waves, (die, wave) => new ThrownDie(dice.Die, die.Face, die.Tone, wave, die.Risk))];
        int kept = Math.Min(hits, limit ?? int.MaxValue);
        string note = kept < hits
            ? Texts.Say($"{count} dés. {hits} succès, ramenés à la limite de {limit}.")
            : risky > 0 ? Texts.Say($"{count} dés, dont {risky} de risque.")
            : count == 1 ? Texts.Say($"Un dé.") : Texts.Say($"{count} dés.");
        if (options.Advantage != 0 && dice.Advantage > 0)
            note += " " + (options.Advantage > 0 ? Texts.Say($"Avantage : succès à partir de {hitOn}.") : Texts.Say($"Désavantage : succès à partir de {hitOn}."));
        int thrownHits = kept;
        kept = Math.Max(0, kept + bonusHits);
        if (kept < thrownHits)
            note += " " + Texts.Say($"Succès annulés : {thrownHits - kept}.");
        int ignored = Math.Min(trouble, Math.Clamp(options.Reduction, 0, dice.Risk?.MaxReduction ?? 0));
        if (ignored > 0)
            note += " " + Texts.Say($"Complications tirées : {trouble}, ignorées : {ignored}.");
        if (complicationsBefore is not null)
            note += " " + Texts.Say($"Dés relancés : les complications restent celles du premier jet.");
        int complications = complicationsBefore ?? trouble - ignored;

        bool complication = dice.GlitchOn is not null && ones * 2 > count;
        if (complication && hits == 0)
            return new Reading("0", Texts.Say($"Complication critique"), RollTone.Disaster, note, source.Faces, drawn, expected, Thrown: thrown);
        bool success = required is { } threshold ? kept >= threshold : kept > 0;
        string verdict = !success
            ? required is null ? Texts.Say($"Aucun succès") : Texts.Say($"Raté ({kept} succès)")
            : required is not null ? Texts.Say($"Réussi ({kept} succès)") : kept == 1 ? Texts.Say($"Un succès") : Texts.Say($"{kept} succès");
        RollTone tone = success ? RollTone.Good : RollTone.Bad;
        if (complication)
            verdict = Texts.Say($"{verdict}, avec une complication");
        bool fails = false;
        if (complications > 0 && dice.Risk is { Complications: var known })
        {
            Complication worst = known[Math.Min(complications, known.Count) - 1];
            verdict = worst.Fails ? $"{worst.Name}" : $"{verdict}. {worst.Name}";
            tone = worst.Fails ? RollTone.Disaster : tone;
            fails = worst.Fails;
        }
        return new Reading($"{kept}", verdict, tone, note, source.Faces, drawn, expected, Thrown: thrown) { Complications = complications, Hits = fails ? 0 : kept };
    }

    /// <summary>The faces, from the generator or from the table.</summary>
    private sealed class Source(IReadOnlyList<int>? typed)
    {
        private readonly List<int> _faces = [];
        private readonly List<int> _waves = [];

        public bool Typed => typed is not null;

        public IReadOnlyList<int> Faces => _faces;

        /// <summary>For each face, how many throws led to it.</summary>
        public IReadOnlyList<int> Waves => _waves;

        public int Next(string text, int min, int max, int wave = 0) => Take(text, min, max, max, wave);

        public int Count(string text, int max) => Take(text, 0, max, null, 0);

        private int Take(string text, int min, int max, int? die, int wave)
        {
            int face = typed is null
                ? Random.Shared.Next(min, max + 1)
                : _faces.Count < typed.Count
                    ? typed[_faces.Count]
                    : throw new MissingDie(new NeededDie(text, min, max, die));
            if (face < min || face > max)
                throw new ArgumentException(Texts.Say($"Ce dé ne peut pas faire {face}."));
            _faces.Add(face);
            _waves.Add(wave);
            return face;
        }
    }

    private sealed class MissingDie(NeededDie needed) : Exception
    {
        public NeededDie Needed => needed;
    }
}
