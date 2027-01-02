namespace Viginti.Rules;

/// <summary>Follows the names used by the formulas: they must exist, not turn in circles, and not look at dice before they are thrown.</summary>
/// <param name="dice">Null for the formulas that only know the sheet.</param>
internal sealed class PackNames(SystemPack pack, DiceMethod? dice)
{
    /// <summary>For each name, the dice that it looks at. Null while it is being followed.</summary>
    private readonly Dictionary<string, HashSet<string>?> _seen = [];

    /// <summary>How many names each one goes through at most, down to those that are simply written.</summary>
    private readonly Dictionary<string, int> _depths = [];

    private const int MaxDepth = 30;
    private int _deepest;

    /// <param name="thrown">The dice that can be looked at. Null for all of them.</param>
    /// <param name="more">Names that only exist there.</param>
    public void Check(Formula? formula, string place, IReadOnlyCollection<string>? thrown = null, params string[] more)
    {
        if (formula is null)
            return;
        PackFile.Require(formula.Problem is null, place, formula.Problem ?? "");
        foreach (string id in Follow(formula, place, more))
            PackFile.Require(thrown?.Contains(id) != false, place, Texts.Say($"« {id} » n’est pas encore lancé"));
    }

    public void Check(string name, string place) => Follow(name, place);

    private HashSet<string> Follow(Formula formula, string place, params string[] more)
    {
        PackFile.Require(formula.Problem is null, place, formula.Problem ?? "");
        HashSet<string> used = [];
        foreach (Formula.Mention mention in formula.Mentions)
        {
            if (mention.Kind == Formula.MentionKind.Dice)
            {
                PackFile.Require(dice?.Throws.Exists(one => one.Id == mention.Name) == true, place, PackFile.Unknown(mention.Name));
                used.Add(mention.Name);
            }
            else if (mention.Kind == Formula.MentionKind.Gauge)
            {
                PackFile.Require(pack.Gauges.Exists(gauge => gauge.Id == mention.Name), place, PackFile.Unknown(mention.Name));
                Follow(mention.Name, place);
            }
            else if (!more.Contains(mention.Name))
                used.UnionWith(Follow(mention.Name, place));
        }
        return used;
    }

    private HashSet<string> Follow(string name, string place)
    {
        if (_seen.TryGetValue(name, out HashSet<string>? known))
        {
            PackFile.Require(known is not null, place, Texts.Say($"« {name} » dépend de lui-même"));
            _deepest = Math.Max(_deepest, _depths[name]);
            return known!;
        }
        _seen[name] = null;
        int before = _deepest;
        _deepest = 0;
        HashSet<string> used = [];
        foreach (Formula formula in Inside(name) ?? throw Missing(name, place))
            used.UnionWith(Follow(formula, place));
        if (name == Names.Penalty)
        {
            foreach (Gauge gauge in pack.Gauges)
                Follow(gauge.Id, place);
        }
        // Beyond, working them out could stop the whole application.
        PackFile.Require(++_deepest <= MaxDepth, place, Texts.Say($"trop de calculs se suivent"));
        _depths[name] = _deepest;
        _deepest = Math.Max(_deepest, before);
        return _seen[name] = used;
    }

    private static PackException Missing(string name, string place) => new(Texts.Say($"« {place} » : {PackFile.Unknown(name)}."));

    /// <summary>The formulas behind a name, or null when nothing is called so.</summary>
    private IEnumerable<Formula>? Inside(string name)
    {
        if (pack.AllTraits.FirstOrDefault(trait => trait.Id == name) is { } trait)
            return Some(trait.Start);
        if (pack.Gauges.Find(gauge => gauge.Id == name) is { } gauge)
            return Some(gauge.Start, gauge.Max);
        if (name == Names.Penalty)
            return pack.Gauges.Select(one => one.Penalty).OfType<Formula>();
        if (pack.TeamGauges?.Exists(one => one.Id == name) == true)
            return [];
        if (dice is null)
            return null;
        if (name == Names.Score)
            return Some(dice.Score?.Value);
        if (name is Names.Base or Names.Asked or Names.Difficulty or Names.Limit or Names.Limited or Names.Rethrown)
            return [];
        if (dice.Settings?.TryGetValue(name, out Formula? setting) == true)
            return [setting];
        if (dice.Choices?.Find(choice => choice.Id == name) is { } choice)
            return Some(choice.Start, choice.Min, choice.Max).Concat((choice.Options ?? []).Select(option => option.Value));
        return dice.Values?.TryGetValue(name, out Formula? value) == true ? [value] : null;
    }

    private static IEnumerable<Formula> Some(params Formula?[] formulas) => formulas.OfType<Formula>();
}
