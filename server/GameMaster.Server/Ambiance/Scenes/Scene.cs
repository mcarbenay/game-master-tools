using GameMaster.Server.Ambiance.Lights;

namespace GameMaster.Server.Ambiance.Scenes;

/// <summary>An atmosphere prepared in advance: what starts playing, and the effects to keep at hand.</summary>
/// <param name="Scenario">Name of its scenario, or null for a scene that fits anywhere.</param>
/// <param name="Locked">Comes from a campaign: it is modified in the workshop, not here.</param>
/// <param name="KeepSound">It has no ambiance of its own: what is playing goes on.</param>
/// <param name="Light">Null leaves the lamps as they are. Only the scenes of a campaign have one.</param>
/// <param name="Effects">Effects shown as buttons while the scene is on. They are never started by it.</param>
public sealed record Scene(
    string Id,
    string Name,
    string? Scenario,
    SceneMusic Music,
    IReadOnlyList<SceneAmbience> Ambiences,
    IReadOnlyList<string> Effects,
    bool Locked = false,
    bool KeepSound = false,
    SceneLight? Light = null);

public enum SceneMusicMode
{
    /// <summary>The music already playing goes on.</summary>
    Keep,
    Silence,
    Play,
}

public sealed record SceneMusic(SceneMusicMode Mode, string? SoundId, float Volume);

public sealed record SceneAmbience(string SoundId, float Volume);
