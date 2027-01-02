namespace Viginti.Rules;

/// <summary>What the player decided before the throw. What is left out keeps its usual value.</summary>
/// <param name="Values">By choice id.</param>
/// <param name="Options">Rank of the option taken, by choice id. Unlike a value, it follows the other choices.</param>
/// <param name="Lines">Ids of the lines of the sheet that help, by choice id.</param>
public sealed record Chosen(
    IReadOnlyDictionary<string, int>? Values = null, IReadOnlyDictionary<string, int>? Options = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? Lines = null);

/// <summary>A roll about to be made.</summary>
/// <param name="Roll">Null when the game master throws dice without any sheet.</param>
/// <param name="Base">The sum of what the roll adds.</param>
/// <param name="Picks">The traits picked for it.</param>
/// <param name="Limit">Null for none.</param>
/// <param name="Difficulty">Null when nothing was asked.</param>
/// <param name="Lists">What is written on the sheet in words.</param>
public sealed record RollInput(
    DiceMethod Dice, Roll? Roll, int Base, IReadOnlyList<string> Picks, int? Limit, int? Difficulty, Chosen Chosen,
    IReadOnlyDictionary<string, IReadOnlyList<SheetEntry>> Lists);

/// <summary>What the player sees before the throw.</summary>
/// <param name="Difficulty">Null when nothing was asked.</param>
/// <param name="Rules">What changes this roll, in words.</param>
public sealed record Prepared(int Score, int? Difficulty, IReadOnlyList<string> Rules, IReadOnlyList<PreparedChoice> Choices);

/// <param name="Options">What each option is worth now.</param>
/// <param name="Option">Rank of the one in use, or null.</param>
/// <param name="Lines">Those of the sheet that fit this roll.</param>
public sealed record PreparedChoice(
    string Id, int Value, int Min, int Max, IReadOnlyList<int> Options, int? Option, IReadOnlyList<PreparedLine> Lines);

/// <param name="Value">What ticking it adds, or null for a simple reminder.</param>
/// <param name="Only">When it applies, in words, or nothing.</param>
/// <param name="Detail">What it does, in words.</param>
public sealed record PreparedLine(string Id, string Name, int? Value, bool Ticked, string Only, string Detail);

/// <summary>A result, and what must be remembered to throw the same dice again.</summary>
/// <param name="Gives">What it gives in all, by gauge id.</param>
/// <param name="Kept">The values that the next throw keeps.</param>
/// <param name="Told">The notes of the rules already told, by place.</param>
public sealed record RollResult(
    Reading Reading, IReadOnlyDictionary<string, int> Gives, IReadOnlyDictionary<string, decimal> Kept, IReadOnlySet<(int Rule, int Note)> Told)
{
    /// <summary>What it gives on top of the throw that it replaces.</summary>
    public IReadOnlyDictionary<string, int> Since(RollResult? before) => Gives.Keys.Union(before?.Gives.Keys ?? [])
        .Select(id => (Id: id, Change: Gives.GetValueOrDefault(id) - (before?.Gives.GetValueOrDefault(id) ?? 0)))
        .Where(gift => gift.Change != 0).ToDictionary(gift => gift.Id, gift => gift.Change);
}

/// <summary>
/// Throws the dice and reads them as the pack says, whether they are real or not: the rules are the same.
/// A new one for each throw. The pack was checked, so every name exists and no formula turns in circles.
/// </summary>
/// <param name="before">The throw that this one replaces, when the dice are thrown again.</param>
public sealed class DiceRoll(SystemPack pack, IScope sheet, RollInput input, RollResult? before = null, Random? random = null) : IScope
{
    private const int MaxDice = 100;
    private const int MaxRethrows = 50;
    private const int MaxTens = 5;
    private const int NoLimit = 1_000_000;

    private readonly DiceMethod _dice = input.Dice;
    private readonly (RollRule Rule, int Place)[] _rules = [.. (pack.Rules ?? []).Select((rule, place) => (rule, place)).Where(one => Fits(pack, one.rule, input, sheet))];
    private readonly Dictionary<string, decimal> _known = [];
    private readonly Dictionary<string, Cast> _casts = [];
    private readonly Random _random = random ?? Random.Shared;
    private Source _source = new(null, Random.Shared);
    private int _face;

