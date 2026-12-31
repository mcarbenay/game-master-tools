using GameMaster.Server.Ambiance.Scenes;
using GameMaster.Server.Ambiance.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class SceneTests : IDisposable
{
    private static readonly SceneMusic Keep = new(SceneMusicMode.Keep, null, 1f);

    private readonly TemporaryFolder _data = new();
    private readonly SettingsStore _settings;
    private readonly SceneStore _scenes;

    public SceneTests()
    {
        _settings = new SettingsStore(_data.Path, NullLogger<SettingsStore>.Instance);
        _scenes = new SceneStore(_settings);
    }

    public void Dispose()
    {
        _settings.Dispose();
        _data.Dispose();
    }

    [Fact]
    public void Saving_again_replaces_the_scene_at_its_place()
    {
        Scene first = _scenes.Save(new Scene("", "Taverne", "La mine", Keep, [], []));
        _scenes.Save(new Scene("", "Combat", " ", Keep, [], []));

        _scenes.Save(first with { Name = "Auberge" });

        Assert.Equal(["Auberge", "Combat"], _scenes.All.Select(s => s.Name));
        Assert.Null(_scenes.All[1].Scenario);
    }

    [Fact]
    public void A_scene_is_cleaned_and_survives_a_restart()
    {
        _scenes.Save(new Scene(
            "", "  Forêt  ", null, new SceneMusic(SceneMusicMode.Play, "m", 7f),
            [new SceneAmbience("vent", 0.4f), new SceneAmbience("vent", 1f)], ["loup", "loup"]));
        _settings.Dispose();

        using SettingsStore reloaded = new(_data.Path, NullLogger<SettingsStore>.Instance);
        Scene scene = Assert.Single(new SceneStore(reloaded).All);

        Assert.Equal("Forêt", scene.Name);
        Assert.Equal(new SceneMusic(SceneMusicMode.Play, "m", 1f), scene.Music);
        Assert.Equal([new SceneAmbience("vent", 0.4f)], scene.Ambiences);
        Assert.Equal(["loup"], scene.Effects);
    }

    [Fact]
    public void A_scene_needs_a_name() =>
        Assert.Throws<ArgumentException>(() => _scenes.Save(new Scene("", " ", null, Keep, [], [])));
}
