namespace Viginti.Rules;

/// <param name="Value">The points, the rank of the level, or the boxes ticked.</param>
/// <param name="Max">Null for that of the pack, or when there is none.</param>
/// <param name="Counts">How many wounds of each level.</param>
/// <param name="Fresh">A box was just ticked, and its player has not said yet that the effect is over.</param>
public sealed record GaugeState(int Value, int? Max = null, IReadOnlyList<int>? Counts = null, bool Fresh = false);

/// <summary>What was written on a sheet. Only what differs from the pack.</summary>
/// <param name="Kind">Null for the first one.</param>
/// <param name="Adjustments">What the player added to the traits and to the maximums that follow a formula.</param>
public sealed record Written(
    string? Kind, IReadOnlyDictionary<string, int> Traits, IReadOnlyDictionary<string, GaugeState> Gauges,
    IReadOnlyDictionary<string, int> Adjustments, IReadOnlyDictionary<string, int> Team)
{
    private static readonly Dictionary<string, int> Nothing = [];

    /// <summary>For whoever throws dice without any sheet.</summary>
    public static readonly Written Empty = new(null, Nothing, new Dictionary<string, GaugeState>(), Nothing, Nothing);
}

/// <summary>A sheet with every value filled in. The pack was checked: no formula turns in circles.</summary>
public sealed class SheetValues(SystemPack pack, Written written) : IScope
{
    private const int MaxPoints = 10_000;
    private const int MaxWounds = 99;

    private readonly Dictionary<string, int> _traits = [];
    private readonly Dictionary<string, GaugeState> _gauges = [];
    private int? _penalty;

    public Kind? Kind { get; } = pack.Kinds?.Options.Find(kind => kind.Id == written.Kind) ?? pack.Kinds?.Options[0];

    public IReadOnlyDictionary<string, int> Traits => pack.AllTraits.ToDictionary(trait => trait.Id, trait => TraitOf(trait.Id)!.Value);

    public IReadOnlyDictionary<string, GaugeState> Gauges => pack.Gauges.ToDictionary(gauge => gauge.Id, StateOf);

    /// <summary>What the gauges add to the rolls of the games that count it.</summary>
    public int Penalty => _penalty ??= pack.Gauges.Sum(gauge =>
    {
        GaugeState state = StateOf(gauge);
        return gauge.Type switch
        {
            GaugeType.Levels => gauge.Levels![state.Value].Penalty,
            GaugeType.Wounds => gauge.Levels!.Select((level, i) => level.Penalty * state.Counts![i]).Sum(),
            _ => gauge.Penalty?.Read(this) ?? 0,
        };
    });

    public int MaxOf(TraitGroup group, string traitId) => Kind?.Max?.TryGetValue(traitId, out int max) == true ? max : group.Max;

    /// <summary>Without what the player added.</summary>
    public int ComputedTrait(Trait trait) => trait.Start!.Read(this);

    /// <summary>Without what the player added.</summary>
    public int ComputedMax(Gauge gauge) => Math.Clamp(gauge.Max!.Read(this), 1, gauge.Limit ?? MaxPoints);

    /// <summary>Null when there is no such trait.</summary>
    public int? TraitOf(string id)
    {
        if (_traits.TryGetValue(id, out int known))
            return known;
        foreach (TraitGroup group in pack.Traits)
        {
            if (group.Traits.Find(one => one.Id == id) is not { } trait)
                continue;
            long value = trait.IsComputed ? (long)ComputedTrait(trait) + written.Adjustments.GetValueOrDefault(id)
                : written.Traits.TryGetValue(id, out int own) ? own : trait.Start?.Number ?? group.Start;
            return _traits[id] = (int)Math.Clamp(value, group.Min, MaxOf(group, id));
        }
        return null;
    }

