using System.Globalization;
using System.Text.RegularExpressions;

namespace GameMaster.Server.Ambiance.Lights;

public enum LightMovement
{
    Fixed,
    Candle,
    Flames,
    Storm,
    Breathing,
    Water,
}

/// <summary>One to three colours and a movement, not lamps: each table gives them to its own.</summary>
/// <param name="Color">As #rrggbb.</param>
/// <param name="Power">From 0 to 1.</param>
public sealed partial record SceneLight(string Color, float Power, LightMovement Movement, string? Color2 = null, string? Color3 = null)
{
    /// <summary>Null when the colour cannot be read. A movement from a newer workshop is replaced by a fixed light.</summary>
    /// <param name="power">From 0 to 100.</param>
    /// <param name="movement">As written in a .vcampaign file.</param>
    public static SceneLight? Of(string color, float power, string? movement, string? color2 = null, string? color3 = null) => ColorFormat().IsMatch(color)
        ? new SceneLight(color.ToLowerInvariant(), Math.Clamp(power / 100f, 0f, 1f), movement switch
        {
            "bougie" => LightMovement.Candle,
            "flammes" => LightMovement.Flames,
            "orage" => LightMovement.Storm,
            "respiration" => LightMovement.Breathing,
            "eau" => LightMovement.Water,
            _ => LightMovement.Fixed,
        }, Kept(color2) ?? Kept(color3), Kept(color2) is null ? null : Kept(color3))
        : null;

    /// <summary>Red, green and blue, darkened by a factor from 0 to 1.</summary>
    public static int[] Rgb(string color, float factor = 1f) =>
        [.. new[] { 1, 3, 5 }.Select(at => (int)MathF.Round(int.Parse(color.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) * factor))];

    private static string? Kept(string? color) => color is not null && ColorFormat().IsMatch(color) ? color.ToLowerInvariant() : null;

    [GeneratedRegex(@"\A#[0-9a-fA-F]{6}\z")]
    private static partial Regex ColorFormat();
}
