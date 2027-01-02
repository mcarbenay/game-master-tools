using GameMaster.Server.Characters;
using Xunit;

namespace GameMaster.Server.Tests;

/// <summary>With real dice, whose faces are known. The dice of the application are read the same way.</summary>
public sealed class DiceTests
{
    private static readonly LocalText Name = new("Dé", "Die");
    private static readonly DiceMethod Stress = new(Name, ReadingMethod.Sum, 10, DoubleOn: 1, BotchOn: 10);
    private static readonly DiceMethod Simple = new(Name, ReadingMethod.Sum, 10);
    private static readonly DiceMethod Percentile = new(
        Name, ReadingMethod.Under, 100,
        Levels: [new(new("Réussite", ""), 1), new(new("Majeure", ""), 2), new(new("Extrême", ""), 5)],
        Critical: 1, Fumble: [new(100), new(96, 50)], BonusDice: 2);
    private static readonly DiceMethod Hits = new(Name, ReadingMethod.Pool, 6, HitOn: 5, GlitchOn: 1, ExplodeOn: 6);
    private static readonly DiceMethod Risky = new(Name, ReadingMethod.Pool, 6, HitOn: 5, Advantage: 1, Risk: new RiskDice(
        1, [new(new("Mineure", "")), new(new("Critique", "")), new(new("Désastre", ""), Fails: true)], [], MaxReduction: 3));

    [Theory]
    [InlineData("7", "12", RollTone.Neutral)]
    [InlineData("1 4", "13", RollTone.Neutral)] // 4 counts twice
    [InlineData("1 1 3", "17", RollTone.Neutral)] // 3 counts four times
    [InlineData("1 10", "25", RollTone.Neutral)] // after a 1, the zero is a ten
    [InlineData("10 5", "5", RollTone.Neutral)] // no botch: the die counts for nothing
    [InlineData("10 10", "Désastre", RollTone.Disaster)]
    public void Reads_a_stress_die(string faces, string total, RollTone tone) => Check(Stress, 5, null, faces, total, tone);

    [Fact]
    public void Looks_for_a_botch_with_every_botch_die()
    {
        (Reading? reading, NeededDie? next) = Dice.Throw(Stress, 5, 1, null, null, new RollOptions(BotchDice: 3), [10, 2]);
        Assert.Null(reading);
        Assert.Equal((1, 10, 10), (next!.Min, next.Max, next.Die));
        reading = Dice.Throw(Stress, 5, 1, null, null, new RollOptions(BotchDice: 3), [10, 2, 10, 10]).Result;
        Assert.Equal("Désastre, 2 fois", reading!.Verdict);
    }

    [Fact]
    public void A_simple_die_has_no_surprise_and_its_zero_is_ten()
    {
        Check(Simple, 2, null, "10", "12", RollTone.Neutral);
        Check(Simple, 2, 3, "1", "3", RollTone.Good);
        Check(Simple, 2, 4, "1", "3", RollTone.Bad);
    }

    [Fact]
    public void Every_die_can_be_shown()
    {
        Reading pool = Dice.Throw(Hits, 12, 1, null, 2, new RollOptions(), null).Result!;
        Assert.Equal(pool.Faces, pool.Dice!.Select(die => die.Face));
        Assert.Equal(pool.Total, $"{pool.Dice!.Count(die => die.Tone == RollTone.Good)}");
        Assert.EndsWith("Jet demandé par le MJ.", pool.Note);
        // With real dice, only the number of hits is known.
        Assert.Null(Dice.Throw(Hits, 12, 1, null, null, new RollOptions(), [3, 1]).Result!.Dice);

        Reading stress = Dice.Throw(Stress, 5, 1, null, null, new RollOptions(), [1, 4]).Result!;
        Assert.Equal([new Die(1, RollTone.Good), new Die(4)], stress.Dice!);
        Assert.StartsWith("Dés : 8, score : 5.", stress.Note);
        Assert.Equal(0, Dice.Throw(Stress, 5, 1, null, null, new RollOptions(), [10, 5]).Result!.Dice![0].Face);

        Assert.Null(Dice.Throw(Percentile, 50, 1, null, null, new RollOptions(), null).Result!.Dice);
        Reading bonus = Dice.Throw(Percentile, 50, 1, null, null, new RollOptions(BonusDice: 1), null).Result!;
        Assert.Equal(bonus.Total, $"{bonus.Dice!.Min(die => die.Face)}");
    }

