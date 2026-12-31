using Atelier.Server.Campaigns;

namespace Atelier.Server.Maps;

/// <summary>From 0 to 1 across the map, so that nothing moves over the picture when the grid changes.</summary>
public sealed record MapPoint(double X, double Y);

/// <summary>A part of the map that is shown at once. Measures go from 0 to 1, as for the points.</summary>
/// <param name="Visible">Whether the players see it from the start.</param>
public sealed record MapRoom(string Id, string Name, double X, double Y, double Width, double Height, bool Visible);

/// <summary>Someone or something other than the players. Its point is the top left corner of its cell.</summary>
public sealed record MapToken(string Id, string Name, double X, double Y);

/// <summary>What the common screen shows room by room, with the tokens on it.</summary>
public sealed class GameMap : CampaignDocument
{
    /// <summary>Null for a plain plan: a grid and its rooms.</summary>
    public string? ImageId { get; init; }

    public int Columns { get; init; } = 16;

    public int Rows { get; init; } = 10;

    public List<MapRoom> Rooms { get; init; } = [];

    /// <summary>Where the players' tokens are when the map opens.</summary>
    public MapPoint Start { get; init; } = new(0, 0);

    public List<MapToken> Tokens { get; init; } = [];
}
