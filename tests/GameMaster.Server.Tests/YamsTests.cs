using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using GameMaster.Server.Yams;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class YamsTests : IAsyncDisposable
{
    private readonly TemporaryFolder _data = new();
    private readonly WebApplicationFactory<Program> _application;

    public YamsTests() => _application = Start();

    private YamsTable Yams => Get<YamsTable>();
    private YamsState State => Get<Room>().State.Yams!;
    private Person Turn => Get<PeopleStore>().All.Single(person => person.Id == State.TurnId);

    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
        _data.Dispose();
    }

    [Theory]
    [InlineData(YamsBox.Threes, 6, 3, 3, 1, 2, 5)]
    [InlineData(YamsBox.Ones, 0, 3, 3, 2, 2, 5)]
    [InlineData(YamsBox.ThreeOfAKind, 17, 4, 4, 4, 2, 3)]
    [InlineData(YamsBox.ThreeOfAKind, 0, 4, 4, 2, 2, 3)]
    [InlineData(YamsBox.FourOfAKind, 22, 5, 5, 5, 2, 5)]
    [InlineData(YamsBox.FourOfAKind, 0, 5, 5, 5, 2, 2)]
    [InlineData(YamsBox.FullHouse, 25, 5, 2, 5, 2, 5)]
    [InlineData(YamsBox.FullHouse, 0, 5, 5, 5, 5, 5)]
    [InlineData(YamsBox.SmallStraight, 30, 3, 4, 3, 5, 6)]
    [InlineData(YamsBox.SmallStraight, 0, 1, 2, 3, 5, 6)]
    [InlineData(YamsBox.LargeStraight, 40, 6, 2, 4, 3, 5)]
    [InlineData(YamsBox.LargeStraight, 0, 1, 2, 3, 4, 6)]
    [InlineData(YamsBox.Yams, 50, 6, 6, 6, 6, 6)]
    [InlineData(YamsBox.Yams, 0, 6, 6, 6, 6, 1)]
    [InlineData(YamsBox.Chance, 21, 6, 6, 6, 2, 1)]
    public void Each_box_has_its_rule(YamsBox box, int points, params int[] dice) => Assert.Equal(points, YamsMatch.PointsOf(box, dice));

    [Fact]
    public void Held_dice_stay_and_three_throws_are_the_most()
    {
        YamsMatch match = Two().Throw(() => 2).Hold(1, true).Hold(3, true).Throw(() => 5);
        Assert.Equal([5, 2, 5, 2, 5], match.Dice);
        match = match.Hold(1, false).Throw(() => 6);
        Assert.Equal([6, 6, 6, 2, 6], match.Dice);
        Assert.Throws<CampaignException>(() => match.Throw(() => 1));
        Assert.Equal(match, match.Hold(0, true));

        YamsMatch all = Enumerable.Range(0, 5).Aggregate(Two().Throw(() => 4), (held, rank) => held.Hold(rank, true));
        Assert.Throws<CampaignException>(() => all.Throw(() => 1));
    }

    [Fact]
    public void A_box_is_filled_once_and_gives_the_dice_to_the_next_one()
    {
        Assert.Throws<CampaignException>(() => Two().Score(YamsBox.Chance));
        YamsMatch match = Two().Throw(() => 6).Score(YamsBox.Yams);
        Assert.Equal(new YamsEntry("a", YamsBox.Yams, 50), match.Last);
        Assert.Equal(("b", 0), (match.Current.Id, match.Throws));
        Assert.Empty(match.Dice);
        match = match.Type([1, 2, 3, 4, 5]);
        Assert.Throws<CampaignException>(() => match.Throw(() => 1));
        match = match.Score(YamsBox.LargeStraight).Throw(() => 1);
        Assert.Throws<CampaignException>(() => match.Score(YamsBox.Yams));
        Assert.Throws<CampaignException>(() => match.Type([1, 1, 1, 1, 1]));
        Assert.Throws<CampaignException>(() => Two().Type([1, 2, 3, 4, 7]));
        Assert.Throws<CampaignException>(() => Two().Type([1, 2, 3, 4]));
    }

    [Fact]
    public void A_whole_match_ends_with_the_bonus_and_its_winners()
    {
        YamsMatch match = Two();
        foreach (YamsBox box in Enum.GetValues<YamsBox>())
        {
            int face = box <= YamsBox.Sixes ? (int)box + 1 : 6;
            Assert.Empty(YamsState.Of(match).WinnerIds);
            match = match.Throw(() => face).Score(box); // Five of each: 105, then the bonus.
            match = match.Type([1, 2, 2, 3, 6]).Score(box);
        }
        YamsState end = YamsState.Of(match);
        Assert.Equal((105, 35, 105 + 35 + 30 + 30 + 50 + 30), (end.Players[0].Upper, end.Players[0].Bonus, end.Players[0].Total));
        Assert.Equal(0, end.Players[1].Bonus);
        Assert.Equal(["a"], end.WinnerIds);
        Assert.Throws<CampaignException>(() => match.Throw(() => 1));

        YamsMatch again = match.Again();
        Assert.Equal("b", again.Current.Id);
        Assert.True(again.Step > match.Step);
        Assert.All(again.Players, player => Assert.Empty(player.Scores));
    }

    [Fact]
    public async Task The_table_lets_each_one_play_in_turn_and_survives_a_restart()
    {
        PeopleStore people = Get<PeopleStore>();
        people.BecomeGameMaster("Ada");
        people.Join("Bob");
        people.Join("Cléo");
        Person ada = people.All[0], bob = people.All[1], cleo = people.All[2];
        Assert.Throws<CampaignException>(() => Yams.Start(["unknown"]));
        Yams.Start([cleo.Id, bob.Id]);
        Assert.Equal(["Cléo", "Bob"], State.Players.Select(player => player.Name));

        Person first = Turn, other = first == bob ? cleo : bob;
        Assert.Throws<CampaignException>(() => Yams.Throw(other, State.Step));
        Assert.Empty(State.Options);
        Yams.Throw(first, 0);
        Yams.Throw(first, 0); // Pressed twice.
        Assert.Equal(1, State.Throws);
        Assert.Equal(13, State.Options.Count);
        Yams.Hold(first, 1, 2, true);
        Assert.Equal([2], State.Held);
        Assert.Throws<CampaignException>(() => Yams.PlayAgain(first, 1));
        Yams.Score(ada, 1, YamsBox.Chance); // For someone whose phone is missing.
        Assert.Equal(other.Id, State.TurnId);

        YamsState before = State;
        // The application may still be closing on its own thread when this returns: its settings are saved before.
        Get<SettingsStore>().Dispose();
        await _application.DisposeAsync();
        await using WebApplicationFactory<Program> restarted = Start();
        YamsState after = restarted.Services.GetRequiredService<Room>().State.Yams!;
        Assert.Equal(before.Players.Select(player => player.Total), after.Players.Select(player => player.Total));
        Assert.Equal(before.Last, after.Last);

        restarted.Services.GetRequiredService<TableService>().Close();
        Assert.Null(restarted.Services.GetRequiredService<Room>().State.Yams);
        Assert.Null(restarted.Services.GetRequiredService<SettingsStore>().Read(s => s.Active));
    }

    private static YamsMatch Two() => YamsMatch.Start([("a", "Ada"), ("b", "Bob")], 0);

    private T Get<T>() where T : notnull => _application.Services.GetRequiredService<T>();

    private WebApplicationFactory<Program> Start() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host => host.UseSetting("donnees", _data.Path));
}