    /// <summary>Whether a rule is of any use to this sheet. Those without any roll are simple reminders.</summary>
    private static bool Fits(SystemPack pack, RollRule rule, RollInput input, IScope sheet) =>
        input.Roll is { } roll && Concerns(pack, rule, roll, input.Picks) && rule.When?.Holds(sheet) != false;

    internal static bool Concerns(SystemPack pack, RollRule rule, Roll roll, IReadOnlyList<string> picks) =>
        rule.For is { } wanted && rule.Except?.Contains(roll.Id) != true
        && wanted.Exists(id => id == roll.Id || picks.Contains(id)
            || pack.Traits.Find(group => group.Id == id)?.Traits.Exists(trait => picks.Contains(trait.Id)) == true);

    public Prepared Prepare() => new(
        (int)decimal.Floor(Value(Names.Score)),
        input.Difficulty is null ? null : (int)decimal.Floor(Value(Names.Difficulty)),
        [.. _rules.Select(one => one.Rule.Name.Fill(formula => formula.Read(sheet)))],
        [.. ChoicesOffered.Select(choice =>
        {
            (int min, int max) = BoundsOf(choice);
            int value = (int)Value(choice.Id);
            int[] options = [.. (choice.Options ?? []).Select(option => Math.Clamp(option.Value.Read(this), min, max))];
            return new PreparedChoice(choice.Id, value, min, max, options, OptionOf(choice, value, options), LinesOf(choice));
        })]);

    private IEnumerable<Choice> ChoicesOffered => (_dice.Choices ?? []).Where(choice => input.Roll is not null || !choice.PlayersOnly);

    /// <param name="typed">What was read on real dice so far, or null to throw the dice here.</param>
    /// <returns>The result, or the next real die to throw.</returns>
    public (RollResult? Result, NeededDie? Next) Throw(IReadOnlyList<int>? typed)
    {
        _source = new Source(typed, _random);
        try
        {
            int wave = 0;
            foreach (Throw dice in _dice.Throws)
            {
                // What other dice called for falls after them.
                if (DependsOnDice(dice.Count))
                    wave = _casts.Values.SelectMany(cast => cast.Dice).Select(die => die.Wave + 1).DefaultIfEmpty(0).Max();
                _casts[dice.Id] = Roll(dice, wave);
            }
            // In the order in which the pack writes them: real dice are then always counted in the same one.
            foreach (string id in (_dice.Values ?? []).Keys)
                Value(id);
            return (Read(), null);
        }
        catch (MissingDie missing)
        {
            return (null, missing.Needed);
        }
    }

    /// <param name="seen">Values already looked into.</param>
    private bool DependsOnDice(Formula? formula, HashSet<string>? seen = null)
    {
        seen ??= [];
        return formula?.Mentions.Any(mention => mention.Kind == Formula.MentionKind.Dice
            || (_dice.Values?.TryGetValue(mention.Name, out Formula? inside) == true && seen.Add(mention.Name) && DependsOnDice(inside, seen))) == true;
    }

