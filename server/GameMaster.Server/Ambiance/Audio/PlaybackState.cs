using GameMaster.Server.Ambiance.Settings;

namespace GameMaster.Server.Ambiance.Audio;

public sealed record MusicState(string SoundId, bool Paused, float Position, float Duration);

/// <summary>Everything a remote control needs to draw itself.</summary>
public sealed record AppState(
    string? SceneId,
    string? StorySceneId,
    MusicState? Music,
    bool LoopMusic,
    IReadOnlyList<string> Ambiences,
    IReadOnlyList<string> Effects,
    BusVolumes Volumes,
    OutputState Output);
