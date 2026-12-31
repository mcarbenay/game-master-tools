using Atelier.Server.Campaigns;

namespace Atelier.Server.Sessions;

public sealed class Scene : CampaignDocument
{
    /// <summary>Null for a generic step, offered in every session: the inn, the way home.</summary>
    public string? SessionId { get; init; }

    /// <summary>Markdown. The entries it links to count among those of the scene.</summary>
    public string Text { get; init; } = "";

    /// <summary>What must not be forgotten, one per line.</summary>
    public string Reminders { get; init; } = "";

    public string? AmbianceId { get; init; }

    /// <summary>The picture shown on the common screen.</summary>
    public string? ImageId { get; init; }

    public string? MapId { get; init; }

    /// <summary>Useful entries that the text does not mention.</summary>
    public List<string> LoreIds { get; init; } = [];

    /// <summary>Where the players can go from here, in a session shaped as a map.</summary>
    public List<string> NextIds { get; init; } = [];

    /// <summary>Orders the scenes inside their session.</summary>
    public double Position { get; init; }
}
