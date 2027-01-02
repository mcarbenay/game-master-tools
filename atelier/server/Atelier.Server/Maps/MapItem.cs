using Atelier.Server.Campaigns;

namespace Atelier.Server.Maps;

/// <summary>A table, a lamp, a chest: described once in the campaign, then laid on its maps as often as needed.</summary>
public sealed class MapItem : CampaignDocument
{
    public const char Taken = '#';
    public const char Free = '.';
    public const int MaxSide = 8;

    /// <summary>The cells it takes, row by row, all of the same length: <c>["##", "#."]</c> for a corner.</summary>
    public List<string> Shape { get; init; } = ["#"];

    /// <summary>Null for a plain drawing of its shape.</summary>
    public string? ImageId { get; init; }

    /// <summary>Whether nobody can stand there.</summary>
    public bool Blocking { get; init; } = true;

    public static bool IsShape(List<string> shape) =>
        shape.Count is > 0 and <= MaxSide
        && shape[0].Length is > 0 and <= MaxSide
        && shape.All(row => row.Length == shape[0].Length && row.All(cell => cell is Taken or Free))
        && shape.Any(row => row.Contains(Taken));
}
