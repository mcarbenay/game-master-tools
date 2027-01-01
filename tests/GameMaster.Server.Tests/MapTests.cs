using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using GameMaster.Server.Teams;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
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

    private WebApplicationFactory<Program> Start() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host => host.UseSetting("donnees", _data.Path));

    private async Task PlayAsync()
    {
        (await _gameMaster.PostAsJsonAsync("/accounts/game-master", new { name = "Ada" }, Cancellation)).EnsureSuccessStatusCode();
        await InstallAsync(_gameMaster);
        _application.Services.GetRequiredService<TableService>().Launch(Campaign, null);
        Maps.Open("m1");
    }

    private static async Task InstallAsync(HttpClient client)
    {
        using MemoryStream file = new();
        await using (ZipArchive archive = new(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            await using (StreamWriter writer = new(archive.CreateEntry("campagne.json").Open()))
                await writer.WriteAsync(Json());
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

    private static string Json() => $$"""
        {"format":1,"exportedAt":"2026-12-31T19:00:00Z","sessions":[],"ambiances":[],
         "campaign":{"id":"{{Campaign}}","name":"La cloche","game":"ars-magica"},
         "scenes":[
          {"id":"s2","name":"Dehors","sessionId":null,"ambianceId":null,"imageId":null,"position":1,"mapId":"m2"},
          {"id":"s3","name":"Ailleurs","sessionId":null,"ambianceId":null,"imageId":null,"position":2,"mapId":"effacee"}],
         "lore":[
          {"id":"f1","type":"pnj","name":"Anselme","knownToPlayers":false,"imageIds":["{{PictureId}}"]},
          {"id":"f2","type":"lieu","name":"Cave","knownToPlayers":true,"imageIds":["{{PictureId}}"]},
          {"id":"f3","type":"lieu","name":"Puits"}],
         "maps":[
          {"id":"m1","name":"Plan de la cave","imageId":"{{PictureId}}","columns":10,"rows":10,"start":{"x":0.1,"y":0.2},
           "rooms":[
            {"id":"r1","name":"Nef","x":0,"y":0,"width":0.5,"height":1,"visible":true},
            {"id":"r2","name":"Crypte","x":0.5,"y":0,"width":0.5,"height":1,"visible":false}],
           "tokens":[{"id":"t1","name":"Anselme","x":0.2,"y":0.2},{"id":"t2","name":"Goule","x":0.7,"y":0.2}]},
          {"id":"m2","name":"Village","imageId":null,"columns":16,"rows":10,"start":{"x":0,"y":0},"rooms":[],"tokens":[]}],
         "medias":[{"id":"{{PictureId}}","name":"Cave","kind":"image","path":"cave.png","size":{{Picture.Length}}}]}
        """;
}
