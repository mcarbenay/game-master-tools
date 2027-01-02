using System.Text.Json.Nodes;
using GameMaster.Server.Ambiance.Lights;
using GameMaster.Server.Ambiance.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class LightTests : IAsyncLifetime
{
    private static readonly SceneLight Tavern = new("#ff8000", 0.5f, LightMovement.Candle);

    private readonly TemporaryFolder _data = new();
    private readonly Finder _finder = new();
    private SettingsStore _settings = null!;
    private LightService _lights = null!;
    private FakeWled _lamp = null!;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _settings = new SettingsStore(_data.Path, NullLogger<SettingsStore>.Instance);
        _lights = Start();
        _lamp = await FakeWled.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        _lights.Dispose();
        await _lamp.DisposeAsync();
        _settings.Dispose();
        _data.Dispose();
    }

    [Fact]
    public async Task The_light_of_a_scene_reaches_every_segment_of_the_lamp()
    {
        await PlayAsync();
        _lights.Show(Tavern);
        await UntilAsync(() => (int?)_lamp.State["bri"] == 128);

        JsonArray segments = _lamp.State["seg"]!.AsArray();
        Assert.Equal([0, 3], segments.Select(segment => (int)segment!["id"]!));
        Assert.All(segments, segment =>
        {
            Assert.Equal(3, (int)segment!["fx"]!); // Found by its name.
            Assert.Equal("[[255,128,0],[64,32,0],[0,0,0]]", segment["col"]!.ToJsonString());
        });
        Assert.Equal(20, (int)_lamp.State["tt"]!);
        Assert.False(_lamp.Chunked);
    }

    [Fact]
    public async Task A_scene_without_light_changes_nothing()
    {
        await PlayAsync();
        _lights.Show(Tavern);
        await UntilAsync(() => _lamp.Received.Count == 1);
        _lights.Show(null);
        await Task.Delay(300, Cancellation);
        Assert.Single(_lamp.Received);
        Assert.Equal(Tavern, _lights.State.Light);
    }

    [Fact]
    public async Task The_movement_unknown_to_the_lamp_gives_a_still_colour()
    {
        await PlayAsync();
        _lights.Show(Tavern with { Movement = LightMovement.Water });
        await UntilAsync(() => _lamp.Received.Count == 1);
        Assert.Equal(0, (int)_lamp.State["seg"]![0]!["fx"]!);
    }

    [Theory]
    [InlineData(LightMovement.Fixed, "#0000ff", null, 6, 3, "[[255,128,0],[0,0,255],[0,0,0]]")]
    [InlineData(LightMovement.Flames, "#0000ff", "#00ff00", 5, 4, "[[255,128,0],[0,0,255],[0,255,0]]")]
    [InlineData(LightMovement.Breathing, "#0000ff", null, 2, 0, "[[255,128,0],[0,0,255],[0,0,0]]")]
    [InlineData(LightMovement.Storm, "#0000ff", null, 4, 0, "[[0,0,255],[102,51,0],[0,0,0]]")]
    [InlineData(LightMovement.Storm, null, null, 4, 0, "[[255,255,255],[102,51,0],[0,0,0]]")]
    public async Task Several_colours_are_blended_by_the_lamp(LightMovement movement, string? second, string? third, int effect, int palette, string colors)
    {
        await PlayAsync();
        _lights.Show(Tavern with { Movement = movement, Color2 = second, Color3 = third });
        await UntilAsync(() => _lamp.Received.Count == 1);
        JsonNode segment = _lamp.State["seg"]![0]!;
        Assert.Equal((effect, palette, colors), ((int)segment["fx"]!, (int)segment["pal"]!, segment["col"]!.ToJsonString()));
    }

    [Fact]
    public async Task The_brightness_and_the_switch_apply_to_the_current_light()
    {
        await PlayAsync();
        _lights.Show(Tavern);
        await UntilAsync(() => _lamp.Received.Count == 1);
        _lights.SetBrightness(0.5f);
        await UntilAsync(() => (int?)_lamp.State["bri"] == 64);

        _lights.Switch(false);
        await UntilAsync(() => (bool?)_lamp.State["on"] == false);
        _lights.Show(Tavern with { Color = "#0000ff" });
        await Task.Delay(300, Cancellation);
        Assert.False((bool)_lamp.State["on"]!);
        _lights.Switch(true);
        await UntilAsync(() => (bool?)_lamp.State["on"] == true);
        Assert.Equal("[0,0,255]", _lamp.State["seg"]![0]!["col"]![0]!.ToJsonString());
    }

    [Fact]
    public async Task The_end_of_the_game_gives_the_lamp_back_as_it_was_even_after_a_restart()
    {
        await PlayAsync();
        string before = Shown(0) + Shown(1);
        _lights.Show(Tavern);
        await UntilAsync(() => _lamp.Received.Count == 1);

        _lights.Dispose();
        _settings.Update(s => s.Active = new(null, null, null));
        _settings.Dispose();
        _settings = new SettingsStore(_data.Path, NullLogger<SettingsStore>.Instance);
        _lights = Start();
        await UntilAsync(() => _lights.State.Lamps[0].Reachable);
        _lights.LeaveScenes(playing: false);
        await UntilAsync(() => _settings.Read(s => s.Lamps[0].Before) is null);
        Assert.Equal((100, before), ((int)_lamp.State["bri"]!, Shown(0) + Shown(1)));

        // Nobody plays: the lamp belongs to the house again.
        int received = _lamp.Received.Count;
        _lights.Show(Tavern);
        await Task.Delay(300, Cancellation);
        Assert.Equal(received, _lamp.Received.Count);
    }

    [Fact]
    public async Task A_role_on_a_segment_leaves_the_others_and_the_lamp_alone()
    {
        await PlayAsync();
        await _lights.SetUsesAsync("aabbccddeeff", [new LampUse(3, LightRole.Ambiance)]);
        string other = Segment(0);
        string before = Shown(1);
        _lights.Show(Tavern with { Power = 0.2f });
        await UntilAsync(() => (int)_lamp.State["seg"]![1]!["fx"]! == 3);
        // 20 % of the light, on a lamp already at 100 out of 255.
        Assert.Equal((100, 130, other), ((int)_lamp.State["bri"]!, (int)_lamp.State["seg"]![1]!["bri"]!, Segment(0)));
        _lights.SetBrightness(0.5f);
        await UntilAsync(() => (int)_lamp.State["seg"]![1]!["bri"]! == 65);

        _lights.Switch(false);
        await UntilAsync(() => !(bool)_lamp.State["seg"]![1]!["on"]!);
        Assert.True((bool)_lamp.State["on"]!);
        _lights.LeaveScenes(playing: false);
        await UntilAsync(() => (bool)_lamp.State["seg"]![1]!["on"]!);
        Assert.Equal((before, other), (Shown(1), Segment(0)));
        Assert.Equal(["Anneau", "0-12", "12-24"], new[] { _lights.State.Lamps[0].Name }.Concat(_lights.State.Lamps[0].Segments.Select(one => $"{one.Start}-{one.Stop}")));
    }

    [Fact]
    public async Task A_lamp_that_was_off_lights_only_the_segment_with_a_role()
    {
        _lamp.State["on"] = false;
        await PlayAsync();
        await _lights.SetUsesAsync("aabbccddeeff", [new LampUse(3, LightRole.Ambiance)]);
        _lights.Show(Tavern);
        await UntilAsync(() => (bool)_lamp.State["on"]!);
        Assert.Equal((false, true, 128), ((bool)_lamp.State["seg"]![0]!["on"]!, (bool)_lamp.State["seg"]![1]!["on"]!, (int)_lamp.State["seg"]![1]!["bri"]!));
        _lights.LeaveScenes(playing: false);
        await UntilAsync(() => !(bool)_lamp.State["on"]!);
        Assert.Equal((100, true), ((int)_lamp.State["bri"]!, (bool)_lamp.State["seg"]![0]!["on"]!));
    }

    [Fact]
    public async Task Changing_the_roles_during_the_game_gives_back_what_is_no_longer_used()
    {
        await PlayAsync();
        string before = Shown(0);
        _lights.Show(Tavern);
        await UntilAsync(() => _lamp.Received.Count == 1);
        await _lights.SetUsesAsync("aabbccddeeff", [new LampUse(3, LightRole.Ambiance)]);
        await UntilAsync(() => _lamp.Received.Count == 3);
        Assert.Equal((before, 3), (Shown(0), (int)_lamp.State["seg"]![1]!["fx"]!));

        await _lights.SetUsesAsync("aabbccddeeff", []);
        int received = _lamp.Received.Count;
        _lights.Show(Tavern with { Color = "#00ff00" });
        await Task.Delay(300, Cancellation);
        Assert.Equal(received, _lamp.Received.Count);
        await Assert.ThrowsAsync<ArgumentException>(() => _lights.SetUsesAsync("aabbccddeeff", [new LampUse(null, LightRole.Ambiance), new LampUse(3, LightRole.Ambiance)]));
    }

    [Fact]
    public async Task A_preset_goes_on_after_the_game()
    {
        _lamp.State["ps"] = 4;
        await PlayAsync();
        _lights.Show(Tavern);
        await UntilAsync(() => _lamp.Received.Count == 1);
        _lights.LeaveScenes(playing: false);
        await UntilAsync(() => _lamp.Received.Count == 2);
        Assert.Equal(4, (int)_lamp.Received[1]["ps"]!);
        Assert.DoesNotContain("seg", _lamp.Received[1]);
    }

    [Fact]
    public async Task A_lamp_plugged_back_in_shows_the_scene_of_the_moment()
    {
        await PlayAsync();
        int port = new Uri("http://" + _lamp.Address).Port;
        await _lamp.DisposeAsync();
        await UntilAsync(() => !_lights.State.Lamps[0].Reachable);
        _lights.Show(Tavern);
        _lights.Show(Tavern with { Color = "#00ff00" });

        _lamp = await FakeWled.StartAsync(port: port);
        await UntilAsync(() => _lamp.Received.Count == 1);
        Assert.Equal("[0,255,0]", _lamp.State["seg"]![0]!["col"]![0]!.ToJsonString());
        await UntilAsync(() => _lights.State.Lamps[0].Reachable); // Told once the lamp has answered.
    }

    [Fact]
    public async Task Trying_a_lamp_makes_it_blink_then_gives_it_back()
    {
        await _lights.AddAsync(_lamp.Address, Cancellation);
        string before = Shown(0) + Shown(1);
        await _lights.BlinkAsync("aabbccddeeff");
        Assert.Equal([true, false, true, false, true, false, true], _lamp.Received.Select(body => (bool)body["on"]!));
        Assert.Equal(before, Shown(0) + Shown(1));

        string other = Segment(0);
        await _lights.BlinkAsync("aabbccddeeff", 3);
        Assert.Equal((before, other), (Shown(0) + Shown(1), Segment(0)));
    }

    [Fact]
    public async Task The_search_offers_new_lamps_and_follows_the_known_ones()
    {
        await using FakeWled other = await FakeWled.StartAsync("112233445566");
        await _lights.AddAsync($" http://{_lamp.Address}/ ", Cancellation);
        _settings.Update(s => s.Lamps[0] = s.Lamps[0] with { Address = "127.0.0.1:1" });
        _lights.Dispose();
        _lights = Start();

        _finder.Addresses = [_lamp.Address, other.Address, "127.0.0.1:1"];
        Assert.Equal([new FoundLamp("Anneau", other.Address)], await _lights.SearchAsync(Cancellation));
        Assert.Equal(_lamp.Address, Assert.Single(_lights.State.Lamps).Address);

        await _lights.RemoveAsync("aabbccddeeff");
        Assert.Empty(_lights.State.Lamps);
    }

    [Theory]
    [InlineData("")]
    [InlineData("192.168.1.50/json")]
    [InlineData("someone@192.168.1.50")]
    [InlineData("127.0.0.1:1")]
    public async Task An_address_without_lamp_is_refused(string address)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _lights.AddAsync(address, Cancellation));
        Assert.Empty(_lights.State.Lamps);
    }

    [Theory]
    [InlineData("#FF8000", 50f, "bougie", LightMovement.Candle)]
    [InlineData("#ff8000", 50f, null, LightMovement.Fixed)]
    [InlineData("#ff8000", 50f, "aurore", LightMovement.Fixed)]
    public void The_light_of_a_campaign_is_read(string color, float power, string? movement, LightMovement expected)
    {
        Assert.Equal(new SceneLight("#ff8000", 0.5f, expected), SceneLight.Of(color, power, movement));
        Assert.Null(SceneLight.Of("red", power, movement));
        Assert.Equal(new SceneLight("#ff8000", 0.5f, expected, "#00ff00"), SceneLight.Of(color, power, movement, "red", "#00FF00"));
    }

    private string Segment(int index) => _lamp.State["seg"]![index]!.ToJsonString();

    /// <summary>What can be seen of a segment.</summary>
    private string Shown(int index)
    {
        JsonNode segment = _lamp.State["seg"]![index]!;
        return $"{segment["on"]} {segment["bri"]} {segment["fx"]} {segment["col"]!.ToJsonString()}";
    }

    private LightService Start()
    {
        LightService lights = new(_settings, _finder, TimeProvider.System, NullLogger<LightService>.Instance) { CheckEvery = TimeSpan.FromMilliseconds(100) };
        lights.StartAsync(CancellationToken.None);
        return lights;
    }

    private async Task PlayAsync()
    {
        await _lights.AddAsync(_lamp.Address, Cancellation);
        _lights.LeaveScenes(playing: true);
        await UntilAsync(() => _lights.State.Lamps[0].Reachable);
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (int attempt = 0; attempt < 200 && !condition(); attempt++)
            await Task.Delay(50, Cancellation);
        Assert.True(condition());
    }

    private sealed class Finder : ILampFinder
    {
        public IReadOnlyList<string> Addresses { get; set; } = [];

        public Task<IReadOnlyList<string>> SearchAsync(CancellationToken cancellation) => Task.FromResult(Addresses);
    }
}
