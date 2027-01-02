using System.IO.Compression;
using System.Security.Cryptography;
using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Lights;
using GameMaster.Server.Ambiance.Scenes;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Table;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class CampaignTests : IAsyncDisposable
{
    private const string Id = "01a2cd87-347f-77f8-91be-7e2c1b53da97";
    private static readonly byte[] Sound = [1, 2, 3];
    private static readonly string SoundId = Convert.ToHexStringLower(SHA256.HashData(Sound));

    private readonly TemporaryFolder _data = new();
    private readonly SettingsStore _settings;
    private readonly CampaignFolder _folder;

    public CampaignTests()
    {
        _settings = new SettingsStore(_data.Path, NullLogger<SettingsStore>.Instance);
        _folder = new CampaignFolder(_settings, NullLogger<CampaignFolder>.Instance);
    }

    public ValueTask DisposeAsync()
    {
        _settings.Dispose();
        _data.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Installs_a_campaign_and_finds_it_again()
    {
        await _folder.LoadAllAsync();
        (CampaignContent content, int missing) = await InstallAsync(Json(), Sound);

        Assert.Equal(0, missing);
        Sound sound = Assert.Single(CampaignAmbiance.SoundsOf(content, media => _folder.MediaPath(Id, media)));
        Assert.Equal((SoundId, "Pluie", SoundCategory.Ambience), (sound.Id, sound.Name, sound.Category));
        Assert.Equal("La cloche", Assert.Single(await _folder.LoadAllAsync()).Campaign.Name);
    }

    [Fact]
    public async Task Installing_again_replaces_the_campaign()
    {
        await _folder.LoadAllAsync();
        await InstallAsync(Json(), Sound);
        await InstallAsync(Json().Replace("La cloche", "Le glas"), Sound);
        Assert.Equal("Le glas", Assert.Single(await _folder.LoadAllAsync()).Campaign.Name);
    }

    [Fact]
    public async Task Counts_a_damaged_sound_and_goes_on()
    {
        await _folder.LoadAllAsync();
        (CampaignContent content, int missing) = await InstallAsync(Json(), [9]);
        Assert.Equal(1, missing);
        Assert.Empty(CampaignAmbiance.SoundsOf(content, media => _folder.MediaPath(Id, media)));
    }

    [Theory]
    [InlineData("\"format\":1", "\"format\":2")]
    [InlineData(Id, "../../ailleurs")]
    [InlineData("pluie.ogg", "pluie.o g")]
    [InlineData("\"scenes\":", "\"autre\":")]
    public async Task Refuses_what_it_cannot_read_and_keeps_the_installed_version(string before, string after)
    {
        await _folder.LoadAllAsync();
        await InstallAsync(Json(), Sound);
        string json = Json().Replace(before, after);
        Assert.NotEqual(Json(), json);
        await Assert.ThrowsAsync<CampaignException>(() => InstallAsync(json, Sound));
        Assert.Single(await _folder.LoadAllAsync());
    }

    [Fact]
    public async Task Shows_the_scenes_of_the_session_then_what_fits_anywhere()
    {
        await _folder.LoadAllAsync();
        (CampaignContent content, _) = await InstallAsync(Json(), Sound);
        List<Scene> scenes = CampaignAmbiance.ScenesOf(content, "s1");

        Assert.Equal(
            [("Route", "Village"), ("Parvis", "Village"), ("Muette", "Village"), ("Perdue", "Village"), ("Auberge", null), ("Bagarre", null)],
            scenes.Select(scene => (scene.Name, scene.Scenario)));
        Assert.All(scenes, scene => Assert.True(scene.Locked));
        Assert.Equal([false, false, true, true, false, false], scenes.Select(scene => scene.KeepSound));
        Assert.Equal(0.4f, scenes[0].Ambiences[0].Volume);
        Assert.Equal(new SceneLight("#3355ff", 0.4f, LightMovement.Storm), scenes[0].Light);
        Assert.Null(scenes[^1].Light);
        Assert.Equal(["Auberge", "Bagarre"], CampaignAmbiance.ScenesOf(content, null).Select(scene => scene.Name));
    }

    [Fact]
    public async Task Tells_the_story_of_the_session_with_every_entry()
    {
        await _folder.LoadAllAsync();
        string json = Json()
            .Replace("\"lore\":[]", "\"lore\":[{\"id\":\"f1\",\"type\":\"pnj\",\"name\":\"Anselme\",\"text\":\"Il ment.\",\"knownToPlayers\":true,\"acting\":\"Voix basse\",\"rolls\":\"Ruse +5\"}]")
            .Replace("\"name\":\"Village\",", "\"name\":\"Village\",\"truth\":\"Le curé a fait le coup.\",")
            .Replace("\"name\":\"Route\",", "\"name\":\"Route\",\"text\":\"Il pleut.\",\"loreIds\":[\"f1\"],");
        Story story = Story.Of((await InstallAsync(json, Sound)).Content, "s1");

        Assert.Equal("Le curé a fait le coup.", story.Session!.Truth);
        Assert.Equal(["Route", "Parvis", "Muette", "Perdue", "Auberge"], story.Scenes.Select(scene => scene.Name));
        Assert.Equal(("Il pleut.", "f1"), (story.Scenes[0].Text, Assert.Single(story.Scenes[0].LoreIds!)));
        Assert.Equal(("Voix basse", "Ruse +5"), (Assert.Single(story.Lore).Acting, story.Lore[0].Rolls));
    }

    private async Task<(CampaignContent Content, int Missing)> InstallAsync(string json, byte[] sound)
    {
        string file = Path.Combine(_data.Path, "recu.vcampaign");
        await using (ZipArchive archive = new(File.Create(file), ZipArchiveMode.Create))
        {
            await using (StreamWriter writer = new(archive.CreateEntry("campagne.json").Open()))
                await writer.WriteAsync(json);
            await using Stream entry = archive.CreateEntry($"medias/{SoundId}.ogg").Open();
            await entry.WriteAsync(sound);
        }
        return await _folder.InstallAsync(file, CancellationToken.None);
    }

    private static string Json() => $$"""
        {"format":1,"exportedAt":"2026-12-31T19:00:00Z","lore":[],"maps":[],
         "campaign":{"id":"{{Id}}","name":"La cloche","game":"ars-magica"},
         "sessions":[{"id":"s2","name":"Crypte","position":2},{"id":"s1","name":"Village","position":1}],
         "scenes":[
          {"id":"c1","name":"Parvis","sessionId":"s1","ambianceId":"a1","imageId":null,"position":2},
          {"id":"c2","name":"Route","sessionId":"s1","ambianceId":"a1","imageId":null,"position":1.5},
          {"id":"c3","name":"Muette","sessionId":"s1","ambianceId":null,"imageId":null,"position":3},
          {"id":"c4","name":"Perdue","sessionId":"s1","ambianceId":"effacee","imageId":null,"position":4},
          {"id":"c5","name":"Crypte","sessionId":"s2","ambianceId":"a1","imageId":null,"position":1},
          {"id":"c6","name":"Auberge","sessionId":null,"ambianceId":"a1","imageId":null,"position":1}],
         "ambiances":[
          {"id":"a1","name":"Pluie","music":{"mode":"garder","mediaId":null,"volume":70},
           "backgrounds":[{"mediaId":"{{SoundId}}","volume":40}],"effectIds":[],"light":{"color":"#3355ff","power":40,"movement":"orage"},"general":false},
          {"id":"a2","name":"Bagarre","music":{"mode":"silence","mediaId":null,"volume":70},
           "backgrounds":[],"effectIds":[],"light":null,"general":true}],
         "medias":[{"id":"{{SoundId}}","name":"Pluie","kind":"fond","path":"fonds/pluie.ogg","size":3}]}
        """;
}
