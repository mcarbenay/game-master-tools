using GameMaster.Server.Ambiance.Settings;

namespace GameMaster.Server.Ambiance.Library;

/// <summary>Local copies of the sounds that live on a network share.</summary>
public sealed class LocalCopies(SettingsStore settings, ILogger<LocalCopies> logger)
{
    private readonly string _directory = Path.Combine(settings.DataDirectory, "copies");
    private readonly SemaphoreSlim _copying = new(1);

    /// <summary>Returns the path to play, copying the file first when its folder asks for it.</summary>
    public async Task<string> PrepareAsync(Sound sound)
    {
        if (!sound.CopyBeforePlaying)
            return sound.FilePath;

        Directory.CreateDirectory(_directory);
        string extension = Path.GetExtension(sound.FilePath);
        FileInfo source = new(sound.FilePath);
        if (!source.Exists)
        {
            string? known = Directory.EnumerateFiles(_directory, $"{sound.Id}-*{extension}").FirstOrDefault();
            return known ?? throw new FileNotFoundException(Texts.Say($"Le fichier réseau est inaccessible."), sound.FilePath);
        }

        string copy = Path.Combine(_directory, $"{sound.Id}-{source.LastWriteTimeUtc.Ticks}-{source.Length}{extension}");
        await _copying.WaitAsync();
        try
        {
            if (File.Exists(copy))
                return copy;

            string temporary = copy + ".tmp";
            await using (FileStream input = source.OpenRead())
            await using (FileStream output = File.Create(temporary))
                await input.CopyToAsync(output);
            string[] olds = Directory.GetFiles(_directory, $"{sound.Id}-*{extension}");
            File.Move(temporary, copy, overwrite: true);
            foreach (string old in olds)
                TryDelete(old);
            logger.LogInformation("Copie locale de {Name}", sound.Name);
            return copy;
        }
        finally
        {
            _copying.Release();
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (IOException)
        {
            // Windows refuses while the old version is playing. It only wastes a little space.
        }
    }
}
