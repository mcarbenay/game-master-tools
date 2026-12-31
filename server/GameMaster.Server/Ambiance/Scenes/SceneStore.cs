using GameMaster.Server.Ambiance.Settings;

namespace GameMaster.Server.Ambiance.Scenes;

public sealed class SceneStore(SettingsStore settings)
{
    private const int MaxNameLength = 60;

    public event Action? Changed;

    public IReadOnlyList<Scene> All => settings.Read(s => s.Scenes.ToArray());

    public Scene Require(string id) =>
        All.FirstOrDefault(s => s.Id == id) ?? throw new KeyNotFoundException("Cette scène n'existe plus.");

    /// <summary>Adds the scene, or replaces the one with the same id at the same place.</summary>
    public Scene Save(Scene scene)
    {
        Scene clean = Clean(scene);
        settings.Update(s =>
        {
            int index = s.Scenes.FindIndex(other => other.Id == clean.Id);
            if (index >= 0)
                s.Scenes[index] = clean;
            else
                s.Scenes.Add(clean);
        });
        Changed?.Invoke();
        return clean;
    }

    public void Delete(string id)
    {
        settings.Update(s => s.Scenes.RemoveAll(scene => scene.Id == id));
        Changed?.Invoke();
    }

    private static Scene Clean(Scene scene)
    {
        string name = Shorten(scene.Name) ?? throw new ArgumentException("Donne un nom à la scène.");
        bool plays = scene.Music is { Mode: SceneMusicMode.Play, SoundId: not null };
        return new Scene(
            string.IsNullOrWhiteSpace(scene.Id) ? Guid.NewGuid().ToString("N") : scene.Id,
            name,
            Shorten(scene.Scenario),
            new SceneMusic(
                plays || scene.Music.Mode != SceneMusicMode.Play ? scene.Music.Mode : SceneMusicMode.Keep,
                plays ? scene.Music.SoundId : null,
                Clamp(scene.Music.Volume)),
            [.. scene.Ambiences.DistinctBy(a => a.SoundId).Select(a => a with { Volume = Clamp(a.Volume) })],
            [.. scene.Effects.Distinct()]);
    }

    private static string? Shorten(string? text)
    {
        string trimmed = text?.Trim() ?? "";
        return trimmed.Length switch
        {
            0 => null,
            > MaxNameLength => trimmed[..MaxNameLength],
            _ => trimmed,
        };
    }

    private static float Clamp(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}
