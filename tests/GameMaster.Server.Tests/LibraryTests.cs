using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class LibraryTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("musiques/theme.mp3", SoundCategory.Music, null, "Theme")]
    [InlineData("Ambiances/foret/pluie_fine.ogg", SoundCategory.Ambience, "Foret", "Pluie fine")]
    [InlineData("effets/orage/tonnerre.WAV", SoundCategory.Effect, "Orage", "Tonnerre")]
    [InlineData("donjon/combat.flac", SoundCategory.Music, "Donjon", "Combat")]
    [InlineData("seul.wav", SoundCategory.Music, null, "Seul")]
    public void Folders_give_category_and_group(string file, SoundCategory category, string? group, string name)
    {
        _folder.Write(file);

        Sound sound = Assert.Single(Scan());

        Assert.Equal((category, group, name), (sound.Category, sound.Group, sound.Name));
    }

    [Fact]
    public void Files_that_are_not_sounds_are_ignored()
    {
        _folder.Write("musiques/pochette.jpg");
        _folder.Write("musiques/.cache.mp3");

        Assert.Empty(Scan());
    }

    [Fact]
    public void A_chosen_category_wins_and_ids_are_stable()
    {
        _folder.Write("effets/vent.wav");
        string id = Assert.Single(Scan()).Id;

        Sound sound = Assert.Single(SoundScanner.Scan(
            new SoundFolder { Path = _folder.Path, Category = SoundCategory.Music },
            asked => asked == id ? SoundCategory.Ambience : null));

        Assert.Equal((id, SoundCategory.Ambience), (sound.Id, sound.Category));
    }

    [Fact]
    public void An_unreachable_folder_keeps_its_known_sounds()
    {
        using TemporaryFolder data = new();
        string share = Path.Combine(_folder.Path, "partage");
        _folder.Write("partage/musiques/theme.mp3");
        using SettingsStore settings = CreateSettings(data);
        settings.Update(s => s.Folders = [new SoundFolder { Path = share }]);
        using SoundLibrary library = new(settings, NullLogger<SoundLibrary>.Instance);
        library.Rescan();

        Directory.Move(share, share + "-coupe");
        library.Rescan();

        Assert.Single(library.All);
    }

    [Fact]
    public async Task Network_sounds_play_from_a_copy_that_follows_the_original()
    {
        using TemporaryFolder data = new();
        using SettingsStore settings = CreateSettings(data);
        LocalCopies copies = new(settings, NullLogger<LocalCopies>.Instance);
        string original = _folder.Write("theme.mp3", "un");
        Sound sound = new("abc", "Theme", null, SoundCategory.Music) { FilePath = original, CopyBeforePlaying = true };

        string first = await copies.PrepareAsync(sound);
        File.WriteAllText(original, "deux");
        string second = await copies.PrepareAsync(sound);
        File.Delete(original);
        string offline = await copies.PrepareAsync(sound);

        Assert.StartsWith(data.Path, first);
        Assert.False(File.Exists(first));
        Assert.Equal("deux", File.ReadAllText(second));
        Assert.Equal(second, offline);
    }

    [Fact]
    public void Settings_survive_a_restart()
    {
        using TemporaryFolder data = new();
        using (SettingsStore settings = CreateSettings(data))
        {
            settings.Update(s => s.OutputName = "Enceinte USB");
            settings.UpdateSound("abc", p => p.Volume = 0.3f);
        }

        using SettingsStore reloaded = CreateSettings(data);

        Assert.Equal("Enceinte USB", reloaded.Read(s => s.OutputName));
        Assert.Equal(0.3f, reloaded.ReadSound("abc").Volume);
        Assert.True(Directory.Exists(Path.Combine(data.Path, "sons", "effets")));
    }

    private List<Sound> Scan() => SoundScanner.Scan(new SoundFolder { Path = _folder.Path }, _ => null);

    private static SettingsStore CreateSettings(TemporaryFolder data) =>
        new(data.Path, NullLogger<SettingsStore>.Instance);
}