    private RollResult Read()
    {
        Outcome? outcome = _dice.Outcomes.Find(one => one.When?.Holds(this) != false);
        Note[] also = [.. (_dice.Also ?? []).Where(Applies)];
        Note[] notes = [.. (_dice.Notes ?? []).Where(Applies)];
        (Note Note, (int Rule, int Note) Place)[] consequences = [.. _rules.SelectMany(one => (one.Rule.Notes ?? [])
            .Select((note, rank) => (note, (one.Place, rank)))).Where(one => Applies(one.note))];
        (int Rule, int Note)[] news = [.. consequences.Select(one => one.Place).Where(place => before?.Told.Contains(place) != true)];

        Dictionary<string, int> gives = [];
        foreach ((string gauge, Formula count) in new[] { outcome?.Gives, input.Roll?.Gives }
            .Concat(also.Concat(notes).Concat(consequences.Select(one => one.Note)).Select(note => note.Gives)).SelectMany(one => one ?? []))
            gives[gauge] = (int)Math.Clamp((long)gives.GetValueOrDefault(gauge) + count.Read(this), -1_000_000, 1_000_000);

        RollResult result = new(
            null!, gives,
            (_dice.Rethrow?.Keep ?? []).ToDictionary(id => id, Value),
            consequences.Select(one => one.Place).Concat(before?.Told ?? new HashSet<(int, int)>()).ToHashSet());
        List<Die> drawn = [];
        List<ThrownDie> thrown = [];
        foreach ((string id, Cast cast) in _casts)
            Draw(_dice.Throws.Find(one => one.Id == id)!, cast, drawn, thrown);
        bool eachKnown = _casts.Values.All(cast => !cast.Counted);

        IEnumerable<string> told = notes.Select(note => Fill(note.Name))
            .Concat(_casts.Values.SelectMany(cast => cast.Notes))
            .Concat(consequences.Where(one => news.Contains(one.Place)).Select(one => $"{Fill(one.Note.Name)}."))
            // Without a sheet, nobody receives anything.
            .Concat(result.Since(before).Where(gift => input.Roll is not null && pack.Gauges.Exists(gauge => gauge.Id == gift.Key && gauge.Type == GaugeType.Points))
                .Select(gift => $"{pack.Gauges.Find(gauge => gauge.Id == gift.Key)!.Name} {(gift.Value > 0 ? "+" : "−")}{Math.Abs(gift.Value)}."))
            .Concat(input.Difficulty is null ? [] : [Texts.Say($"Jet demandé par le MJ.")]);
        Reading reading = new(
            outcome?.Total is { } total ? Fill(total) : $"{_dice.Total.Read(this)}",
            string.Join(". ", also.Select(note => Fill(note.Name)).Prepend(outcome is null ? "" : Fill(outcome.Name)).Where(text => text.Length > 0)),
            outcome?.Tone ?? RollTone.Neutral,
            string.Join(" ", told),
            _source.Faces,
            eachKnown && drawn.Count > 0 ? drawn : null,
            _dice.Expected is { } expected && Applies(expected) ? Fill(expected.Name) : null,
            Thrown: eachKnown ? thrown : null);
        return result with { Reading = reading };
    }

    private bool Applies(Note note) => note.When?.Holds(this) != false;

    private string Fill(LocalText text) => text.Fill(formula => formula.Read(this));

    private Cast Roll(Throw dice, int wave)
    {
        int count = dice.Count is null ? 1 : Math.Clamp(dice.Count.Read(this), 0, MaxDice);
        if (dice.Tens is { } tens)
            return new Cast(count, count == 0 ? [] : Percentile(Math.Clamp(tens.Read(this), 0, MaxTens), wave), false, []);
        // Those that other dice called for are few, and keep everyone in suspense.
        if (_source.Typed && wave == 0 && OnlyCounted(dice.Id))
            return new Cast(count, [], true, []);

        List<Rolled> all = [];
        List<string> notes = [];
        for (int i = 1; i <= count; i++)
        {
            string text = (dice.Name, count) switch
            {
                (null, 1) => Texts.Say($"Lance le dé."),
                (null, _) => Texts.Say($"Lance le dé {i} sur {count}."),
                (_, 1) => Texts.Say($"{dice.Name} : lance le dé."),
                _ => Texts.Say($"{dice.Name} : lance le dé {i} sur {count}."),
            };
            int face = _source.Next(text, dice.Die);
            bool again = Shows(dice.Again, face);
            if (!dice.Doubles || !again)
            {
                all.Add(new Rolled(face, Shows(dice.Zero, face) ? 0 : face, wave));
                // Each one that is added may call for another.
                for (int more = 1; again && !dice.Doubles && more <= MaxRethrows; more++)
                {
                    face = _source.Next(Texts.Say($"Relance ce dé."), dice.Die);
                    all.Add(new Rolled(face, face, wave + more, Added: true));
                    again = Shows(dice.Again, face);
                }
                continue;
            }
            int factor = 1;
            for (int more = 1; again && more <= MaxRethrows; more++)
            {
                all.Add(new Rolled(face, null, wave + more - 1, Added: more > 1));
                factor *= 2;
                face = _source.Next(Texts.Say($"Relance : le résultat comptera {factor} fois."), dice.Die);
                again = Shows(dice.Again, face);
                if (!again || more == MaxRethrows || factor > NoLimit)
                {
                    all.Add(new Rolled(face, face * factor, wave + more, Added: true));
                    notes.Add(Texts.Say($"{face} compte {factor} fois."));
                    break;
                }
            }
        }
        return new Cast(count, all, false, notes);
    }

