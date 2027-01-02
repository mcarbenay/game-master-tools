using System.Text.Json;

namespace Atelier.Server.Maps;

/// <summary>
/// A map in the Universal VTT format (.dd2vtt, .df2vtt, .uvtt), as Dungeondraft and others export it:
/// JSON with the picture inside, and its measures in cells.
/// </summary>
public sealed record UniversalMap(
    int Columns, int Rows, byte[] Image, string Extension, List<MapWall> Walls, List<MapDoor> Doors, List<MapLight> Lights)
{
    private const int MaxParts = 20_000;
    private const string DefaultColor = "#ffffff";

    /// <summary>Null when it is not such a file. What is missing around the grid and the picture is simply not there.</summary>
    public static UniversalMap? Read(JsonElement file)
    {
        if (Get(file, "resolution") is not { } resolution
            || PointOf(Get(resolution, "map_size")) is not { X: > 0, Y: > 0 } size
            || ImageOf(Get(file, "image")) is not { } image
            || ExtensionOf(image) is not { } extension)
            return null;
        (double columns, double rows) = (Math.Max(1, Math.Round(size.X)), Math.Max(1, Math.Round(size.Y)));
        if (columns > MapEndpoints.MaxCells || rows > MapEndpoints.MaxCells)
            return null;

        MapPoint origin = PointOf(Get(resolution, "map_origin")) ?? new(0, 0);
        MapPoint? Place(JsonElement? point) =>
            PointOf(point) is { } cells ? new((cells.X - origin.X) / size.X, (cells.Y - origin.Y) / size.Y) : null;
        IEnumerable<MapWall> Lines(string name, bool isObject) => ListOf(Get(file, name))
            .Select(line => new MapWall([.. ListOf(line).Select(point => Place(point)).OfType<MapPoint>()], isObject))
            .Where(wall => wall.Points.Count > 1);

        List<MapDoor> doors = [];
        foreach (JsonElement portal in ListOf(Get(file, "portals")))
        {
            if (ListOf(Get(portal, "bounds")).Select(point => Place(point)).ToArray() is [{ } from, { } to, ..])
                doors.Add(new MapDoor(from, to, IsTrue(Get(portal, "closed")) ?? true));
        }
        List<MapLight> lights = [];
        foreach (JsonElement light in ListOf(Get(file, "lights")))
        {
            if (Place(Get(light, "position")) is { } place)
            {
                lights.Add(new MapLight(
                    place.X, place.Y, NumberOf(Get(light, "range")) ?? 0, NumberOf(Get(light, "intensity")) ?? 1,
                    ColorOf(Get(light, "color")), IsTrue(Get(light, "shadows")) ?? false));
            }
        }
        return new UniversalMap(
            (int)columns, (int)rows, image, extension,
            [.. Lines("line_of_sight", false).Concat(Lines("objects_line_of_sight", true))], doors, lights);
    }

    private static JsonElement? Get(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out JsonElement value) ? value : null;

    private static IEnumerable<JsonElement> ListOf(JsonElement? list) =>
        list is { ValueKind: JsonValueKind.Array } some ? some.EnumerateArray().Take(MaxParts) : [];

    private static double? NumberOf(JsonElement? number) =>
        number is { ValueKind: JsonValueKind.Number } some && some.TryGetDouble(out double value) && double.IsFinite(value) ? value : null;

    private static bool? IsTrue(JsonElement? value) => value?.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null,
    };

    private static MapPoint? PointOf(JsonElement? point) =>
        point is { } some && NumberOf(Get(some, "x")) is { } x && NumberOf(Get(some, "y")) is { } y ? new(x, y) : null;

    /// <summary>The file says ffeccd8b: the opacity first, then the colour.</summary>
    private static string ColorOf(JsonElement? color)
    {
        string text = color is { ValueKind: JsonValueKind.String } some ? some.GetString()!.TrimStart('#') : "";
        return text.Length is 6 or 8 && text.All(char.IsAsciiHexDigit) ? $"#{text[^6..].ToLowerInvariant()}" : DefaultColor;
    }

    private static byte[]? ImageOf(JsonElement? image)
    {
        if (image is not { ValueKind: JsonValueKind.String } some)
            return null;
        if (some.TryGetBytesFromBase64(out byte[]? bytes))
            return bytes;
        // As in a web page: data:image/png;base64,…
        string text = some.GetString()!;
        try
        {
            return Convert.FromBase64String(text[(text.IndexOf(',') + 1)..]);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string? ExtensionOf(ReadOnlySpan<byte> image) =>
        image.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) ? ".png"
        : image.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? ".jpg"
        : image.Length > 12 && image.StartsWith("RIFF"u8) && image[8..].StartsWith("WEBP"u8) ? ".webp"
        : null;
}
