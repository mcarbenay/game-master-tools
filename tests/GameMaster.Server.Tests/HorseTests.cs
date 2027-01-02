using GameMaster.Server.Horses;
using GameMaster.Server.Table;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class HorseTests(ITestOutputHelper output)
{
    [Fact]
    public void A_six_brings_a_horse_out_and_plays_again()
    {
        HorseMatch match = HorseMatch.Start(Players(2), 2, false, 0);
        Assert.Equal([0, 2], match.Seats.Select(seat => seat.Corner));
        HorseMatch missed = match.Throw(5);
        Assert.Equal(("b", -1, null), (missed.Current.Id, missed.Seats[0].Horses[0], missed.Last!.Move));
        HorseMatch out1 = match.Throw(6);
        Assert.Equal(("a", 0, null), (out1.Current.Id, out1.Seats[0].Horses[0], out1.Die));
        HorseMatch second = out1.Throw(6); // The other one cannot come out on the first: it moves on.
        Assert.Equal([6, -1], second.Seats[0].Horses);
        HorseMatch third = second.Throw(6);
        Assert.Equal(6, third.Die);
        Assert.Throws<CampaignException>(() => third.Throw(1));
        Assert.Equal([6, 0], third.Move(1).Seats[0].Horses);
        Assert.Equal([12, -1], third.Move(0).Seats[0].Horses);
    }

    [Theory]
    [InlineData(20, 3, 23)]
    [InlineData(20, 5, null)] // The horse at 24 is not jumped over.
    [InlineData(50, 5, 55)]
    [InlineData(50, 6, null)] // One must stop at the foot of the ladder.
    [InlineData(55, 1, 56)]
    [InlineData(55, 2, null)]
    [InlineData(56, 2, 57)]
    [InlineData(60, 6, 61)]
    [InlineData(61, 6, 62)]
    [InlineData(61, 5, null)]
    public void Horses_move_by_the_rules(int from, int face, int? to)
    {
        HorseMatch match = At(false, [from, 62], [24 - 14, 62]).Throw(face);
        Assert.Equal(to, match.Last!.Move?.To);
    }

    [Theory]
    [InlineData(50, 6, 56)]
    [InlineData(57, 5, 62)]
    [InlineData(57, 6, null)]
    public void The_quick_ladder_is_climbed_like_the_rest(int from, int face, int? to) =>
        Assert.Equal(to, At(true, [from, 20], [0, 0]).Throw(face).Moves().Append(At(true, [from, 20], [0, 0]).Throw(face).Last!.Move).FirstOrDefault(move => move?.From == from)?.To);

    [Fact]
    public void A_horse_sends_another_one_back_to_its_stable()
    {
        HorseMatch match = At(false, [20, 62], [24 - 14, 62]).Throw(4);
        Assert.Equal("b", match.Last!.Move!.HitId);
        Assert.Equal([-1, 62], match.Seats[1].Horses);
        // On the ladder, nobody else comes.
        Assert.Null(At(false, [55, 62], [56, 62]).Throw(1).Last!.Move!.HitId);
    }

    [Fact]
    public void The_first_with_every_horse_home_wins()
    {
        HorseMatch match = At(false, [61, 62], [10, 62]).Throw(6);
        Assert.Equal("a", match.WinnerId);
        Assert.Throws<CampaignException>(() => match.Throw(6));
        Assert.Equal([-1, -1], match.Again(1).Seats[0].Horses);
    }

    [Fact]
    public void Whole_matches_end()
    {
        Random random = new(5);
        foreach ((int players, int horses, bool quick) in new[] { (2, 2, true), (4, 2, true), (4, 2, false), (4, 4, true), (4, 4, false) })
        {
            List<int> lengths = [];
            for (int round = 0; round < 30; round++)
            {
                HorseMatch match = HorseMatch.Start(Players(players), horses, quick, random.Next(players));
                while (match.WinnerId is null)
                {
                    Assert.True(match.Step < 50_000);
                    HorseMove[] moves = [.. match.Moves()];
                    match = moves.Length > 0 ? match.Move(random.GetItems(moves, 1)[0].Horse) : match.Throw(random.Next(1, 7));
                    int[] squares = [.. match.Seats.SelectMany(seat => seat.Horses.Where(place => place is >= 0 and < 56).Select(place => (place + seat.Corner * 14) % 56))];
                    Assert.Equal(squares.Length, squares.Distinct().Count());
                }
                lengths.Add(match.Throws);
            }
            output.WriteLine($"{players} players, {horses} horses, quick {quick}: {lengths.Average():0} throws");
        }
    }

    private static (string, string)[] Players(int count) => [.. "abcd"[..count].Select(id => ($"{id}", $"{id}"))];

    /// <summary>Two neighbours, a to play. The places of b are 14 squares after those of a.</summary>
    private static HorseMatch At(bool quick, int[] a, int[] b) => HorseMatch.Start(Players(3), 2, quick, 0) is var match
        ? match with { Seats = [match.Seats[0] with { Horses = a }, match.Seats[1] with { Horses = b }, match.Seats[2]] }
        : match;
}