    [Fact]
    public void Every_die_can_roll_on_the_shared_screen()
    {
        // A 1 calls for another die, and the zero of a stress die for all its botch dice at once.
        Assert.Equal(
            [new(10, 1, RollTone.Good), new(10, 1, RollTone.Good, 1), new(10, 3, Wave: 2)],
            Dice.Throw(Stress, 5, 1, null, null, new RollOptions(), [1, 1, 3]).Result!.Thrown!);
        Assert.Equal(
            [new(10, 10, RollTone.Bad), new(10, 2, Wave: 1), new(10, 10, RollTone.Bad, 1)],
            Dice.Throw(Stress, 5, 1, null, null, new RollOptions(BotchDice: 2), [10, 2, 10]).Result!.Thrown!);

        // A percentage is two dice: 7 is "00" and "7", 100 is "00" and "0".
        Assert.Equal([new(100, 0), new(10, 7)], Dice.Throw(Percentile, 50, 1, null, null, new RollOptions(), [7]).Result!.Thrown!);
        Assert.Equal([new(100, 0), new(10, 10)], Dice.Throw(Percentile, 50, 1, null, null, new RollOptions(), [100]).Result!.Thrown!);
        Reading penalty = Dice.Throw(Percentile, 50, 1, null, null, new RollOptions(BonusDice: -2), null).Result!;
        Assert.Equal([100, 100, 100, 10], penalty.Thrown!.Select(die => die.Sides));

        Reading pool = Dice.Throw(Hits, 50, 1, null, null, new RollOptions(AllOut: true), null).Result!;
        Assert.Equal(50, pool.Thrown!.Count(die => die.Wave == 0));
        Assert.Equal(pool.Thrown!.Count(die => die.Face == 6), pool.Thrown!.Count(die => die.Wave > 0));
        Assert.Null(Dice.Throw(Hits, 12, 1, null, null, new RollOptions(), [3, 1]).Result!.Thrown);
    }

    [Fact]
    public void Divides_the_total_and_rounds_down() =>
        Assert.Equal("7", Dice.Throw(Simple, 12, 2, null, null, new RollOptions(), [3]).Result!.Total);

    [Theory]
    [InlineData(60, null, "60", "Réussite", RollTone.Good)]
    [InlineData(60, null, "30", "Majeure", RollTone.Good)]
    [InlineData(60, null, "12", "Extrême", RollTone.Good)]
    [InlineData(60, null, "61", "Raté", RollTone.Bad)]
    [InlineData(60, 1, "31", "Raté", RollTone.Bad)] // a hard success was asked for
    [InlineData(3, 2, "1", "Réussite critique", RollTone.Good)]
    [InlineData(60, null, "96", "Raté", RollTone.Bad)]
    [InlineData(60, 1, "96", "Maladresse", RollTone.Disaster)] // 30 was needed: below 50
    [InlineData(99, null, "100", "Maladresse", RollTone.Disaster)]
    public void Reads_a_percentile_roll(int score, int? required, string face, string verdict, RollTone tone) =>
        Assert.Equal(verdict, Check(Percentile, score, required, face, face, tone).Verdict);

    [Theory]
    [InlineData(10, null, null, "4 2", "4", "4 succès", RollTone.Good)]
    [InlineData(10, 3, null, "4 2", "3", "3 succès", RollTone.Good)]
    [InlineData(10, null, 5, "4 2", "4", "Raté (4 succès)", RollTone.Bad)]
    [InlineData(6, null, null, "1 3", "1", "Un succès", RollTone.Good)] // half is not more than half
    [InlineData(6, null, null, "1 4", "1", "Un succès, avec une complication", RollTone.Good)]
    [InlineData(6, null, null, "0 4", "0", "Complication critique", RollTone.Disaster)]
    [InlineData(6, null, null, "0 0", "0", "Aucun succès", RollTone.Bad)]
    public void Counts_hits(int pool, int? limit, int? required, string typed, string total, string verdict, RollTone tone)
    {
        Reading reading = Dice.Throw(Hits, pool, 1, limit, required, new RollOptions(), Numbers(typed)).Result!;
        Assert.Equal((total, verdict, tone), (reading.Total, reading.Verdict, reading.Tone));
    }

