using System.Text.Json.Serialization;
using Atelier.Server.Campaigns;

namespace Atelier.Server.Sessions;

[JsonConverter(typeof(JsonStringEnumConverter<SessionShape>))]
public enum SessionShape
{
    /// <summary>The scenes follow one another.</summary>
    [JsonStringEnumMemberName("fil")]
    Thread,

    /// <summary>The players choose where to go: each scene names the ones it leads to.</summary>
    [JsonStringEnumMemberName("plan")]
    Map,
}

public sealed class Session : CampaignDocument
{
    public DateOnly? Date { get; init; }

    public SessionShape Shape { get; init; }

    /// <summary>What is really going on, for the game master. Markdown.</summary>
    public string Truth { get; init; } = "";

    /// <summary>What the players know when the session starts.</summary>
    public string KnownToPlayers { get; init; } = "";

    public string Intention { get; init; } = "";

    /// <summary>Orders the sessions. A new place is found between two neighbours, without changing them.</summary>
    public double Position { get; init; }
}
