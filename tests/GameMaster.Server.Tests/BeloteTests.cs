using System.Text.Json;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Belote;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using GameMaster.Server.Tricks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class BeloteTests : IAsyncDisposable
{
    private readonly TemporaryFolder _data = new();
    private readonly WebApplicationFactory<Program> _application;

    public BeloteTests() => _application = Start();

    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
        _data.Dispose();
    }

    [Theory]
    [InlineData("7h 8s Js", "Ah", false, "7h")] // Follows.
    [InlineData("7h Ah", "Kh", false, "7h Ah")] // Nobody has to go over, except at trump.
    [InlineData("8s Js 7d", "Ah", false, "8s Js")] // Trumps the other team.
    [InlineData("8s Js 7d", "Ah", true, "8s Js 7d")] // The partner wins: free.
    [InlineData("8s Js 7d", "Ah 9s", false, "Js")] // Goes over.
    [InlineData("8s Qs 7d", "Ah 9s", false, "8s Qs")] // Cannot go over, and must still trump.
    [InlineData("8s Js 7d", "9s", true, "Js")] // At trump, one goes over even one's partner.
    [InlineData("7d Kc", "Ah", false, "7d Kc")]
    public void The_rules_say_which_cards_may_be_played(string hand, string trick, bool partnerWins, string expected) =>
        Assert.Equal(expected.Split(' '), BeloteRules.Playable(
            hand.Split(' '), [.. trick.Split(' ').Select(card => new PlayedCard("x", card))], "s", partnerWins));

    [Theory]
    [InlineData("7h 10h Ah Kh", 2)]
    [InlineData("Ah 7s Js 9s", 2)]
    [InlineData("7h Ad Ac 8h", 3)]
    public void The_best_card_wins_the_trick(string trick, int winner) =>
        Assert.Equal(winner, int.Parse(BeloteRules.WinnerOf([.. trick.Split(' ').Select((card, rank) => new PlayedCard($"{rank}", card))], "s").PlayerId));

    [Theory]
    [InlineData("7h 8h 9h Js As Kd Qc 7c", 20)]
    [InlineData("10h Jh Qh Kh Ah 7c 8c 9c", 120)]
    [InlineData("Jh Jd Js Jc 10h 9h 7c 8c", 200)] // The jack of the square is no longer in the sequence.
    [InlineData("8h 8d 8s 8c 7h 7d 7s 7c", 0)]
    [InlineData("7h 8h 9h 10h Jh Qh Kh Ah", 100)]
    public void Sequences_and_squares_have_their_points(string hand, int points) =>
        Assert.Equal(points, BeloteRules.DeclarationsOf("a", hand.Split(' ')).Sum(one => one.Points));

    [Fact]
    public void The_taker_gets_the_card_turned_up_and_everyone_has_eight()
    {
        BeloteMatch match = Deal();
        string suit = Cards.SuitOf(match.TurnUp);
        Assert.Throws<CampaignException>(() => match.Take(Cards.Suits.First(one => one != suit)));
        BeloteMatch second = match.Pass().Pass().Pass().Pass();
        Assert.Throws<CampaignException>(() => second.Take(suit));
        BeloteMatch taken = second.Take(Cards.Suits.First(one => one != suit));
        Assert.Equal(1, taken.Taker);
        Assert.Contains(match.TurnUp, taken.Seats[1].Cards);
        Assert.All(taken.Seats, seat => Assert.Equal(8, seat.Cards.Count));
        Assert.Equal(32, taken.Seats.SelectMany(seat => seat.Cards).Distinct().Count());
    }

    [Fact]
    public void When_everyone_passes_twice_the_next_one_deals()
    {
        BeloteMatch match = Deal();
        for (int pass = 0; pass < 8; pass++)
            match = match.Pass();
        Assert.Equal((BelotePhase.Over, null), (match.Phase, match.Result));
        match = match.Next(BeloteMatch.Pack);
        Assert.Equal((BelotePhase.Bidding, 1, 2), (match.Phase, match.Dealer, match.Turn));
    }

    [Theory]
    [InlineData(100, 62, 0, null, BeloteOutcome.Made, 100, 62, 0)]
    [InlineData(80, 82, 0, null, BeloteOutcome.Inside, 0, 162, 0)]
    [InlineData(71, 91, 0, 0, BeloteOutcome.Tied, 0, 91, 91)] // With the king and the queen of trumps.
    [InlineData(81, 81, 0, null, BeloteOutcome.Tied, 0, 81, 81)]
    [InlineData(60, 102, 0, 0, BeloteOutcome.Inside, 20, 162, 0)]
    [InlineData(100, 62, 81, null, BeloteOutcome.Made, 181, 62, 0)]
    [InlineData(70, 92, 81, null, BeloteOutcome.Inside, 0, 243, 0)]
    public void The_takers_need_more_than_the_others(
        int takers, int others, int held, int? royal, BeloteOutcome outcome, int gained, int othersGained, int stillHeld)
    {
        // Only the last trick is left: four cards without points, won by the other team with the last ten.
        BeloteMatch match = Ending([takers, others - 10], [4, 3], held) with { Royal = royal };
        match = match.Play("7h").Play("8h").Play("7d").Play("7c");
        Assert.Equal(outcome, match.Result!.Outcome);
        Assert.Equal([gained, othersGained], match.Result.Gained);
        Assert.Equal(stillHeld, match.Held);
    }

    [Fact]
    public void All_the_tricks_are_worth_252()
    {
        BeloteMatch lost = Ending([0, 152], [0, 7], 0).Play("7h").Play("8h").Play("7d").Play("7c");
        Assert.Equal([0, 252], lost.Result!.Gained);
        Assert.Equal(1, lost.Result.Capot);
        BeloteMatch won = (Ending([0, 152], [0, 7], 0) with { Taker = 1 }).Play("7h").Play("8h").Play("7d").Play("7c");
        Assert.Equal((BeloteOutcome.Made, 252), (won.Result!.Outcome, won.Result.Gained[1]));
    }

    [Fact]
    public void Whole_matches_share_every_point_and_end()
    {
        Random random = new(3);
        HashSet<BeloteOutcome> seen = [];
        for (int round = 0; round < 60; round++)
        {
            BeloteMatch match = BeloteMatch.Start(Four, round % 2 == 0, 1000, random.Next(4), Shuffled());
            int actions = 0;
            while (match.Winners is null)
            {
                Assert.True(++actions < 20_000);
                if (match.Phase == BelotePhase.Over)
                {
                    if (match.Result is { } result)
                    {
                        seen.Add(result.Outcome);
                        Assert.Equal(result.Capot is null ? 162 : 252, match.Points.Sum() + (result.Capot is null ? 10 : 100));
                    }
                    match = match.Next(Shuffled());
                    continue;
                }
                if (match.Phase == BelotePhase.Bidding)
                {
                    string[] suits = match.Passes < 4 ? [Cards.SuitOf(match.TurnUp)] : [.. Cards.Suits.Where(one => one != Cards.SuitOf(match.TurnUp))];
                    match = random.Next(4) == 0 ? match.Take(random.GetItems(suits, 1)[0]) : match.Pass();
                    continue;
                }
                match = match.Play(random.GetItems([.. match.HandOf(match.Current!.Value.Id)!.Playable], 1)[0]);
            }
            Assert.True(match.Scores.Max() >= 1000);
            Assert.Equal([0, 0], match.Next(Shuffled()).Scores);
        }
        Assert.Contains(BeloteOutcome.Made, seen);
        Assert.Contains(BeloteOutcome.Inside, seen);

        string[] Shuffled()
        {
            string[] deck = BeloteMatch.Pack;
            random.Shuffle(deck);
            return deck;
        }
    }

    [Fact]
    public async Task Nobody_learns_the_cards_of_the_others()
    {
        PeopleStore people = Get<PeopleStore>();
        people.BecomeGameMaster("Ada");
        foreach (string name in new[] { "Bob", "Cléo", "Dan", "Eve" })
            people.Join(name);
        Person ada = people.All[0];
        Person[] players = [.. people.All.Skip(1)];
        BeloteTable belote = Get<BeloteTable>();
        Assert.Throws<CampaignException>(() => belote.Start([.. players.Take(3).Select(one => one.Id)], true, 1000));
        belote.Start([.. players.Select(one => one.Id)], true, 1000);

        BeloteMatch match = Get<SettingsStore>().Read(s => s.Belote)!;
        string sent = JsonSerializer.Serialize(Get<Room>().State, AppJson.File);
        Assert.All(match.Seats.SelectMany(seat => seat.Cards).Concat(match.Rest), card => Assert.DoesNotContain($"\"{card}\"", sent));
        Assert.Contains($"\"{match.TurnUp}\"", sent);
        Assert.Equal(match.Seats[0].Cards, Get<Room>().HandOf(players[0])!.Cards);
        Assert.Null(Get<Room>().HandOf(ada));
        Assert.Null(Get<Room>().HandOf(null));

        Person turn = players[match.Turn!.Value], other = players[(match.Turn.Value + 1) % 4];
        Assert.Throws<CampaignException>(() => belote.Pass(other, match.Step));
        Assert.Throws<CampaignException>(() => belote.Skip(other, match.Step));
        belote.Pass(turn, match.Step);
        belote.Pass(turn, match.Step); // Pressed twice.
        Assert.Equal(other.Id, belote.State!.TurnId);
        belote.Skip(ada, belote.State.Step);

        BeloteState before = belote.State;
        // The application may still be closing on its own thread when this returns: its settings are saved before.
        Get<SettingsStore>().Dispose();
        await _application.DisposeAsync();
        await using WebApplicationFactory<Program> restarted = Start();
        BeloteTable again = restarted.Services.GetRequiredService<BeloteTable>();
        Assert.Equal((before.TurnId, before.Step), (again.State!.TurnId, again.State.Step));
        restarted.Services.GetRequiredService<TableService>().Close();
        Assert.Null(again.State);
    }

    private static readonly (string, string)[] Four = [("a", "Ada"), ("b", "Bob"), ("c", "Cléo"), ("d", "Dan")];

    private static BeloteMatch Deal() => BeloteMatch.Start(Four, false, 1000, 0, BeloteMatch.Pack);

    /// <summary>One card each: a leads, and b wins. The trumps are all gone.</summary>
    private static BeloteMatch Ending(int[] points, int[] tricks, int held) => Deal() with
    {
        Seats = [.. Four.Zip(["7h", "8h", "7d", "7c"], (player, card) => new BeloteSeat(player.Item1, player.Item2, [card]))],
        Phase = BelotePhase.Playing, Turn = 0, Taker = 0, Trump = "s", Points = points, Tricks = tricks, Held = held,
    };

    private T Get<T>() where T : notnull => _application.Services.GetRequiredService<T>();

    private WebApplicationFactory<Program> Start() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host => host.UseSetting("donnees", _data.Path));
}
