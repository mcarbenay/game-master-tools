using Viginti.Rules;
using Xunit;

namespace GameMaster.Server.Tests;

/// <summary>With real dice, whose faces are known, and the packs of Viginti. The dice of the application are read the same way.</summary>
public sealed class DiceTests
{
    private static readonly SystemPack ArsMagica = Pack("ars-magica");
    private static readonly SystemPack Cthulhu = Pack("cthulhu");
    private static readonly SystemPack Shadowrun = Pack("shadowrun");
    private static readonly SystemPack Anarchy = Pack("shadowrun-anarchy");

    [Theory]
    [InlineData("7", "12", RollTone.Neutral)]
    [InlineData("1 4", "13", RollTone.Neutral)] // 4 counts twice
    [InlineData("1 1 3", "17", RollTone.Neutral)] // 3 counts four times
    [InlineData("1 10", "25", RollTone.Neutral)] // after a 1, the zero is a ten
    [InlineData("10 5", "5", RollTone.Neutral)] // no botch: the die counts for nothing
    [InlineData("10 10", "Désastre", RollTone.Disaster)]
    public void Reads_a_stress_die(string faces, string total, RollTone tone) => Check(ArsMagica, "stress", 5, null, faces, total, tone);

    [Fact]
    public void Looks_for_a_botch_with_every_botch_die()
    {
        (RollResult? result, NeededDie? next) = Throw(ArsMagica, "stress", 5, [10, 2], chosen: [("botch-dice", 3)]);
        Assert.Null(result);
        Assert.Equal((1, 10, 10), (next!.Min, next.Max, next.Die));
        Assert.Equal("Désastre, 2 fois", Read(ArsMagica, "stress", 5, [10, 2, 10, 10], chosen: [("botch-dice", 3)]).Verdict);
    }

    [Fact]
    public void A_simple_die_has_no_surprise_and_its_zero_is_ten()
    {
        Check(ArsMagica, "simple", 2, null, "10", "12", RollTone.Neutral);
        Check(ArsMagica, "simple", 2, 3, "1", "3", RollTone.Good);
        Check(ArsMagica, "simple", 2, 4, "1", "3", RollTone.Bad);
    }

    [Fact]
    public void Every_die_can_be_shown()
    {
        Reading pool = Read(Shadowrun, "pool", 12, null, difficulty: 2);
        Assert.Equal(pool.Faces, pool.Dice!.Select(die => die.Face));
        Assert.Equal(pool.Total, $"{pool.Dice!.Count(die => die.Tone == RollTone.Good)}");
        Assert.EndsWith("Jet demandé par le MJ.", pool.Note);
        // With real dice, only the number of hits is known.
        Assert.Null(Read(Shadowrun, "pool", 12, [3, 1]).Dice);

        Reading stress = Read(ArsMagica, "stress", 5, [1, 4]);
        Assert.Equal([new Die(1, RollTone.Good), new Die(4)], stress.Dice!);
        Assert.StartsWith("Dés : 8, score : 5.", stress.Note);
        Assert.Equal(0, Read(ArsMagica, "stress", 5, [10, 5]).Dice![0].Face);

        Assert.Null(Read(Cthulhu, "percentile", 50, null).Dice);
        Reading bonus = Read(Cthulhu, "percentile", 50, null, chosen: [("bonus-dice", 1)]);
        Assert.Equal(bonus.Total, $"{bonus.Dice!.Min(die => die.Face)}");
    }

    [Fact]
    public void Every_die_can_roll_on_the_shared_screen()
    {
        // A 1 calls for another die, and the zero of a stress die for all its botch dice at once.
        Assert.Equal(
            [new(10, 1, RollTone.Good), new(10, 1, RollTone.Good, 1), new(10, 3, Wave: 2)],
            Read(ArsMagica, "stress", 5, [1, 1, 3]).Thrown!);
        Assert.Equal(
            [new(10, 10, RollTone.Bad), new(10, 2, Wave: 1), new(10, 10, RollTone.Bad, 1)],
            Read(ArsMagica, "stress", 5, [10, 2, 10], chosen: [("botch-dice", 2)]).Thrown!);

        // A percentage is two dice: 7 is "00" and "7", 100 is "00" and "0".
        Assert.Equal([new(100, 0), new(10, 7)], Read(Cthulhu, "percentile", 50, [7]).Thrown!);
        Assert.Equal([new(100, 0), new(10, 10)], Read(Cthulhu, "percentile", 50, [100]).Thrown!);
        Assert.Equal([100, 100, 100, 10], Read(Cthulhu, "percentile", 50, null, chosen: [("bonus-dice", -2)]).Thrown!.Select(die => die.Sides));

        Reading pool = Read(Shadowrun, "pool", 50, null, chosen: [("all-out", 1)]);
        Assert.Equal(50, pool.Thrown!.Count(die => die.Wave == 0));
        Assert.Equal(pool.Thrown!.Count(die => die.Face == 6), pool.Thrown!.Count(die => die.Wave > 0));
        Assert.Null(Read(Shadowrun, "pool", 12, [3, 1]).Thrown);
    }