    public GaugeState StateOf(Gauge gauge)
    {
        if (_gauges.TryGetValue(gauge.Id, out GaugeState? known))
            return known;
        return _gauges[gauge.Id] = Complete(gauge, written.Gauges.GetValueOrDefault(gauge.Id) ?? new GaugeState(
            Kind?.Start?.TryGetValue(gauge.Id, out int start) == true ? start : gauge.Start?.Read(this) ?? 0));
    }

    /// <summary>Also fits what an older version of the pack left there.</summary>
    public GaugeState Complete(Gauge gauge, GaugeState state)
    {
        int levels = gauge.Levels?.Count ?? 0;
        switch (gauge.Type)
        {
            case GaugeType.Levels:
                return new GaugeState(Math.Clamp(state.Value, 0, levels - 1));
            case GaugeType.Wounds:
                return new GaugeState(0, null, [.. Enumerable.Range(0, levels).Select(i => Math.Clamp(state.Counts?.ElementAtOrDefault(i) ?? 0, 0, MaxWounds))]);
        }
        if (gauge.Max is null)
            return new GaugeState(Math.Clamp(state.Value, 0, MaxPoints));
        int max = gauge.IsComputed
            ? (int)Math.Clamp((long)ComputedMax(gauge) + written.Adjustments.GetValueOrDefault(gauge.Id), 1, gauge.Limit ?? MaxPoints)
            : Math.Clamp(state.Max ?? gauge.Max.Number!.Value, 1, gauge.Limit ?? MaxPoints);
        // Whoever was in full health still is when the maximum follows the sheet.
        int value = gauge is { IsComputed: true, Type: GaugeType.Points } && state.Value == state.Max ? max : Math.Clamp(state.Value, 0, max);
        return new GaugeState(value, max, Fresh: gauge.Fresh is not null && state.Fresh && value > 0);
    }

    public decimal Value(string name) =>
        TraitOf(name)
        ?? (pack.Gauges.Find(gauge => gauge.Id == name) is { } found ? StateOf(found) switch
        {
            { Counts: { } counts } => counts.Sum(),
            { Value: var value } => value,
        } : name == Names.Penalty ? Penalty : written.Team.GetValueOrDefault(name));

    public int Full(string gauge) => pack.Gauges.Find(one => one.Id == gauge) is not { } found ? 0
        : found.Type == GaugeType.Levels ? found.Levels!.Count - 1 : StateOf(found).Max ?? MaxPoints;

    public bool Fresh(string gauge) => pack.Gauges.Find(one => one.Id == gauge) is { } found && StateOf(found).Fresh;

    public int Count(string dice, string comparison, decimal than, bool firstOnly) => throw new InvalidOperationException();
    public IReadOnlyList<int> Dice(string dice) => throw new InvalidOperationException();
    public int Size(string dice) => throw new InvalidOperationException();
}

/// <summary>The same with a few more names.</summary>
public sealed class ScopeWith(IScope scope, IReadOnlyDictionary<string, int> more) : IScope
{
    public decimal Value(string name) => more.TryGetValue(name, out int value) ? value : scope.Value(name);
    public int Full(string gauge) => scope.Full(gauge);
    public bool Fresh(string gauge) => scope.Fresh(gauge);
    public int Count(string dice, string comparison, decimal than, bool firstOnly) => scope.Count(dice, comparison, than, firstOnly);
    public IReadOnlyList<int> Dice(string dice) => scope.Dice(dice);
    public int Size(string dice) => scope.Size(dice);
}

/// <summary>What the formulas find besides what the pack names.</summary>
public static class Names
{
    public const string Penalty = "penalty";
    public const string Base = "base";
    public const string Score = "score";
    public const string Asked = "asked";
    public const string Difficulty = "difficulty";
    public const string Limit = "limit";
    public const string Limited = "limited";
    public const string Rethrown = "rethrown";
    public const string Face = "face";
    public const string Blow = "blow";
    public const string Resists = "resists";

    public static readonly IReadOnlySet<string> All = new HashSet<string>
    {
        Penalty, Base, Score, Asked, Difficulty, Limit, Limited, Rethrown, Face, Blow, Resists,
    };
}
