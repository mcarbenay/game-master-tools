using Atelier.Server.Campaigns;

namespace Atelier.Server.Maps;

/// <summary>From 0 to 1 across the map, so that nothing moves over the picture when the grid changes.</summary>
public sealed record MapPoint(double X, double Y);

/// <summary>A part of the map that is shown at once. Measures go from 0 to 1, as for the points.</summary>
/// <param name="Visible">Whether the players see it from the start.</param>
public sealed record MapRoom(string Id, string Name, double X, double Y, double Width, double Height, bool Visible);

/// <summary>Someone other than the players. Its point is the top left corner of its cell.</summary>
/// <param name="EntryId">The entry of the lore that it stands for, which gives its picture, or null.</param>
/// <param name="Hidden">Whether the players miss it at first, even in a room that they see.</param>
public sealed record MapToken(string Id, string Name, double X, double Y, string? EntryId = null, bool Hidden = false);

/// <summary>One of the items of the campaign, laid on a map. Its point is the top left corner of the cells it takes once turned.</summary>
/// <param name="Turns">Quarters of a turn, clockwise, from 0 to 3.</param>
/// <param name="Hidden">As for a token.</param>
public sealed record PlacedItem(string Id, string ItemId, double X, double Y, int Turns = 0, bool Hidden = false);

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

    /// <summary>The last ones lie above the others.</summary>
    public List<PlacedItem> Items { get; init; } = [];
}