    [Fact]
    public void Divides_the_total_and_rounds_down() =>
        Assert.Equal("7", Read(ArsMagica, "stress", 12, [3], set: new() { ["divide"] = 2 }).Total);

    [Theory]
    [InlineData(60, null, "60", "Réussite", RollTone.Good)]
    [InlineData(60, null, "30", "Réussite majeure", RollTone.Good)]
    [InlineData(60, null, "12", "Réussite extrême", RollTone.Good)]
    [InlineData(60, null, "61", "Raté", RollTone.Bad)]
    [InlineData(60, 2, "31", "Raté", RollTone.Bad)] // a hard success was asked for
    [InlineData(3, 5, "1", "Réussite critique", RollTone.Good)]
    [InlineData(60, null, "96", "Raté", RollTone.Bad)]
    [InlineData(60, 2, "96", "Maladresse", RollTone.Disaster)] // 30 was needed: below 50
    [InlineData(99, null, "100", "Maladresse", RollTone.Disaster)]
    public void Reads_a_percentile_roll(int score, int? difficulty, string face, string verdict, RollTone tone) =>
        Assert.Equal(verdict, Check(Cthulhu, "percentile", score, difficulty, face, face, tone).Verdict);

    [Theory]
    [InlineData(10, null, null, "4 2", "4", "4 succès", RollTone.Good)]
    [InlineData(10, 3, null, "4 2", "3", "3 succès", RollTone.Good)]
    [InlineData(10, null, 5, "4 2", "4", "Raté (4 succès)", RollTone.Bad)]
    [InlineData(6, null, null, "1 3", "1", "Un succès", RollTone.Good)] // half is not more than half
    [InlineData(6, null, null, "1 4", "1", "Un succès. Complication", RollTone.Good)]
    [InlineData(6, null, null, "0 4", "0", "Complication critique", RollTone.Disaster)]
    [InlineData(6, null, null, "0 0", "0", "Aucun succès", RollTone.Bad)]
    public void Counts_hits(int pool, int? limit, int? difficulty, string typed, string total, string verdict, RollTone tone)
    {
        Reading reading = Read(Shadowrun, "pool", pool, Numbers(typed), difficulty, limit);
        Assert.Equal((total, verdict, tone), (reading.Total, reading.Verdict, reading.Tone));
    }

    [Theory]
    [InlineData(0, null, "2 2 0", "6", "6 succès", RollTone.Good)] // risk dice count twice
    [InlineData(0, 6, "2 2 1", "6", "Réussi (6 succès). Complication mineure", RollTone.Good)]
    [InlineData(1, 6, "2 2 2", "6", "Réussi (6 succès). Complication mineure", RollTone.Good)]
    [InlineData(2, 6, "2 2 2", "6", "Réussi (6 succès)", RollTone.Good)]
    [InlineData(0, 6, "0 0 2", "0", "Raté (0 succès). Complication critique", RollTone.Bad)]
    [InlineData(0, 2, "4 1 4", "6", "Désastre", RollTone.Disaster)] // whatever the hits
    [InlineData(0, null, "4 0 6", "4", "Désastre", RollTone.Disaster)]
    [InlineData(9, null, "4 0 6", "4", "Désastre", RollTone.Disaster)] // at most three are ignored
    public void Reads_risk_dice(int reduction, int? difficulty, string typed, string total, string verdict, RollTone tone)
    {
        Reading reading = Read(Anarchy, "pool", 11, Numbers(typed), difficulty, chosen: [("risk", 7), ("reduction", reduction)]);
        Assert.Equal((total, verdict, tone), (reading.Total, reading.Verdict, reading.Tone));
    }

