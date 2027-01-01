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
public sealed record Reading(string Total, string Verdict, RollTone Tone, string Note, IReadOnlyList<int> Faces);

/// <summary>A real die to throw and type, before the result can be read.</summary>
/// <param name="Die">Its faces, or null for a count.</param>
public sealed record NeededDie(string Text, int Min, int Max, int? Die);

/// <param name="Bonus">Given by the circumstances. In a pool, dice.</param>
/// <param name="BotchDice">How many dice look for a disaster, when one must be looked for.</param>
/// <param name="BonusDice">Bonus dice, or penalty dice when negative. Only for the dice of the application.</param>
/// <param name="AllOut">Goes all out: dice explode, and no limit counts.</param>
public sealed record RollOptions(int Bonus = 0, int BotchDice = 1, int BonusDice = 0, bool AllOut = false);

/// <summary>Throws the dice and reads them, whether they are real or not: the rules are the same.</summary>
public static class Dice
{
    private const int MaxDice = 100;
    private const int MaxRethrows = 50;

    /// <param name="score">What the character brings, penalties included.</param>
    /// <param name="required">The difficulty, the degree of success or the number of hits asked for. Null when nothing was asked.</param>
    /// <param name="typed">What was read on real dice so far, or null to throw the dice here.</param>
    /// <returns>The result, or the next real die to throw.</returns>
    public static (Reading? Result, NeededDie? Next) Throw(
        DiceMethod dice, int score, int divide, int? limit, int? required, RollOptions options, IReadOnlyList<int>? typed)
    {
        Source source = new(typed);
        try
        {
            return (dice.Method switch
            {
                ReadingMethod.Under => Under(dice, score + options.Bonus, required, options, source),
                ReadingMethod.Pool => Pool(dice, score + options.Bonus, options.AllOut ? null : limit, required, options, source),
                _ => Sum(dice, score + options.Bonus, divide, required, options, source),
            }, null);
        }
        catch (MissingDie missing)
        {
            return (null, missing.Needed);
        }
    }

    private static Reading Sum(DiceMethod dice, int score, int divide, int? required, RollOptions options, Source source)
    {
        int thrown = 0;
        int factor = 1;
        string note = "";
        for (int i = 0; i < dice.Count; i++)
        {
            int face = source.Next(Texts.Say($"Lance le dé."), 1, dice.Die);
            if (face == dice.BotchOn)
            {
                int count = Math.Clamp(options.BotchDice, 1, 20);
                int botches = 0;
                for (int n = 1; n <= count; n++)
                {
                    if (source.Next(Texts.Say($"Désastre ? Lance le dé {n} sur {count}."), 1, dice.Die) == dice.BotchOn)
                        botches++;
                }
                if (botches > 0)
                    return new Reading(
                        Texts.Say($"Désastre"), botches > 1 ? Texts.Say($"Désastre, {botches} fois") : Texts.Say($"Échec catastrophique"),
                        RollTone.Disaster, "", source.Faces);
                note = Texts.Say($"Le dé compte pour zéro. Pas de désastre.");
                face = 0;
            }
            for (int again = 0; face == dice.DoubleOn && again < MaxRethrows; again++)
            {
                factor *= 2;
                face = source.Next(Texts.Say($"Relance : le résultat comptera {factor} fois."), 1, dice.Die);
                if (face != dice.DoubleOn)
                    note = Texts.Say($"{face} compte {factor} fois.");
            }
            thrown += face * factor;
        }

        int total = (int)Math.Floor((double)(score + thrown) / divide);
        if (required is not { } difficulty)
            return new Reading($"{total}", "", RollTone.Neutral, note, source.Faces);
        return total >= difficulty
            ? new Reading($"{total}", Texts.Say($"Réussi"), RollTone.Good, note, source.Faces)
            : new Reading($"{total}", Texts.Say($"Raté"), RollTone.Bad, note, source.Faces);
    }

