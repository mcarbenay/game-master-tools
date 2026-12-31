using System.Text.Json.Serialization;

namespace GameMaster.Server.Ambiance.Library;

public enum SoundCategory
{
    Music,
    Ambience,
    Effect,
}

/// <param name="Group">Subfolder inside the category, used to group sounds on screen.</param>
public sealed record Sound(string Id, string Name, string? Group, SoundCategory Category)
{
    [JsonIgnore]
    public string FilePath { get; init; } = "";

    [JsonIgnore]
    public bool CopyBeforePlaying { get; init; }
}
