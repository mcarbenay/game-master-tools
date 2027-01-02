using System.Text.Json;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using GameMaster.Server.Tarot;
using GameMaster.Server.Tricks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class TarotTests : IAsyncDisposable
{
    private readonly TemporaryFolder _data = new();
    private readonly WebApplicationFactory<Program> _application;

    public TarotTests() => _application = Start();

    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
        _data.Dispose();
    }

    [Fact]
    public void The_pack_has_78_cards_and_91_points()
    {
        Assert.Equal(78, TarotMatch.Pack.Distinct().Count());
        Assert.Equal(182, TarotMatch.Pack.Sum(TarotRules.HalvesOf));
    }

    [Theory]
    [InlineData("3h Kh 5t 0t", "7h", "3h Kh 0t")] // Follows, or plays the excuse.
    [InlineData("3s 5t 12t", "7h", "5t 12t")] // Trumps.
    [InlineData("3s 5t 12t", "7h 9t", "12t")] // Goes over.
    [InlineData("3s 5t 8t 0t", "7h 9t", "5t 8t 0t")] // Cannot, and must still trump.
    [InlineData("3s 5t 12t", "9t", "12t")]
    [InlineData("3s 4d 0t", "7h", "3s 4d 0t")]
    [InlineData("3s 4d 5t", "0t", "3s 4d 5t")] // After the excuse, the second card chooses.
    [InlineData("3s 4d", "0t 7d", "4d")]
    public void The_rules_say_which_cards_may_be_played(string hand, string trick, string expected) =>
        Assert.Equal(expected.Split(' '), TarotRules.Playable(hand.Split(' '), Trick(trick), null));

    [Theory]
    [InlineData("Kh 1t 0t Qh", 1)]
    [InlineData("0t 3h Kd Ch", 3)]
    [InlineData("3h 9t 21t 20t", 2)]
    public void The_best_card_wins_the_trick(string trick, int winner) =>
        Assert.Equal($"{winner}", TarotRules.WinnerOf(Trick(trick)).PlayerId);

    [Fact]
    public void The_suit_of_the_king_called_is_not_led_first()
    {
        string[] hand = ["3h", "4s", "Kh"];
        Assert.Equal(["4s", "Kh"], TarotRules.Playable(hand, [], "Kh"));
        Assert.Equal(["4s"], TarotRules.Playable(["3h", "4s"], [], "Kh"));
        Assert.Equal(["3h"], TarotRules.Playable(["3h"], [], "Kh"));
        Assert.Equal(["3h"], TarotRules.Playable(hand[..2], Trick("7h"), "Kh"));
    }

    [Fact]
    public void A_queen_is_called_only_with_the_four_kings()
    {
        Assert.Equal(["Ks", "Kh", "Kd", "Kc"], TarotRules.Callable(["Ks", "Kh", "Kd", "Qs"]));
        Assert.Equal(["Qs", "Qh", "Qd", "Qc"], TarotRules.Callable(["Ks", "Kh", "Kd", "Kc", "Qs"]));
    }

    [Fact]
    public void Trumps_are_put_aside_only_when_nothing_else_is_left()
    {
        Assert.Equal(["3h", "4s"], TarotRules.Discardable(["3h", "4s", "Kh", "5t"], 2));
        Assert.Equal(["3h", "5t"], TarotRules.Discardable(["3h", "Kh", "5t", "1t", "21t", "0t"], 2));
    }

    [Theory]
    [InlineData(4, 9, 0)]
    [InlineData(4, 10, 20)]
    [InlineData(4, 13, 30)]
    [InlineData(4, 15, 40)]
    [InlineData(5, 8, 20)]
    [InlineData(5, 13, 40)]
    public void Many_trumps_are_a_handful(int players, int trumps, int points) =>
        Assert.Equal(points, TarotRules.HandfulOf([.. Enumerable.Range(0, trumps).Select(number => $"{number}t")], players)?.Points ?? 0);

    [Fact]
    public void Each_one_bids_over_the_others_and_the_dog_goes_to_the_taker()
    {
        TarotMatch match = Deal(4);
        Assert.Throws<CampaignException>(() => match.Speak(TarotBid.Guard).Speak(TarotBid.Small));
        TarotMatch taken = match.Speak(TarotBid.Small).Speak(TarotBid.Guard).Speak(TarotBid.Pass).Speak(TarotBid.Pass);
        Assert.Equal((2, TarotPhase.Discarding, 24), (taken.Taker, taken.Phase, taken.Seats[2].Cards.Count));
        Assert.Equal(6, TarotState.Of(taken).Dog.Count);
        TarotMatch closed = match.Speak(TarotBid.GuardAgainst).Speak(TarotBid.Pass).Speak(TarotBid.Pass).Speak(TarotBid.Pass);
        Assert.Equal(18, closed.Seats[1].Cards.Count);
        Assert.Empty(TarotState.Of(closed).Dog);
        TarotMatch slam = closed.PutAside([], slam: true);
        Assert.Equal(1, slam.Turn);
        TarotMatch passed = match.Speak(TarotBid.Pass).Speak(TarotBid.Pass).Speak(TarotBid.Pass).Speak(TarotBid.Pass);
        Assert.Equal((TarotPhase.Over, null), (passed.Phase, passed.Result));
    }

    /// <summary>One trick left. The taker is a; a, b, c and d play in this order.</summary>
    [Theory]
    // 56 needed without an end: 57 is one over. (25 + 1) x 2.
    [InlineData("Kh 2h 3h 4h", 102, 52)]
    // The same one under: 55.
    [InlineData("Kh 2h 3h 4h", 98, -52)]
    // The petit at the end, won by the taker: 50 points for 51 with this end, so (-26 + 10) x 2.
    [InlineData("1t 2h 3h 4h", 88, -32)]
    // The petit taken by the others: 56 needed, 51 made, (-30 - 10) x 2.
    [InlineData("2t 1t 5t 3h", 102, -80)]
    public void The_contract_is_counted(string last, int halvesBefore, int value)
    {
        TarotMatch match = Ending(last, halvesBefore);
        foreach (string card in last.Split(' '))
            match = match.Play(card);
        Assert.Equal(value, match.Result!.Value);
        Assert.Equal([value * 3, -value, -value, -value], match.Result.Gained);
    }

    [Fact]
    public void The_excuse_goes_back_to_who_played_it_except_in_the_last_trick()
    {
        // b plays it under the king of a: 4 points go back, and half a point stays.
        TarotMatch kept = Ending("Kh 0t 3h 4h", 100, more: "2s 3s 4s 5s");
        foreach (string card in "Kh 0t 3h 4h 2s 3s 4s 5s".Split(' '))
            kept = kept.Play(card);
        TarotMatch lost = Ending("Kh 0t 3h 4h", 100);
        foreach (string card in "Kh 0t 3h 4h".Split(' '))
            lost = lost.Play(card);
        Assert.Equal((100 + 12, 0), (kept.Result!.Halves, kept.Result.Ends));
        Assert.Equal((100 + 20, 1), (lost.Result!.Halves, lost.Result.Ends));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public void Whole_matches_share_every_point_and_end(int count)
    {
        Random random = new(11);
        int alone = 0, slams = 0, handfuls = 0;
        for (int round = 0; round < 60; round++)
        {
            TarotMatch match = TarotMatch.Start(Players(count), 3, random.Next(count), Shuffled());
            int actions = 0;
            while (!match.Finished)
            {
                Assert.True(++actions < 20_000);
                Assert.Equal(0, match.Seats.Sum(seat => seat.Score));
                if (match.Phase == TarotPhase.Over)
                {
                    match = match.Next(Shuffled());
                    continue;
                }
                OwnHand hand = match.HandOf(match.Current!.Value.Id)!;
                switch (match.Phase)
                {
                    case TarotPhase.Bidding:
                        TarotBid bid = (TarotBid)random.Next(5);
                        match = match.Speak(bid > match.Bid ? bid : TarotBid.Pass);
                        break;
                    case TarotPhase.Discarding when random.Next(20) == 0 && !match.DogShown:
                        match = match.PutAside([], slam: true);
                        slams++;
                        break;
                    case TarotPhase.Playing:
                        handfuls += hand.Handful > 0 ? 1 : 0;
                        match = match.Play(random.GetItems([.. hand.Playable], 1)[0], handful: true);
                        break;
                    default:
                        match = match.PlayAlone();
                        break;
                }
                if (match.Result is { } result)
                {
                    alone += result.PartnerId is null ? 1 : 0;
                    Assert.Equal(78, match.Seats.Sum(seat => seat.Won.Count) + (match.DogShown ? match.Aside.Count : match.Dog.Count));
                    Assert.InRange(result.Halves, 0, 182);
                    Assert.Equal(result.Made, result.Halves >= result.Needed * 2);
                }
            }
            Assert.All(match.Next(Shuffled()).Seats, seat => Assert.Equal(0, seat.Score));
        }
        Assert.True(alone > 0 && slams > 0 && handfuls > 0);

        string[] Shuffled()
        {
            string[] deck = TarotMatch.Pack;
            random.Shuffle(deck);
            return deck;
        }
    }

    [Fact]
    public void A_lone_petit_cancels_the_deal()
    {
        // The first player has every spade but one, and the 1 of trumps.
        string[] plain = [.. TarotMatch.Pack.Where(card => !TarotRules.IsTrump(card))];
        string[] trumps = [.. TarotMatch.Pack.Where(TarotRules.IsTrump).Where(card => card != TarotRules.Petit)];
        TarotMatch match = TarotMatch.Start(Players(4), 1, 0, [.. plain[..17], TarotRules.Petit, .. plain[17..], .. trumps]);
        Assert.True(match.LonePetit);
        Assert.Equal(TarotPhase.Over, match.Phase);
        Assert.Equal(0, match.Scored);
    }

    [Fact]
    public void Nobody_learns_the_cards_of_the_others_nor_who_is_the_partner()
    {
        PeopleStore people = Get<PeopleStore>();
        people.BecomeGameMaster("Ada");
        foreach (string name in new[] { "Bob", "Cléo", "Dan", "Eve" })
            people.Join(name);
        TarotTable tarot = Get<TarotTable>();
        Assert.Throws<CampaignException>(() => tarot.Start([.. people.All.Take(3).Select(one => one.Id)], 1));
        SettingsStore settings = Get<SettingsStore>();
        do
            tarot.Start([.. people.All.Select(one => one.Id)], 1);
        while (settings.Read(s => s.Tarot)!.LonePetit);

        TarotMatch match = settings.Read(s => s.Tarot)!;
        Assert.DoesNotContain(match.Seats.SelectMany(seat => seat.Cards).Concat(match.Dog), Sent);

        for (int bid = 0; bid < 5; bid++)
        {
            match = settings.Read(s => s.Tarot)!;
            tarot.Speak(people.All[match.Turn!.Value], match.Step, bid == 0 ? TarotBid.Guard : TarotBid.Pass);
        }
        match = settings.Read(s => s.Tarot)!;
        Person taker = people.All[match.Taker!.Value];
        string king = match.HandOf(taker.Id)!.Playable.First(card => match.Seats.Any(seat => seat.Id != taker.Id && seat.Cards.Contains(card)));
        tarot.Call(taker, match.Step, king);
        match = settings.Read(s => s.Tarot)!;
        Assert.NotNull(match.Partner);
        Assert.Null(tarot.State!.PartnerId);
        Assert.Equal(match.Dog, tarot.State.Dog);

        tarot.Skip(people.All[0], match.Step);
        match = settings.Read(s => s.Tarot)!;
        Assert.Equal(TarotPhase.Playing, match.Phase);
        Assert.DoesNotContain(match.Aside.Where(card => !TarotRules.IsTrump(card)), Sent);

        bool Sent(string card) => card != match.Called && !(match.Phase == TarotPhase.Discarding && match.Dog.Contains(card))
            && JsonSerializer.Serialize(Get<Room>().State, AppJson.File).Contains($"\"{card}\"");
    }

    private static PlayedCard[] Trick(string cards) => [.. cards.Split(' ').Select((card, rank) => new PlayedCard($"{rank}", card))];

    private static (string, string)[] Players(int count) => [.. "abcde"[..count].Select(id => ($"{id}", $"{id}"))];

    private static TarotMatch Deal(int count) => TarotMatch.Start(Players(count), 1, 0, [.. TarotMatch.Pack.Order(StringComparer.Ordinal).Chunk(7).SelectMany((_, place) => TarotMatch.Pack.Where((_, rank) => rank % 12 == place))]);

    /// <summary>The end of a guard without any end won before. The taker already has these half points.</summary>
    private static TarotMatch Ending(string cards, int halves, string more = "")
    {
        string[] hands = cards.Split(' '), next = more.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // Each jack is worth three halves, and each two one: enough to make any number.
        string[] won = [.. Enumerable.Repeat("Js", halves / 3), .. Enumerable.Repeat("2s", halves % 3)];
        return Deal(4) with
        {
            Seats = [.. Players(4).Select((player, rank) => new TarotSeat(
                player.Item1, player.Item2, 0, [hands[rank], .. next.Skip(rank).Take(1)], rank == 0 ? TarotBid.Guard : TarotBid.Pass,
                rank == 0 ? won : ["2d"], rank < 2 ? 8 : 0, []))],
            Phase = TarotPhase.Playing, Turn = 0, Taker = 0, LastWinnerId = "a",
        };
    }

    private T Get<T>() where T : notnull => _application.Services.GetRequiredService<T>();

    private WebApplicationFactory<Program> Start() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host => host.UseSetting("donnees", _data.Path));
}
