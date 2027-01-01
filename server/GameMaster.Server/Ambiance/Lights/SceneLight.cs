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

/// <summary>A colour and a movement, not lamps: each table gives them to its own.</summary>
/// <param name="Color">As #rrggbb.</param>
/// <param name="Power">From 0 to 1.</param>
public sealed partial record SceneLight(string Color, float Power, LightMovement Movement)
{
    /// <summary>Null when the colour cannot be read. A movement from a newer workshop is replaced by a fixed light.</summary>
    /// <param name="power">From 0 to 100.</param>
    /// <param name="movement">As written in a .campagne file.</param>
    public static SceneLight? Of(string color, float power, string? movement) => ColorFormat().IsMatch(color)
        ? new SceneLight(color.ToLowerInvariant(), Math.Clamp(power / 100f, 0f, 1f), movement switch
        {
            "bougie" => LightMovement.Candle,
            "flammes" => LightMovement.Flames,
            "orage" => LightMovement.Storm,
            "respiration" => LightMovement.Breathing,
            "eau" => LightMovement.Water,
            _ => LightMovement.Fixed,
        })
        : null;

    /// <summary>Red, green and blue, darkened by a factor from 0 to 1.</summary>
    public int[] Rgb(float factor = 1f) =>
        [.. new[] { 1, 3, 5 }.Select(at => (int)MathF.Round(int.Parse(Color.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) * factor))];

    [GeneratedRegex(@"\A#[0-9a-fA-F]{6}\z")]
    private static partial Regex ColorFormat();
}
