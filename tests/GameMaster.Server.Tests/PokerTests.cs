using System.Text.Json;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.People;
using GameMaster.Server.Poker;
using GameMaster.Server.Table;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class PokerTests : IAsyncDisposable
{
    private readonly TemporaryFolder _data = new();
    private readonly WebApplicationFactory<Program> _application;

    public PokerTests() => _application = Start();

    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
        _data.Dispose();
    }

    [Theory]
    [InlineData(PokerRank.HighCard, "As Kh 9d 7c 5s 3h 2d")]
    [InlineData(PokerRank.Pair, "As Ah 9d 7c 5s 3h 2d")]
    [InlineData(PokerRank.TwoPairs, "As Ah 9d 9c 5s 5h 2d")]
    [InlineData(PokerRank.ThreeOfAKind, "As Ah Ad 9c 7s 5h 2d")]
    [InlineData(PokerRank.Straight, "As 2h 3d 4c 5s Kh Kd")]
    [InlineData(PokerRank.Straight, "As Kh Qd Jc Ts 3h 2d")]
    [InlineData(PokerRank.HighCard, "Qs Kh Ad 2c 3s 7h 8d")]
    [InlineData(PokerRank.Flush, "As Js 9s 7s 2s Ah Ad")]
    [InlineData(PokerRank.FullHouse, "As Ah Ad 9c 9s 9h 2d")]
    [InlineData(PokerRank.FourOfAKind, "As Ah Ad Ac 9s 9h 9d")]
    [InlineData(PokerRank.StraightFlush, "Ah 2h 3h 4h 5h Kh Ks")]
    public void The_best_five_cards_are_found(PokerRank rank, string cards) => Assert.Equal(rank, Hand(cards).Rank);

    [Theory]
    [InlineData("As Kh 9d 7c 5s", "Ad Qh Jd Tc 9s")] // The second card decides.
    [InlineData("2s 3h 4d 5c 6s", "As 2h 3d 4c 5s")] // An ace before the two is the smallest straight.
    [InlineData("3s 3h 3d 2c 2s", "2h 2d 2c As Ah")]
    [InlineData("Ks Kh 2d 2c 4s", "Qs Qh Jd Jc As")]
    public void Hands_of_one_rank_are_told_apart(string better, string worse) => Assert.True(Hand(better).Strength > Hand(worse).Strength);

    [Fact]
    public void Suits_do_not_count() => Assert.Equal(Hand("As Kh 9d 7c 5s").Strength, Hand("Ad Kc 9s 7h 5d").Strength);

    [Fact]
    public void The_blinds_are_paid_and_the_big_one_speaks_last()
    {
        PokerMatch match = Match(3);
        Assert.Equal([0, 10, 20], match.Seats.Select(seat => seat.Bet));
        Assert.Equal(("a", 20, 40), (match.Current!.Id, match.ToCall, match.MinRaiseTo));
        match = match.Call().Call();
        Assert.Equal(("c", 0), (match.Current!.Id, match.ToCall));
        Assert.True(match.CanRaise);
        match = match.Call();
        Assert.Equal(3, match.Board.Count);
        Assert.Equal("b", match.Current!.Id); // After the button.
    }

    [Fact]
    public void With_two_players_the_button_is_the_small_blind()
    {
        PokerMatch match = Match(2);
        Assert.Equal([10, 20], match.Seats.Select(seat => seat.Bet));
        Assert.Equal("a", match.Current!.Id);
        Assert.Equal("b", match.Call().Call().Current!.Id);
    }

    [Fact]
    public void The_last_one_left_wins_without_showing()
    {
        PokerMatch match = Match(3).Raise(100).Fold().Fold();
        Assert.Equal(new PokerWin("a", 50, null, []), match.Wins.Single() with { Best = [] });
        Assert.Equal([1030, 990, 980], match.Seats.Select(seat => seat.Stack));
        Assert.All(PokerState.Of(match).Seats, seat => Assert.Null(seat.Cards));
        Assert.NotNull(PokerState.Of(match.Show("a")).Seats[0].Cards);
        Assert.Null(PokerState.Of(match.Show("b")).Seats[1].Cards);
        Assert.Throws<CampaignException>(() => match.Call());
    }

    [Fact]
    public void A_raise_is_at_least_the_one_before()
    {
        PokerMatch match = Match(3).Raise(100);
        Assert.Equal(180, match.MinRaiseTo);
        Assert.Throws<CampaignException>(() => match.Raise(179));
        Assert.Throws<CampaignException>(() => match.Raise(1001));
        Assert.Equal(260, match.Raise(180).MinRaiseTo);
    }

    [Fact]
    public void A_short_all_in_does_not_open_the_bets_again()
    {
        // b has 130: after the raise to 100, going all in is not a full raise.
        PokerMatch match = Match(3, [1000, 130, 1000]).Raise(100).Raise(130);
        Assert.True(match.CanRaise); // c has not spoken.
        match = match.Call();
        Assert.Equal(("a", 30), (match.Current!.Id, match.ToCall));
        Assert.False(match.CanRaise);
        Assert.Throws<CampaignException>(() => match.Raise(500));
    }

    [Fact]
    public void Side_pots_go_to_those_who_paid_for_them()
    {
        // a is all in for 100 with the best cards, b for 300 with the second best, and c has more than both.
        PokerMatch match = Match(3, [100, 300, 1000], "Ks Qs As Kh Qh Ah 2c 7d 9s 4c 3d").Raise(100).Raise(300).Call();
        Assert.True(match.HandOver);
        Assert.Equal(5, match.Board.Count);
        Assert.Equal([("b", 400), ("a", 300)], match.Wins.Select(win => (win.PlayerId, win.Chips)));
        Assert.Equal([300, 400, 700], match.Seats.Select(seat => seat.Stack));
        Assert.All(PokerState.Of(match).Seats, seat => Assert.NotNull(seat.Cards));
    }

    [Fact]
    public void Equal_hands_share_and_the_odd_chip_goes_after_the_button()
    {
        // The board plays for everyone. c folds its blind of 25: 75 does not split in two.
        PokerMatch match = Match(3, [1000, 1000, 1000], "2s 2h 7c 3s 3h 8c As Ks Qs Js Ts", blind: 25).Call().Call().Call();
        match = match.Call().Raise(25).Call().Fold(); // b checks, c bets, a calls, b folds: 125 for two.
        match = match.Call().Call().Call().Call();
        Assert.Equal([("c", 63), ("a", 62)], match.Wins.Select(win => (win.PlayerId, win.Chips)));
    }

    [Fact]
    public void A_short_blind_is_not_called_for_more_than_it_has()
    {
        // b is all in with 5 chips as the big blind: the small one already has enough.
        PokerMatch match = Match(2, [1000, 5]);
        Assert.True(match.HandOver);
        Assert.Equal(1005, match.Seats.Sum(seat => seat.Stack));
    }

    [Fact]
    public void Whole_matches_keep_every_chip_and_end_with_one_winner()
    {
        Random random = new(7);
        for (int round = 0; round < 200; round++)
        {
            int count = random.Next(2, 11);
            PokerMatch match = PokerMatch.Start([.. Enumerable.Range(0, count).Select(rank => ($"{rank}", $"{rank}"))], 500, 10, random.Next(count), Shuffled());
            int actions = 0;
            while (!match.Finished)
            {
                Assert.True(++actions < 20_000);
                Assert.Equal(500 * count, match.Seats.Sum(seat => seat.Stack) + (match.HandOver ? 0 : match.Pot));
                Assert.All(match.Seats, seat => Assert.True(seat.Stack >= 0));
                if (match.HandOver)
                {
                    Assert.Equal(match.Pot, match.Wins.Sum(win => win.Chips));
                    match = match.NextHand(Shuffled());
                    continue;
                }
                Assert.True(match.Current!.Active);
                match = random.Next(10) switch
                {
                    0 or 1 => match.Fold(),
                    2 or 3 or 4 when match.CanRaise => match.Raise(random.Next(match.MinRaiseTo, match.MaxRaiseTo + 1)),
                    _ => match.Call(),
                };
            }
            Assert.Empty(match.Again(Shuffled()).Board);
        }

        string[] Shuffled()
        {
            string[] deck = PokerHand.Deck;
            random.Shuffle(deck);
            return deck;
        }
    }

    [Fact]
    public void The_blinds_double_in_time()
    {
        PokerMatch match = PokerMatch.Start([("a", "Ada"), ("b", "Bob")], 1000, 2, 0, PokerHand.Deck);
        List<int> blinds = [match.BigBlind];
        for (int hand = 0; hand < 4; hand++)
        {
            match = match.Fold().NextHand(PokerHand.Deck);
            blinds.Add(match.BigBlind);
        }
        Assert.Equal([20, 20, 40, 40, 80], blinds);
    }

    [Fact]
    public async Task Nobody_learns_the_cards_of_the_others()
    {
        PeopleStore people = Get<PeopleStore>();
        people.BecomeGameMaster("Ada");
        people.Join("Bob");
        people.Join("Cléo");
        Person ada = people.All[0], bob = people.All[1], cleo = people.All[2];
        PokerTable poker = Get<PokerTable>();
        Assert.Throws<CampaignException>(() => poker.Start([bob.Id], 1000, 10));
        Assert.Throws<CampaignException>(() => poker.Start([bob.Id, cleo.Id], 999, 10));
        poker.Start([cleo.Id, bob.Id], 1000, 10);

        PokerMatch match = Get<SettingsStore>().Read(s => s.Poker)!;
        string sent = JsonSerializer.Serialize(Get<Room>().State, AppJson.File);
        Assert.All(match.Seats.SelectMany(seat => seat.Cards).Concat(match.Deck), card => Assert.DoesNotContain($"\"{card}\"", sent));
        Assert.Equal(match.Seats[0].Cards, poker.CardsOf(cleo)!.Cards);
        Assert.Null(poker.CardsOf(ada));
        Assert.Null(poker.CardsOf(null));

        Person turn = match.Current!.Id == bob.Id ? bob : cleo, other = turn == bob ? cleo : bob;
        Assert.Throws<CampaignException>(() => poker.Call(other, match.Step));
        Assert.Throws<CampaignException>(() => poker.Call(ada, match.Step));
        Assert.Throws<CampaignException>(() => poker.Skip(other, match.Step));
        poker.Call(turn, match.Step);
        poker.Call(turn, match.Step); // Pressed twice.
        Assert.Equal(other.Id, poker.State!.TurnId);

        PokerState before = poker.State;
        // The application may still be closing on its own thread when this returns: its settings are saved before.
        Get<SettingsStore>().Dispose();
        await _application.DisposeAsync();
        await using WebApplicationFactory<Program> restarted = Start();
        PokerTable again = restarted.Services.GetRequiredService<PokerTable>();
        Assert.Equal((before.TurnId, before.Pot), (again.State!.TurnId, again.State.Pot));
        Assert.Equal(match.Seats[0].Cards, again.CardsOf(cleo)!.Cards);
        again.Skip(ada, before.Step); // Nothing to call: a check, and the flop.
        Assert.Equal(3, again.State.Board.Count);
        Assert.NotNull(again.CardsOf(cleo)!.Rank);
        restarted.Services.GetRequiredService<TableService>().Close();
        Assert.Null(again.State);
    }

    private static PokerHand Hand(string cards) => PokerHand.Best(cards.Split(' '));

    /// <summary>Players a, b, c… with the button on the first.</summary>
    /// <param name="cards">One card each from the player after the button, then the second ones, then the board. The rest of the deck follows.</param>
    private static PokerMatch Match(int count, int[]? stacks = null, string cards = "", int blind = 20)
    {
        string[] first = cards.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string[] deck = [.. first, .. PokerHand.Deck.Except(first)];
        PokerMatch match = PokerMatch.Start([.. "abc"[..count].Select(id => ($"{id}", $"{id}"))], 1000, 0, 0, deck);
        // Starts over with these chips: the first hand is given back.
        return (match with
        {
            Turn = null, BigBlind = blind, Dealer = count - 1,
            Seats = [.. match.Seats.Select((seat, rank) => seat with { Stack = stacks?[rank] ?? 1000, Bet = 0, Paid = 0 })],
        }).NextHand(deck);
    }

    private T Get<T>() where T : notnull => _application.Services.GetRequiredService<T>();

    private WebApplicationFactory<Program> Start() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host => host.UseSetting("donnees", _data.Path));
}