    /// <summary>One more tens die for each: every one of them gives a result.</summary>
    private List<Rolled> Percentile(int tens, int wave)
    {
        // Whoever throws real dice has already kept the right one.
        if (_source.Typed || tens == 0)
        {
            int value = _source.Next(Texts.Say($"Quel est le résultat des dés ?"), 100);
            return [new Rolled(value, value, wave)];
        }
        int units = _source.Next("", 10) % 10;
        return [.. Enumerable.Range(0, 1 + tens).Select(_ =>
        {
            int value = _source.Next("", 10) % 10 * 10 + units;
            value = value == 0 ? 100 : value;
            return new Rolled(value, value, wave);
        })];
    }

    private bool Shows(Formula? condition, int face)
    {
        _face = face;
        return condition?.Holds(this) == true;
    }

    private void Draw(Throw dice, Cast cast, List<Die> drawn, List<ThrownDie> thrown)
    {
        if (cast.Counted || cast.Dice.Count == 0)
            return;
        RollTone ToneOf(int face) => Shows(dice.Good, face) ? RollTone.Good : Shows(dice.Bad, face) ? RollTone.Bad : RollTone.Neutral;
        if (dice.Die == 100)
        {
            // A percentage is two dice: 7 is "00" and "7", 100 is "00" and "0". Alone, the total already tells it.
            if (cast.Dice.Count > 1)
                drawn.AddRange(cast.Dice.Select(die => new Die(die.Face, ToneOf(die.Face), dice.Accent)));
            foreach ((Rolled die, int rank) in cast.Dice.Select((die, rank) => (die, rank)))
            {
                thrown.Add(new ThrownDie(100, die.Face % 100 / 10 * 10, ToneOf(die.Face), die.Wave, dice.Accent));
                // Added tens share the same units.
                if (dice.Tens is null || rank == cast.Dice.Count - 1)
                    thrown.Add(new ThrownDie(10, die.Face % 10 == 0 ? 10 : die.Face % 10, Wave: die.Wave, Risk: dice.Accent));
            }
            return;
        }
        foreach (Rolled die in cast.Dice)
        {
            RollTone tone = ToneOf(die.Face);
            // A ten-sided die has a zero, which is only worth ten when it is no bad news.
            drawn.Add(new Die(dice.Die == 10 && die.Face == 10 && tone == RollTone.Bad ? 0 : die.Face, tone, dice.Accent));
            thrown.Add(new ThrownDie(dice.Die, die.Face, tone, die.Wave, dice.Accent));
        }
    }

    /// <summary>Nobody wants to type twelve dice one by one when only the number of hits matters.</summary>
    private bool OnlyCounted(string dice) => !PackFile.FormulasOf(_dice).Concat((input.Roll?.Gives ?? []).Values)
        .Concat(_rules.SelectMany(one => one.Rule.Notes ?? []).SelectMany(PackFile.FormulasOf))
        .SelectMany(formula => formula.Mentions).Any(mention => mention.Kind == Formula.MentionKind.Dice && mention.Name == dice && mention.Whole);