    [Fact]
    public void Real_risk_dice_are_asked_for_apart()
    {
        NeededDie? Next(int pool, int risk, RollResult? before, params int[] typed) =>
            Throw(Anarchy, "pool", pool, typed, before: before, chosen: [("risk", risk), ("advantage", 1)]).Next;
        Assert.Equal((0, 4), (Next(6, 2, null)!.Min, Next(6, 2, null)!.Max));
        Assert.Equal("Dés ordinaires à lancer : 4. Combien de 4 ou plus ?", Next(6, 2, null)!.Text);
        Assert.Equal(2, Next(6, 2, null, 1)!.Max);
        Assert.Equal(1, Next(6, 2, null, 1, 1)!.Max);
        Assert.Null(Next(6, 2, null, 1, 2)); // both hit: no 1 to look for
        RollResult first = Throw(Anarchy, "pool", 6, [1, 0, 1], chosen: [("risk", 2), ("advantage", 1)]).Result!;
        Assert.Null(Next(6, 2, first, 1, 0)); // thrown again: the complications are known
        Assert.StartsWith("Dés de risque", Next(2, 9, null)!.Text); // no more than the pool
    }

    [Fact]
    public void Advantages_move_the_hits_and_each_risk_die_is_told()
    {
        foreach ((int advantage, int hitOn) in new[] { (-1, 6), (0, 5), (1, 4) })
        {
            Reading reading = Read(Anarchy, "pool", 60, null, chosen: [("risk", 20), ("advantage", advantage)]);
            Assert.Equal(20, reading.Thrown!.Count(die => die.Risk));
            Assert.Equal($"{reading.Dice!.Where(die => die.Face >= hitOn).Sum(die => die.Risk ? 2 : 1)}", reading.Total);
            Assert.Equal(reading.Dice!.Count(die => die.Risk && die.Face == 1), reading.Dice!.Count(die => die.Tone == RollTone.Bad));
        }
    }

    [Fact]
    public void Dice_thrown_again_bring_no_other_complication()
    {
        RollResult first = Throw(Anarchy, "pool", 60, [0, 0], chosen: [("risk", 60)]).Result!;
        Reading reading = Throw(Anarchy, "pool", 60, null, before: first, chosen: [("risk", 60), ("reduction", 1)]).Result!.Reading;
        Assert.DoesNotContain("omplication", reading.Verdict);
        Assert.DoesNotContain("ignorées", reading.Note);
        Assert.DoesNotContain(reading.Dice!, die => die.Tone == RollTone.Bad);
    }

    [Fact]
    public void A_face_that_does_not_exist_is_refused() =>
        Assert.Throws<ArgumentException>(() => Read(ArsMagica, "simple", 0, [11]));

    [Fact]
    public void Bonus_dice_help_and_penalty_dice_hinder()
    {
        double Average(int bonusDice) => Enumerable.Range(0, 2000).Average(_ =>
            int.Parse(Read(Cthulhu, "percentile", 50, null, chosen: [("bonus-dice", bonusDice)]).Total));
        Assert.InRange(Average(0), 46, 55);
        Assert.InRange(Average(2), 22, 32);
        Assert.InRange(Average(-2), 69, 79);
    }

    [Fact]
    public void Dice_of_the_application_hit_one_time_in_three_and_more_when_they_explode()
    {
        double Average(int allOut) => Enumerable.Range(0, 2000).Average(_ =>
            int.Parse(Read(Shadowrun, "pool", 12, null, limit: 99, chosen: [("all-out", allOut)]).Total));
        Assert.InRange(Average(0), 3.8, 4.2);
        Assert.InRange(Average(1), 4.5, 5.1);
    }

    private static Reading Check(SystemPack pack, string dice, int score, int? difficulty, string faces, string total, RollTone tone)
    {
        Reading reading = Read(pack, dice, score, Numbers(faces), difficulty);
        Assert.Equal((total, tone), (reading.Total, reading.Tone));
        return reading;
    }

    private static Reading Read(
        SystemPack pack, string dice, int score, int[]? typed, int? difficulty = null, int? limit = null, (string Id, int Value)[]? chosen = null,
        Dictionary<string, Formula>? set = null) => Throw(pack, dice, score, typed, difficulty, limit, chosen, set).Result!.Reading;

    private static (RollResult? Result, NeededDie? Next) Throw(
        SystemPack pack, string dice, int score, int[]? typed, int? difficulty = null, int? limit = null, (string Id, int Value)[]? chosen = null,
        Dictionary<string, Formula>? set = null, RollResult? before = null)
    {
        RollInput input = new(
            pack.Dice[dice], new Roll("essai", new LocalText("Essai", "Try"), dice, [], Set: set), score, [], limit, difficulty,
            new Chosen((chosen ?? []).ToDictionary(one => one.Id, one => one.Value)), new Dictionary<string, IReadOnlyList<SheetEntry>>());
        return new DiceRoll(pack, new SheetValues(pack, Written.Empty), input, before).Throw(typed);
    }

    private static SystemPack Pack(string id) => PackFile.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Packs", $"{id}.json")));

    private static int[] Numbers(string text) => [.. text.Split(' ').Select(int.Parse)];
}
