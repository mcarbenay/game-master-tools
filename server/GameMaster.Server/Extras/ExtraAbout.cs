using GameMaster.Server.Table;

namespace GameMaster.Server.Extras;

/// <summary>The pictures and the text that present a game. The game master alone may read them: a game may be private.</summary>
public static class ExtraAbout
{
    public const string Thumbnail = "thumbnail";
    public const string Image = "image";
    public const string Description = "description";

    public const string Path = TableEndpoints.Path + "/extras";

    /// <summary>Where it is in the package, or null.</summary>
    public static string? FileOf(ExtraGame game, string what) => what switch
    {
        Thumbnail => game.Thumbnail,
        Image => game.Image,
        Description => game.Description?.ToString(),
        _ => null,
    };

    public static string? AddressOf(ExtraManifest manifest, ExtraGame game, string what) =>
        FileOf(game, what) is null ? null : $"{Path}/{manifest.Id}/{game.Id}/{what}";
}