    public decimal Value(string name)
    {
        if (name == Names.Face)
            return _face;
        if (_known.TryGetValue(name, out decimal known))
            return known;
        return _known[name] = name switch
        {
            Names.Base => input.Base + Added(name),
            Names.Score => _dice.Score?.Value.Read(this) ?? Value(Names.Base),
            Names.Asked => input.Difficulty is null ? 0 : 1,
            Names.Difficulty => input.Difficulty is { } asked ? asked + Added(name) : 0,
            Names.Limit => input.Limit ?? NoLimit,
            Names.Limited => input.Limit is null ? 0 : 1,
            Names.Rethrown => before is null ? 0 : 1,
            _ when _dice.Settings?.TryGetValue(name, out Formula? setting) == true =>
                (input.Roll?.Set?.GetValueOrDefault(name) ?? setting).Exactly(this) + Added(name),
            _ when _dice.Choices?.Find(choice => choice.Id == name) is { } choice => Decide(choice),
            _ when _dice.Values?.TryGetValue(name, out Formula? formula) == true =>
                before is not null && before.Kept.TryGetValue(name, out decimal kept) ? kept : formula.Exactly(this),
            _ => sheet.Value(name),
        };
    }

    /// <summary>What the rules add to it.</summary>
    private decimal Added(string name) => _rules.Sum(one => one.Rule.Add?.GetValueOrDefault(name)?.Exactly(sheet) ?? 0);

    private (int Min, int Max) BoundsOf(Choice choice)
    {
        if (choice.Type == ChoiceType.Check)
            return (0, 1);
        int min = choice.Min?.Read(this) ?? (choice.Type == ChoiceType.Pick ? -NoLimit : 0);
        return (min, Math.Max(min, choice.Max?.Read(this) ?? (choice.Type == ChoiceType.Pick ? NoLimit : MaxDice)));
    }

    private int Decide(Choice choice)
    {
        (int min, int max) = BoundsOf(choice);
        int value;
        if (ChoicesOffered.Contains(choice) && input.Chosen.Values?.TryGetValue(choice.Id, out int chosen) == true
            && (choice.Type != ChoiceType.Pick || choice.Options!.Exists(option => option.Value.Read(this) == chosen)))
            value = chosen;
        else if (RankOf(choice) is { } rank)
            value = choice.Options![rank].Value.Read(this);
        else
        {
            Formula? start = _rules.Select(one => one.Rule.Start?.GetValueOrDefault(choice.Id)).FirstOrDefault(one => one is not null);
            value = (start?.Read(sheet) ?? choice.Start?.Read(this) ?? 0) + LinesOf(choice).Sum(line => line.Ticked ? line.Value ?? 0 : 0);
        }
        return Math.Clamp(value, min, max);
    }

    /// <summary>The option taken by its place, or null.</summary>
    private int? RankOf(Choice choice) => choice.Options is not { } options ? null
        : input.Chosen.Options?.TryGetValue(choice.Id, out int rank) == true && rank >= 0 && rank < options.Count ? rank
        : choice.Usual;

    private int? OptionOf(Choice choice, int value, int[] options)
    {
        if (input.Chosen.Values?.ContainsKey(choice.Id) != true && RankOf(choice) is { } rank)
            return rank;
        int place = choice.Type == ChoiceType.Pick ? Array.IndexOf(options, value) : -1;
        return place < 0 ? null : place;
    }

    /// <summary>The lines of the sheet that go with what is rolled.</summary>
    private IReadOnlyList<PreparedLine> LinesOf(Choice choice)
    {
        if (choice.From is not { } source)
            return [];
        string? detail = pack.Lists?.Find(list => list.Id == source.List)?.Fields?.Find(field => field.Type == EntryFieldType.Text && field.Id != source.Only)?.Id;
        IReadOnlyList<string> ticked = input.Chosen.Lines?.GetValueOrDefault(choice.Id) ?? [];
        return [.. from entry in input.Lists.GetValueOrDefault(source.List) ?? []
            where input.Picks.Contains(entry.Values.GetValueOrDefault(source.Trait) ?? "")
            let value = source.Value is null ? (int?)null : int.TryParse(entry.Values.GetValueOrDefault(source.Value), out int number) ? number : 0
            where value is not 0
            select new PreparedLine(
                entry.Id, entry.Name, value, value is not null && ticked.Contains(entry.Id),
                source.Only is null ? "" : entry.Values.GetValueOrDefault(source.Only) ?? "",
                detail is null ? "" : entry.Values.GetValueOrDefault(detail) ?? "")];
    }