    [Theory]
    [InlineData(0, null, "2 2 0", "6", "6 succès", RollTone.Good)] // risk dice count twice
    [InlineData(0, 6, "2 2 1", "6", "Réussi (6 succès). Mineure", RollTone.Good)]
    [InlineData(1, 6, "2 2 2", "6", "Réussi (6 succès). Mineure", RollTone.Good)]
    [InlineData(2, 6, "2 2 2", "6", "Réussi (6 succès)", RollTone.Good)]
    [InlineData(0, 6, "0 0 2", "0", "Raté (0 succès). Critique", RollTone.Bad)]
    [InlineData(0, 2, "4 1 4", "6", "Désastre", RollTone.Disaster)] // whatever the hits
    [InlineData(0, null, "4 0 6", "4", "Désastre", RollTone.Disaster)]
    [InlineData(9, null, "4 0 6", "4", "Désastre", RollTone.Disaster)] // at most three are ignored
    public void Reads_risk_dice(int reduction, int? required, string typed, string total, string verdict, RollTone tone)
    {
        Reading reading = Dice.Throw(Risky, 11, 1, null, required, new RollOptions(Risk: 7, Reduction: reduction), Numbers(typed)).Result!;
        Assert.Equal((total, verdict, tone), (reading.Total, reading.Verdict, reading.Tone));
    }

    [Fact]
    public void Real_risk_dice_are_asked_for_apart()
    {
        NeededDie? Next(int pool, int risk, int? complications, params int[] typed) =>
            Dice.Throw(Risky, pool, 1, null, null, new RollOptions(Risk: risk, Advantage: 1), typed, complications).Next;
        Assert.Equal((0, 4), (Next(6, 2, null)!.Min, Next(6, 2, null)!.Max));
        Assert.Contains("à partir de 4", Next(6, 2, null)!.Text);
        Assert.Equal(2, Next(6, 2, null, 1)!.Max);
        Assert.Equal(1, Next(6, 2, null, 1, 1)!.Max);
        Assert.Null(Next(6, 2, null, 1, 2)); // both hit: no 1 to look for
        Assert.Null(Next(6, 2, 1, 1, 0)); // thrown again: the complications are known
        Assert.StartsWith("Dés de risque", Next(2, 9, null)!.Text); // no more than the pool
    }

    [Fact]
    public void Advantages_move_the_hits_and_each_risk_die_is_told()
    {
        foreach ((int advantage, int hitOn) in new[] { (-1, 6), (0, 5), (1, 4) })
        {
            Reading reading = Dice.Throw(Risky, 60, 1, null, null, new RollOptions(Risk: 20, Advantage: advantage), null).Result!;
            Assert.Equal(20, reading.Thrown!.Count(die => die.Risk));
            Assert.Equal($"{reading.Dice!.Where(die => die.Face >= hitOn).Sum(die => die.Risk ? 2 : 1)}", reading.Total);
            Assert.Equal(reading.Complications, reading.Dice!.Count(die => die.Risk && die.Tone == RollTone.Bad));
            Assert.DoesNotContain(reading.Dice!, die => !die.Risk && die.Tone == RollTone.Bad);
        }
    }

    [Fact]
    public void Dice_thrown_again_bring_no_other_complication()
    {
        Reading reading = Dice.Throw(Risky, 60, 1, null, null, new RollOptions(Risk: 60, Reduction: 1), null, complications: 0).Result!;
        Assert.Equal(0, reading.Complications);
        Assert.DoesNotContain("ignorées", reading.Note);
        Assert.DoesNotContain(reading.Dice!, die => die.Tone == RollTone.Bad);
    }

    [Fact]
    public void A_face_that_does_not_exist_is_refused() =>
        Assert.Throws<ArgumentException>(() => Dice.Throw(Simple, 0, 1, null, null, new RollOptions(), [11]));

    [Fact]
    public void Bonus_dice_help_and_penalty_dice_hinder()
    {
        double Average(int bonusDice) => Enumerable.Range(0, 2000).Average(_ =>
            int.Parse(Dice.Throw(Percentile, 50, 1, null, null, new RollOptions(BonusDice: bonusDice), null).Result!.Total));
        Assert.InRange(Average(0), 46, 55);
        Assert.InRange(Average(2), 22, 32);
        Assert.InRange(Average(-2), 69, 79);
    }

    [Fact]
    public void Dice_of_the_application_hit_one_time_in_three_and_more_when_they_explode()
    {
        double Average(bool allOut) => Enumerable.Range(0, 2000).Average(_ =>
            int.Parse(Dice.Throw(Hits, 12, 1, 99, null, new RollOptions(AllOut: allOut), null).Result!.Total));
        Assert.InRange(Average(false), 3.8, 4.2);
        Assert.InRange(Average(true), 4.5, 5.1);
    }

    private static Reading Check(DiceMethod dice, int score, int? required, string faces, string total, RollTone tone)
    {
        Reading reading = Dice.Throw(dice, score, 1, null, required, new RollOptions(), Numbers(faces)).Result!;
        Assert.Equal((total, tone), (reading.Total, reading.Tone));
        return reading;
    }

    private static int[] Numbers(string text) => [.. text.Split(' ').Select(int.Parse)];
}