    private static Reading Under(DiceMethod dice, int score, int? required, RollOptions options, Source source)
    {
        int value = source.Typed || options.BonusDice == 0
            ? source.Next(Texts.Say($"Quel est le résultat des dés ?"), 1, dice.Die)
            : WithBonusDice(Math.Clamp(options.BonusDice, -dice.BonusDice, dice.BonusDice), source);
        IReadOnlyList<SuccessLevel> levels = dice.Levels!;
        int asked = Math.Clamp(required ?? 0, 0, levels.Count - 1);
        int target = score / levels[asked].Divide;
        string note = Texts.Say($"Il fallait {target} ou moins.");

        if (value <= dice.Critical)
            return new Reading($"{value}", Texts.Say($"Réussite critique"), RollTone.Good, note, source.Faces);
        if (dice.Fumble?.Any(fumble => value >= fumble.From && (fumble.Below is null || target < fumble.Below)) == true)
            return new Reading($"{value}", Texts.Say($"Maladresse"), RollTone.Disaster, note, source.Faces);
        SuccessLevel? reached = levels.Where(level => value <= score / level.Divide).MaxBy(level => level.Divide);
        return value <= target
            ? new Reading($"{value}", $"{reached!.Name}", RollTone.Good, note, source.Faces)
            : new Reading($"{value}", Texts.Say($"Raté"), RollTone.Bad, note, source.Faces);
    }

    /// <summary>One more tens die for each: the best counts, or the worst.</summary>
    private static int WithBonusDice(int bonusDice, Source source)
    {
        int units = source.Next("", 1, 10) % 10;
        int[] values = [.. Enumerable.Range(0, 1 + Math.Abs(bonusDice)).Select(_ =>
        {
            int value = source.Next("", 1, 10) % 10 * 10 + units;
            return value == 0 ? 100 : value;
        })];
        return bonusDice > 0 ? values.Min() : values.Max();
    }

    private static Reading Pool(DiceMethod dice, int score, int? limit, int? required, RollOptions options, Source source)
    {
        int count = Math.Clamp(score, 0, MaxDice);
        int hits = 0;
        int ones = 0;
        if (source.Typed)
        {
            // Nobody wants to type twelve dice one by one.
            hits = source.Count(Texts.Say($"Lance {count} dés. Combien de succès, à partir de {dice.HitOn} ?"), options.AllOut ? MaxDice : count);
            ones = dice.GlitchOn is { } glitch ? source.Count(Texts.Say($"Combien de {glitch} ?"), count) : 0;
        }
        else
        {
            for (int i = 0; i < count; i++)
            {
                int face = source.Next("", 1, dice.Die);
                if (face == dice.GlitchOn)
                    ones++;
                for (int again = 0; ; again++)
                {
                    if (face >= dice.HitOn)
                        hits++;
                    if (!options.AllOut || face != dice.ExplodeOn || again >= MaxRethrows)
                        break;
                    face = source.Next("", 1, dice.Die);
                }
            }
        }

        int kept = Math.Min(hits, limit ?? int.MaxValue);
        string note = kept < hits
            ? Texts.Say($"{count} dés. {hits} succès, ramenés à la limite de {limit}.")
            : count == 1 ? Texts.Say($"Un dé.") : Texts.Say($"{count} dés.");
        bool complication = dice.GlitchOn is not null && ones * 2 > count;
        if (complication && hits == 0)
            return new Reading("0", Texts.Say($"Complication critique"), RollTone.Disaster, note, source.Faces);
        bool success = required is { } threshold ? kept >= threshold : kept > 0;
        string verdict = !success
            ? required is null ? Texts.Say($"Aucun succès") : Texts.Say($"Raté")
            : required is not null ? Texts.Say($"Réussi") : kept == 1 ? Texts.Say($"Un succès") : Texts.Say($"{kept} succès");
        return new Reading(
            $"{kept}", complication ? Texts.Say($"{verdict}, avec une complication") : verdict,
            success ? RollTone.Good : RollTone.Bad, note, source.Faces);
    }

    /// <summary>The faces, from the generator or from the table.</summary>
    private sealed class Source(IReadOnlyList<int>? typed)
    {
        private readonly List<int> _faces = [];

        public bool Typed => typed is not null;

        public IReadOnlyList<int> Faces => _faces;

        public int Next(string text, int min, int max) => Take(text, min, max, max);

        public int Count(string text, int max) => Take(text, 0, max, null);

        private int Take(string text, int min, int max, int? die)
        {
            int face = typed is null
                ? Random.Shared.Next(min, max + 1)
                : _faces.Count < typed.Count
                    ? typed[_faces.Count]
                    : throw new MissingDie(new NeededDie(text, min, max, die));
            if (face < min || face > max)
                throw new ArgumentException(Texts.Say($"Ce dé ne peut pas faire {face}."));
            _faces.Add(face);
            return face;
        }
    }

    private sealed class MissingDie(NeededDie needed) : Exception
    {
        public NeededDie Needed => needed;
    }
}