    public int Full(string gauge) => sheet.Full(gauge);
    public bool Fresh(string gauge) => sheet.Fresh(gauge);
    public int Size(string dice) => _casts[dice].Size;
    public IReadOnlyList<int> Dice(string dice) => [.. _casts[dice].Dice.Where(die => die.Worth is not null).Select(die => die.Worth!.Value)];

    public int Count(string dice, string comparison, decimal than, bool firstOnly)
    {
        Cast cast = _casts[dice];
        bool Fitting(int face) => Formula.Compare(face, comparison, than);
        if (!cast.Counted)
            return cast.Dice.Count(die => (!firstOnly || !die.Added) && Fitting(die.Face));

        Throw thrown = _dice.Throws.Find(one => one.Id == dice)!;
        int[] faces = [.. Enumerable.Range(1, thrown.Die).Where(Fitting)];
        if (cast.Size == 0 || faces.Length == 0)
            return 0;
        string key = $"{firstOnly} {string.Join(' ', faces)}";
        if (cast.Counts.TryGetValue(key, out (int[] Faces, int Count) known))
            return known.Count;
        bool grows = Enumerable.Range(1, thrown.Die).Any(face => Shows(thrown.Again, face));
        if (faces.Length == thrown.Die && (!grows || firstOnly))
            return cast.Size;
        // The dice already counted for other faces cannot show these.
        int left = grows && !firstOnly ? MaxDice
            : cast.Size - (grows ? 0 : cast.Counts.Values.Where(other => !other.Faces.Intersect(faces).Any()).Select(other => other.Count).DefaultIfEmpty(0).Max());
        int count = 0;
        if (left > 0)
        {
            string question = Ask(faces, thrown.Die);
            string name = thrown.Name is null ? Texts.Say($"Dés") : $"{thrown.Name}";
            string text = cast.Counts.Count == 0 ? Texts.Say($"{name} à lancer : {cast.Size}. {question}") : Texts.Say($"{name} : {question}");
            count = _source.Count(text, left);
        }
        cast.Counts[key] = (faces, count);
        return count;
    }

    private static string Ask(int[] faces, int die) =>
        faces.Length == 1 ? Texts.Say($"Combien de {faces[0]} ?")
        : faces[^1] - faces[0] + 1 != faces.Length ? Texts.Say($"Combien de {string.Join(", ", faces)} ?")
        : faces[^1] == die ? Texts.Say($"Combien de {faces[0]} ou plus ?")
        : faces[0] == 1 ? Texts.Say($"Combien de {faces[^1]} ou moins ?")
        : Texts.Say($"Combien de {string.Join(", ", faces)} ?");

    /// <param name="Worth">Null when another die replaced it.</param>
    /// <param name="Added">Whether another die called for it.</param>
    private sealed record Rolled(int Face, int? Worth, int Wave, bool Added = false);

    /// <param name="Size">How many dice, without those that others called for.</param>
    /// <param name="Counted">Real dice, of which only the number of each kind is known.</param>
    private sealed record Cast(int Size, List<Rolled> Dice, bool Counted, List<string> Notes)
    {
        public Dictionary<string, (int[] Faces, int Count)> Counts { get; } = [];
    }

    /// <summary>The faces, from the generator or from the table.</summary>
    private sealed class Source(IReadOnlyList<int>? typed, Random random)
    {
        private readonly List<int> _faces = [];

        public bool Typed => typed is not null;
        public IReadOnlyList<int> Faces => _faces;

        public int Next(string text, int die) => Take(text, 1, die, die);
        public int Count(string text, int max) => Take(text, 0, max, null);

        private int Take(string text, int min, int max, int? die)
        {
            int face = typed is null
                ? random.Next(min, max + 1)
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
