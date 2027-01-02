using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Characters;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using GameMaster.Server.Teams;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Viginti.Rules;
using Xunit;

namespace GameMaster.Server.Tests;

/// <summary>A map of 10 by 10 cells: the nave on the left is visible, the crypt on the right is hidden.</summary>
public sealed class MapTests : IAsyncDisposable
{
    private const string Campaign = "01a2cd87-347f-77f8-91be-7e2c1b53da97";
    private static readonly byte[] Picture = Draw();
    private static readonly string PictureId = Convert.ToHexStringLower(SHA256.HashData(Picture));

    private readonly TemporaryFolder _data = new();
    private readonly WebApplicationFactory<Program> _application;
    private readonly HttpClient _gameMaster;

    public MapTests()
    {
        _application = Start();
        _gameMaster = _application.CreateClient();
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;
    private MapTable Maps => _application.Services.GetRequiredService<MapTable>();
    private Room Room => _application.Services.GetRequiredService<Room>();

    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
        _data.Dispose();
    }

    [Fact]
    public async Task Nothing_hidden_leaves_for_the_players()
    {
        await PlayAsync();
        Room.Screen = ScreenMode.Map;

        string state = JsonSerializer.Serialize(Room.State, AppJson.File);
        Assert.Contains("Nef", state);
        Assert.Contains("Anselme", state);
        foreach (string secret in new[] { "Crypte", "r2", "Goule", "t2", "Plan de la cave" })
            Assert.DoesNotContain(secret, state);

        // The picture is red on the left and white on the right.
        using HttpClient stranger = _application.CreateClient();
        Assert.True(IsRed(await PixelAsync(stranger, 0.25f)));
        Assert.True(IsDark(await PixelAsync(stranger, 0.75f)));
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/table/maps/m1/image", Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/table/map/players", Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _gameMaster.GetAsync("/table/maps/m1/image", Cancellation)).StatusCode);
    }

    [Fact]
    public async Task Revealing_a_room_shows_it_with_its_tokens()
    {
        await PlayAsync();
        Room.Screen = ScreenMode.Map;
        string? before = Room.State.Map!.Image;
        Maps.ShowRoom("m1", "r2", true);

        ShownMap map = Room.State.Map!;
        Assert.NotEqual(before, map.Image);
        Assert.Equal(["Nef", "Crypte"], map.Rooms.Select(room => room.Name));
        Assert.Contains(map.Tokens, token => token.Name == "Goule");
        Assert.False(IsDark(await PixelAsync(_gameMaster, 0.75f)));

        Maps.ShowRoom("m1", "r1", false);
        Assert.Equal(["Goule"], Room.State.Map!.Tokens.Select(token => token.Name));
        Assert.True(IsDark(await PixelAsync(_gameMaster, 0.25f)));
    }

    [Theory]
    [InlineData(ScreenMode.Black)]
    [InlineData(ScreenMode.Scene)]
    [InlineData(ScreenMode.Join)]
    public async Task Another_screen_cuts_the_map_and_its_picture(ScreenMode mode)
    {
        await PlayAsync();
        Room.Screen = ScreenMode.Map;
        Room.Screen = mode;
        Assert.Null(Room.State.Map);
        Assert.Equal(HttpStatusCode.NotFound, (await _gameMaster.GetAsync("/room/map", Cancellation)).StatusCode);
    }

    [Fact]
    public async Task The_picture_of_an_entry_is_shown_without_giving_away_its_name()
    {
        await PlayAsync();
        using HttpClient player = _application.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await player.GetAsync($"/table/entries/f1/images/{PictureId}", Cancellation)).StatusCode);
        Assert.Equal(Picture, await _gameMaster.GetByteArrayAsync($"/table/entries/f1/images/{PictureId}", Cancellation));
        Assert.Equal(HttpStatusCode.NotFound, (await _gameMaster.GetAsync($"/table/entries/f3/images/{PictureId}", Cancellation)).StatusCode);
        string shown = $"/room/pictures/{PictureId}";
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(shown, Cancellation)).StatusCode);

        Room.ShowPicture(PictureId, "f1");
        Assert.Equal(ScreenMode.Scene, Room.State.Screen);
        Assert.Equal(new ShownPicture(PictureId, "", shown, false), Assert.Single(Room.State.Pictures));
        Assert.Equal(Picture, await player.GetByteArrayAsync(shown, Cancellation));
        Room.ShowPicture(PictureId, "f2");
        Room.Screen = ScreenMode.Map;
        Assert.NotNull(Room.State.Map);
        Assert.Equal("Cave", Assert.Single(Room.State.Pictures).Title);
        Room.Screen = ScreenMode.Black;
        Assert.Empty(Room.State.Pictures);
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(shown, Cancellation)).StatusCode);
        Room.ShowPicture(PictureId, "f2");
        Assert.Equal(ScreenMode.Map, Room.State.Screen);
        Room.HidePicture(PictureId);
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(shown, Cancellation)).StatusCode);
    }

    [Fact]
    public async Task A_token_goes_to_the_cell_touched_and_disappears_in_a_hidden_room()
    {
        await PlayAsync();
        Maps.MoveToken("m1", "t1", 0.37, 1.2);
        OpenToken moved = Maps.State.Open!.Tokens.Single(token => token.Id == "t1");
        Assert.Equal((0.3, 0.9, true), (moved.X, moved.Y, moved.Visible));

        Maps.MoveToken("m1", "t1", 0.5, 0);
        Assert.DoesNotContain(Maps.State.Open!.Players.Tokens, token => token.Id == "t1");
        Assert.Throws<CampaignException>(() => Maps.MoveToken("m1", "unknown", 0, 0));
    }

    [Fact]
    public async Task The_players_start_side_by_side()
    {
        await PlayAsync();
        foreach (string name in new[] { "Bob", "Cléo", "Dan" })
            _application.Services.GetRequiredService<PeopleStore>().Join(name);
        Assert.Equal(
            [("Bob", 0.1, 0.2), ("Cléo", 0.2, 0.2), ("Dan", 0.1, 0.3)],
            Maps.State.Open!.Tokens.Where(token => token.Player).Select(token => (token.Name, token.X, token.Y)));
    }

    [Fact]
    public async Task Installing_again_and_restarting_keep_the_game_where_it_was()
    {
        await PlayAsync();
        Maps.ShowRoom("m1", "r2", true);
        Maps.MoveToken("m1", "t2", 0.95, 0.95);
        await InstallAsync(_gameMaster);
        Check(Maps.State);

        _application.Services.GetRequiredService<SettingsStore>().Dispose(); // Writes at once.
        _application.Services.GetRequiredService<TeamStore>().Dispose();
        await using WebApplicationFactory<Program> restarted = Start();
        Check(restarted.Services.GetRequiredService<MapTable>().State);

        static void Check(MapsState state)
        {
            Assert.True(state.Open!.Rooms[1].Visible);
            Assert.Equal((0.9, 0.9), (state.Open.Tokens[1].X, state.Open.Tokens[1].Y));
        }
    }

    [Fact]
    public async Task The_map_of_a_scene_opens_with_it()
    {
        await PlayAsync();
        Assert.True(Maps.OpenForScene("s2"));
        Assert.Equal("m2", Maps.State.Open!.Id);
        Assert.False(Maps.OpenForScene("s3"));
        Assert.Equal("m2", Maps.State.Open!.Id);
    }

    [Fact]
    public async Task A_map_without_rooms_is_shown_whole()
    {
        await PlayAsync();
        Room.Screen = ScreenMode.Map;
        Maps.Open("m2");
        Maps.LayItem("m2", "table", 0.5, 0.5);
        Assert.False(IsDark(await PixelAsync(_gameMaster, 0.75f)));
        Assert.Empty(Room.State.Map!.Rooms);
        Assert.Equal("Table", Assert.Single(Room.State.Map!.Items).Name);
    }

    [Fact]
    public async Task An_item_that_blocks_leaves_no_room_for_a_token()
    {
        await PlayAsync();
        // A corner: "##" over "#.", from the cell 3, 3. Turned once: "##" over ".#".
        Maps.LayItem("m1", "table", 0.45, 0.45);
        string id = Laid("Table").Id;
        Assert.Equal((0.3, 0.3), (Laid("Table").X, Laid("Table").Y));
        Maps.MoveToken("m1", "t1", 0.45, 0.45);
        Assert.Throws<CampaignException>(() => Maps.MoveToken("m1", "t1", 0.35, 0.45));
        Maps.MoveToken("m1", "t1", 0.35, 0.45, anyway: true);

        Maps.TurnItem("m1", id);
        Assert.Equal(["##", ".#"], Laid("Table").Shape);
        Maps.MoveToken("m1", "t1", 0.35, 0.45);
        Maps.LayItem("m1", "rug", 0.15, 0.85);
        Maps.MoveToken("m1", "t1", 0.15, 0.85);

        Maps.MoveItem("m1", id, 1, 1);
        Assert.Equal((0.8, 0.8), (Laid("Table").X, Laid("Table").Y));
        Maps.RemoveItem("m1", id);
        Assert.DoesNotContain(Maps.State.Open!.Items, item => item.Id == id);
    }

    [Fact]
    public async Task A_prepared_item_stays_where_the_game_left_it()
    {
        await PlayAsync();
        Assert.Equal(0.6, Laid("Autel").X);
        Maps.MoveItem("m1", "o1", 0.05, 0.05);
        await InstallAsync(_gameMaster);
        Assert.Equal(0, Laid("Autel").X);
        Maps.RemoveItem("m1", "o1");
        await InstallAsync(_gameMaster);
        Assert.DoesNotContain(Maps.State.Open!.Items, item => item.Id == "o1");
        Assert.Throws<CampaignException>(() => Maps.MoveItem("m1", "o1", 0, 0));
        Assert.Throws<CampaignException>(() => Maps.LayItem("m1", "unknown", 0, 0));
    }

    [Fact]
    public async Task The_players_only_get_the_pictures_of_what_they_see()
    {
        await PlayAsync();
        Room.Screen = ScreenMode.Map;
        using HttpClient stranger = _application.CreateClient();
        string shown = $"/room/map/pictures/{PictureId}";
        Assert.Empty(Room.State.Map!.Items); // The altar is in the crypt.
        Assert.Equal(HttpStatusCode.NotFound, (await _gameMaster.GetAsync($"/table/map/pictures/{new string('a', 64)}", Cancellation)).StatusCode);

        // The priest has a pawn, in the nave.
        Assert.Equal(shown, Assert.Single(Room.State.Map!.Tokens).Image);
        Assert.Equal(HttpStatusCode.OK, (await stranger.GetAsync(shown, Cancellation)).StatusCode);
        Maps.Hide("m1", "t1", true);
        Assert.Empty(Room.State.Map!.Tokens);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(shown, Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync($"/table/map/pictures/{PictureId}", Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _gameMaster.GetAsync($"/table/map/pictures/{PictureId}", Cancellation)).StatusCode);

        Maps.ShowRoom("m1", "r2", true);
        Assert.Equal(shown, Assert.Single(Room.State.Map!.Items).Image);
        Assert.Equal(HttpStatusCode.OK, (await stranger.GetAsync(shown, Cancellation)).StatusCode);
        // Half of it back in a hidden room would give the other half away.
        Maps.ShowRoom("m1", "r2", false);
        Maps.MoveItem("m1", "o1", 0.5, 0.5);
        Assert.Equal((0.4, false), (Laid("Autel").X, Laid("Autel").Visible));
        Room.Screen = ScreenMode.Black;
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(shown, Cancellation)).StatusCode);
    }

    [Fact]
    public async Task States_follow_a_character_and_stay_with_the_others()
    {
        await PlayAsync();
        PeopleStore people = _application.Services.GetRequiredService<PeopleStore>();
        people.Join("Bob");
        string bob = people.All.Single(person => person.Name == "Bob").Id;
        TeamStore teams = _application.Services.GetRequiredService<TeamStore>();
        teams.AddCharacter(teams.Read(all => all.Keys.Single()), "Flambeau", [bob]);

        Maps.SetState("m1", bob, "blessed", true);
        Maps.SetState("m1", "t1", "prone", true);
        Maps.AddState("m1", "t1", " Possédé ", good: false);
        Assert.Equal(["blessed"], States(bob));
        Assert.Equal(2, States("t1").Count);
        TokenState own = Maps.State.States.Single(state => state.Own);
        Assert.Equal(("Possédé", false), (own.Name, own.Good));

        Maps.Open("m2");
        Assert.Equal(["blessed"], States(bob));
        Maps.Open("m1");
        Maps.RemoveState(own.Id);
        Maps.SetState("m1", bob, "blessed", false);
        Assert.Equal(["prone"], States("t1"));
        Assert.Empty(States(bob));
        Assert.Throws<CampaignException>(() => Maps.SetState("m1", "t1", "unknown", true));
        foreach (TokenState state in TokenStates.Common.Where(state => state.Id != "prone").Take(7))
            Maps.SetState("m1", "t1", state.Id, true);
        Assert.Throws<CampaignException>(() => Maps.SetState("m1", "t1", "unconscious", true));

        IReadOnlyList<string> States(string tokenId) =>
            [.. Maps.State.Open!.Tokens.Single(token => token.Id == tokenId).States.Select(state => state.Id)];
    }

    [Fact]
    public async Task What_lasts_on_a_character_needs_no_map_and_outlives_the_fight()
    {
        string bob = await FightAsync("ars-magica");
        CharacterTable characters = _application.Services.GetRequiredService<CharacterTable>();
        Person person = _application.Services.GetRequiredService<PeopleStore>().All.Single(one => one.Id == bob);
        string flambeau = characters.SheetFor(person).Sheet!.Id;
        Maps.NextTurn("m1");

        // First for two rounds, then for good.
        Maps.SetState("m1", bob, "poisoned", true);
        Maps.LimitState("m1", bob, "poisoned", 2);
        Maps.SetCharacterState(flambeau, "poisoned", true);
        int told = 0;
        characters.Changed += () => told++;
        Maps.CountState(flambeau, "poisoned", 3);
        Assert.True(told > 0);
        Maps.AddCharacterState(flambeau, "Malédiction", good: false);
        Maps.EndFight("m1");
        Assert.Equal([("Empoisonné", 3), ("Malédiction", null)], OnSheet());
        Assert.Equal(3, Maps.State.Open!.Tokens.Single(token => token.Id == bob).States[0].Count);

        Maps.CountState(flambeau, "poisoned", -5);
        Assert.Equal(0, OnSheet()[0].Count);
        Assert.Throws<CampaignException>(() => Maps.CountState(flambeau, "blessed", 1));
        Assert.Throws<CampaignException>(() => Maps.SetCharacterState("unknown", "blessed", true));

        // A counter goes with its state.
        Maps.SetCharacterState(flambeau, "poisoned", false);
        Maps.SetCharacterState(flambeau, "poisoned", true);
        Assert.Equal([("Malédiction", null), ("Empoisonné", null)], OnSheet());

        // Another evening, without any game.
        Maps.CountState(flambeau, "poisoned", 2);
        _application.Services.GetRequiredService<TableService>().Close();
        string curse = characters.Open(flambeau, _ => "").States.Single(state => state.Own).Id;
        Maps.RemoveState(curse);
        Assert.Equal(("Empoisonné", 2), Assert.Single(characters.Open(flambeau, _ => "").Sheet.States.Select(state => (state.Name, state.Count))));

        (string Name, int? Count)[] OnSheet() => [.. characters.SheetFor(person).Sheet!.States.Select(state => (state.Name, state.Count))];
    }

    /// <summary>With a character, and a fight against the ghoul.</summary>
    private async Task<string> FightAsync(string? system)
    {
        await PlayAsync(system);
        PeopleStore people = _application.Services.GetRequiredService<PeopleStore>();
        people.Join("Bob");
        string bob = people.All.Single(person => person.Name == "Bob").Id;
        TeamStore teams = _application.Services.GetRequiredService<TeamStore>();
        teams.AddCharacter(teams.Read(all => all.Keys.Single()), "Flambeau", [bob]);
        Maps.StartFight("m1", [bob, "t1", "t2"]);
        return bob;
    }

    private string Turn => $"{Maps.State.Open!.Fight!.Round} {Maps.State.Open.Fight.ActiveId}";

    [Fact]
    public async Task A_fight_goes_from_the_best_initiative_and_counts_the_rounds()
    {
        string bob = await FightAsync(null);
        Maps.SetInitiative("m1", "t2", 12);
        Maps.SetInitiative("m1", "t1", 5);
        Maps.SetInitiative("m1", bob, 5);
        Assert.Null(Maps.State.Open!.Players.Fight);
        Assert.Equal(["t2", bob, "t1"], Maps.State.Open.Fight!.Fighters.Select(fighter => fighter.Id));

        // The ghoul is hidden: nobody seems to act, and then the last one seems to take their time.
        Maps.NextTurn("m1");
        Assert.Equal("1 t2", Turn);
        Assert.Equal((1, null), (Maps.State.Open!.Players.Fight!.Round, Maps.State.Open!.Players.Fight!.ActiveId));
        Assert.Equal([bob, "t1"], Maps.State.Open!.Players.Fight!.Order);
        for (int i = 0; i < 3; i++)
            Maps.NextTurn("m1");
        Assert.Equal("2 t2", Turn);
        Assert.Equal((1, "t1"), (Maps.State.Open!.Players.Fight!.Round, Maps.State.Open!.Players.Fight!.ActiveId));

        Maps.PreviousTurn("m1");
        Assert.Equal("1 t1", Turn);
        Maps.RemoveFighter("m1", "t1");
        Assert.Equal("2 t2", Turn);
        Maps.RemoveFighter("m1", "t2");
        Assert.Equal($"2 {bob}", Turn);
        Maps.EndFight("m1");
        Assert.Null(Maps.State.Open!.Fight);
        Assert.Throws<CampaignException>(() => Maps.NextTurn("m1"));
    }

    [Fact]
    public async Task A_state_lasts_whole_rounds_and_comes_back_with_the_turn()
    {
        string bob = await FightAsync(null);
        Maps.SetInitiative("m1", "t2", 12);
        Maps.SetInitiative("m1", bob, 8);
        Maps.SetInitiative("m1", "t1", 5);
        Maps.NextTurn("m1");
        Maps.NextTurn("m1"); // Bob acts.
        Maps.SetState("m1", "t1", "stunned", true);
        Maps.LimitState("m1", "t1", "stunned", 1);
        Maps.SetState("m1", bob, "fast", true);
        Maps.LimitState("m1", bob, "fast", 2);
        Maps.NextTurn("m1");
        Assert.Equal([1], Left("t1"));
        Assert.Equal([2], Left(bob));
        Maps.NextTurn("m1");
        Assert.Equal([1], Left("t1"));
        Maps.NextTurn("m1"); // Bob again.
        Assert.Empty(Left("t1"));
        Assert.Equal([1], Left(bob));
        Maps.PreviousTurn("m1");
        Assert.Equal([1], Left("t1"));

        // Without the one who gave it, it ends with the next one.
        Maps.RemoveFighter("m1", bob);
        Maps.NextTurn("m1");
        Assert.Equal("2 t1", Turn);
        Assert.Empty(Left("t1"));
        Assert.Equal([1], Left(bob));
        Maps.EndFight("m1");
        Assert.Empty(Left(bob));

        int?[] Left(string id) => [.. Maps.State.Open!.Tokens.Single(token => token.Id == id).States.Select(state => state.Left)];
    }

    [Fact]
    public async Task The_initiative_comes_from_the_phones_and_from_the_dice()
    {
        string bob = await FightAsync("ars-magica");
        CharacterTable characters = _application.Services.GetRequiredService<CharacterTable>();
        _ = Room;
        Person person = _application.Services.GetRequiredService<PeopleStore>().All.Single(one => one.Id == bob);
        Maps.SetInitiativeBonus("m1", "t1", 1000);
        Maps.RollInitiative("m1");
        Assert.True(Maps.State.Open!.Fight!.Fighters.Single(fighter => fighter.Id == "t1").Initiative is >= 1000 or 0);
        Assert.NotNull(Maps.State.Open.Fight.Fighters.Single(fighter => fighter.Id == "t2").Initiative);
        Assert.Null(Maps.State.Open.Fight.Fighters.Single(fighter => fighter.Id == bob).Initiative);

        Maps.AskInitiative("m1");
        Assert.Equal("initiative", characters.SheetFor(person).Sheet!.Ask!.RollId);
        Reading reading = characters.Roll(person, new RollRequest("initiative", ["qik"], null, new Chosen(), [7])).Entry!.Reading;
        Assert.Null(reading.Expected);
        Assert.Equal(7, Maps.State.Open!.Fight!.Fighters.Single(fighter => fighter.Id == bob).Initiative);
        Assert.Throws<CampaignException>(() => Maps.AskInitiative("m1"));
    }

    [Fact]
    public async Task Some_games_read_the_initiative_on_the_sheet()
    {
        string bob = await FightAsync("cthulhu");
        Assert.Equal(50, Maps.State.Open!.Fight!.Fighters.Single(fighter => fighter.Id == bob).Initiative);
        Assert.False(Maps.State.Open.Fight.Rolls);
    }

    [Fact]
    public async Task Painting_reveals_and_hides_over_the_rooms()
    {
        await PlayAsync();
        Room.Screen = ScreenMode.Map;
        Assert.False(Room.State.Map!.Freehand);
        Assert.Equal(HttpStatusCode.NotFound, (await _gameMaster.GetAsync("/table/map/shade", Cancellation)).StatusCode);

        // A stroke two cells thick across the crypt, where the ghoul is not, then where it is.
        Maps.Paint("m1", [0.55, 0.5, 0.95, 0.5], 2, visible: true);
        Assert.False(IsDark(await PixelAsync(_gameMaster, 0.75f)));
        Assert.DoesNotContain(Room.State.Map!.Tokens, token => token.Name == "Goule");
        Assert.Equal(["Nef"], Room.State.Map.Rooms.Select(room => room.Name));
        Maps.Paint("m1", [0.6, 0.1, 0.9, 0.1, 0.9, 0.4, 0.6, 0.4], 0, visible: true);
        Assert.Contains(Room.State.Map!.Tokens, token => token.Name == "Goule");
        Assert.Equal(HttpStatusCode.OK, (await _gameMaster.GetAsync("/table/map/shade", Cancellation)).StatusCode);
        using HttpClient stranger = _application.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/table/map/shade", Cancellation)).StatusCode);

        Maps.UndoPaint("m1");
        Assert.DoesNotContain(Room.State.Map!.Tokens, token => token.Name == "Goule");
        Maps.Paint("m1", [0.25, 0.5], 2, visible: false);
        Assert.True(IsDark(await PixelAsync(stranger, 0.25f)));
        Assert.Equal(["Nef"], Room.State.Map.Rooms.Select(room => room.Name));

        // A room shown or hidden as a whole forgets what was painted there.
        Maps.ShowRoom("m1", "r1", true);
        Assert.True(IsRed(await PixelAsync(stranger, 0.25f)));
        Assert.False(Maps.State.Open!.CanUndo);
        Maps.PaintAll("m1", visible: false);
        Assert.Empty(Room.State.Map!.Rooms);
        Assert.Empty(Room.State.Map.Tokens);
        Assert.Throws<CampaignException>(() => Maps.Paint("m1", [0.1, 0.1, double.NaN, 0.2], 1, true));
        Assert.Throws<CampaignException>(() => Maps.Paint("m1", [0.1, 0.1, 0.2, 0.2], 0, true));
    }

    [Fact]
    public async Task A_covered_map_waits_to_be_revealed()
    {
        await PlayAsync();
        Maps.Open("m3");
        Room.Screen = ScreenMode.Map;
        Assert.Empty(Room.State.Map!.Tokens);
        Assert.True(IsDark(await PixelAsync(_gameMaster, 0.5f)));
        Maps.Paint("m3", [0.5, 0.5], 3, visible: true);
        Assert.False(IsDark(await PixelAsync(_gameMaster, 0.5f)));
        Assert.True(IsDark(await PixelAsync(_gameMaster, 0.1f)));
        Assert.Equal((1.5, "m"), (Room.State.Map!.CellSize, Room.State.Map.Unit));
    }

    [Fact]
    public async Task The_common_screen_takes_the_frame_and_the_marks_of_this_map_alone()
    {
        await PlayAsync();
        Maps.Frame("m1", new MapArea(0.95, 0.2, 0.01, 0.5));
        MapArea view = Maps.State.Open!.Players.View!;
        Assert.Equal((0.8, 0.2), (Math.Round(view.X, 3), Math.Round(view.Width, 3)));
        Maps.Frame("m1", null);
        Assert.Null(Maps.State.Open!.Players.View);

        MapMarks marks = new(Pointer: new MapPoint(0.5, 0.5));
        await Room.MarkAsync("m1", marks);
        Assert.Equal(MapMarks.None, Room.Marks);
        Room.Screen = ScreenMode.Map;
        Assert.Equal(marks, Room.Marks);
        await Room.MarkAsync("m2", new MapMarks());
        Assert.Equal(marks, Room.Marks);
        Maps.Open("m2");
        Assert.Equal(MapMarks.None, Room.Marks);
    }

    private OpenItem Laid(string name) => Maps.State.Open!.Items.Single(item => item.Name == name);

    private WebApplicationFactory<Program> Start() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host => host.UseSetting("donnees", _data.Path));

    private async Task PlayAsync(string? system = null)
    {
        (await _gameMaster.PostAsJsonAsync("/accounts/game-master", new { name = "Ada" }, Cancellation)).EnsureSuccessStatusCode();
        await InstallAsync(_gameMaster, system);
        _application.Services.GetRequiredService<TableService>().Launch(Campaign, null);
        Maps.Open("m1");
    }

    private static async Task InstallAsync(HttpClient client, string? system = null)
    {
        using MemoryStream file = new();
        await using (ZipArchive archive = new(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            await using (StreamWriter writer = new(archive.CreateEntry("campagne.json").Open()))
                await writer.WriteAsync(Json(system));
            await using Stream entry = archive.CreateEntry($"medias/{PictureId}.png").Open();
            await entry.WriteAsync(Picture);
        }
        (await client.PostAsync("/table/campaigns", new ByteArrayContent(file.ToArray()), Cancellation)).EnsureSuccessStatusCode();
    }

    private static async Task<SKColor> PixelAsync(HttpClient client, float x)
    {
        using SKBitmap picture = SKBitmap.Decode(await client.GetByteArrayAsync("/room/map", Cancellation));
        return picture.GetPixel((int)(x * picture.Width), picture.Height / 2);
    }

    private static bool IsDark(SKColor color) => color is { Red: < 30, Green: < 30, Blue: < 45 };
    private static bool IsRed(SKColor color) => color is { Red: > 200, Green: < 40, Blue: < 40 };

    private static byte[] Draw()
    {
        using SKSurface surface = SKSurface.Create(new SKImageInfo(200, 200));
        surface.Canvas.Clear(SKColors.White);
        using SKPaint red = new() { Color = SKColors.Red };
        surface.Canvas.DrawRect(0, 0, 100, 200, red);
        using SKImage image = surface.Snapshot();
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static string Json(string? system) => $$"""
        {"format":1,"system":{{(system is null ? "null" : File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Packs", $"{system}.json")))}},"exportedAt":"2026-12-31T19:00:00Z","sessions":[],"ambiances":[],
         "campaign":{"id":"{{Campaign}}","name":"La cloche","game":"ars-magica"},
         "scenes":[
          {"id":"s2","name":"Dehors","sessionId":null,"ambianceId":null,"imageId":null,"position":1,"mapId":"m2"},
          {"id":"s3","name":"Ailleurs","sessionId":null,"ambianceId":null,"imageId":null,"position":2,"mapId":"effacee"}],
         "lore":[
          {"id":"f1","type":"pnj","name":"Anselme","knownToPlayers":false,"imageIds":["{{PictureId}}"],"pawnId":"{{PictureId}}"},
          {"id":"f2","type":"lieu","name":"Cave","knownToPlayers":true,"imageIds":["{{PictureId}}"]},
          {"id":"f3","type":"lieu","name":"Puits"}],
         "maps":[
          {"id":"m1","name":"Plan de la cave","imageId":"{{PictureId}}","columns":10,"rows":10,"start":{"x":0.1,"y":0.2},
           "rooms":[
            {"id":"r1","name":"Nef","x":0,"y":0,"width":0.5,"height":1,"visible":true},
            {"id":"r2","name":"Crypte","x":0.5,"y":0,"width":0.5,"height":1,"visible":false}],
           "tokens":[{"id":"t1","name":"Anselme","x":0.2,"y":0.2},{"id":"t2","name":"Goule","x":0.7,"y":0.2}],
           "items":[{"id":"o1","itemId":"altar","x":0.6,"y":0.5},{"id":"o2","itemId":"deleted","x":0,"y":0}]},
          {"id":"m2","name":"Village","imageId":"{{PictureId}}","columns":16,"rows":10,"start":{"x":0,"y":0},"rooms":[],"tokens":[]},
          {"id":"m3","name":"Grotte","imageId":null,"columns":12,"rows":12,"start":{"x":0,"y":0},"covered":true,"cellSize":1.5,"unit":"m",
           "rooms":[],"tokens":[{"id":"t3","name":"Ours","x":0,"y":0}]}],
         "mapItems":[
          {"id":"altar","name":"Autel","shape":["##"],"imageId":"{{PictureId}}","blocking":true},
          {"id":"table","name":"Table","shape":["##","#."],"imageId":null,"blocking":true},
          {"id":"rug","name":"Tapis","shape":["#"],"imageId":null,"blocking":false}],
         "medias":[{"id":"{{PictureId}}","name":"Cave","kind":"image","path":"cave.png","size":{{Picture.Length}}}]}
        """;
}
