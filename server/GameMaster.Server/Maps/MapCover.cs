using System.Globalization;
using System.IO.Compression;
using SkiaSharp;

namespace GameMaster.Server.Maps;

/// <summary>
/// What the game master revealed or hid by hand, over the rooms. A drawing of small dots: however long they paint,
/// it never weighs more. Never changed: each stroke makes another one.
/// </summary>
public sealed class MapCover
{
    private const int LongSide = 1024;

    private const byte Untouched = 0;
    private const byte Revealed = 1;
    private const byte Hidden = 2;

    private readonly byte[] _dots;

    private MapCover(int width, int height, byte[] dots) => (Width, Height, _dots) = (width, height, dots);

    public int Width { get; }

    public int Height { get; }

    public static MapCover For(int columns, int rows)
    {
        double scale = (double)LongSide / Math.Max(columns, rows);
        (int width, int height) = (Math.Max(1, (int)(columns * scale)), Math.Max(1, (int)(rows * scale)));
        return new MapCover(width, height, new byte[width * height]);
    }

    /// <returns>Null for a text that is not one, such as the one of a damaged file.</returns>
    public static MapCover? Read(string? text)
    {
        if (text?.Split(':') is not [string size, string data]
            || size.Split('x') is not [string across, string down]
            || !int.TryParse(across, CultureInfo.InvariantCulture, out int width) || width is < 1 or > LongSide
            || !int.TryParse(down, CultureInfo.InvariantCulture, out int height) || height is < 1 or > LongSide)
            return null;
        try
        {
            byte[] dots = new byte[width * height];
            using DeflateStream stream = new(new MemoryStream(Convert.FromBase64String(data)), CompressionMode.Decompress);
            stream.ReadExactly(dots);
            return new MapCover(width, height, dots);
        }
        catch (Exception exception) when (exception is FormatException or InvalidDataException or EndOfStreamException)
        {
            return null;
        }
    }

    public string Write()
    {
        using MemoryStream packed = new();
        using (DeflateStream stream = new(packed, CompressionLevel.Fastest, leaveOpen: true))
            stream.Write(_dots);
        return string.Create(CultureInfo.InvariantCulture, $"{Width}x{Height}:{Convert.ToBase64String(packed.GetBuffer(), 0, (int)packed.Length)}");
    }

    /// <summary>Whether a point was revealed, or hidden. Null where nobody painted.</summary>
    public bool? At(double x, double y) => Tell(_dots[
        Math.Clamp((int)(y * Height), 0, Height - 1) * Width + Math.Clamp((int)(x * Width), 0, Width - 1)]);

    public MapCover Everywhere(bool visible)
    {
        byte[] dots = new byte[_dots.Length];
        Array.Fill(dots, visible ? Revealed : Hidden);
        return new MapCover(Width, Height, dots);
    }

    /// <summary>Forgets what was painted there.</summary>
    public MapCover Without(double x, double y, double width, double height)
    {
        byte[] dots = [.. _dots];
        int left = (int)Math.Round(x * Width);
        int right = (int)Math.Round((x + width) * Width);
        for (int row = Math.Max(0, (int)Math.Round(y * Height)); row < Math.Min(Height, (int)Math.Round((y + height) * Height)); row++)
            dots.AsSpan(row * Width + Math.Clamp(left, 0, Width), Math.Clamp(right, 0, Width) - Math.Clamp(left, 0, Width)).Fill(Untouched);
        return new MapCover(Width, Height, dots);
    }

    /// <param name="points">From 0 to 1 across the map: x, y, x, y…</param>
    /// <param name="thickness">Of the brush, from 0 to 1 across the map. 0 fills the shape that the points surround.</param>
    public MapCover Paint(IReadOnlyList<double> points, double thickness, bool visible)
    {
        using SKBitmap painted = new(new SKImageInfo(Width, Height, SKColorType.Alpha8, SKAlphaType.Premul));
        painted.Erase(SKColors.Transparent);
        using SKPathBuilder path = new();
        path.MoveTo(PointAt(0));
        for (int i = 2; i + 1 < points.Count; i += 2)
            path.LineTo(PointAt(i));
        // A touch without a move still leaves a dot.
        if (points.Count == 2)
            path.LineTo(PointAt(0) + new SKPoint(0.01f, 0));
        using SKPaint paint = new()
        {
            Color = SKColors.Black,
            Style = thickness > 0 ? SKPaintStyle.Stroke : SKPaintStyle.Fill,
            StrokeWidth = (float)(thickness * Width),
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round,
        };
        using (SKCanvas canvas = new(painted))
        using (SKPath drawn = path.Detach())
            canvas.DrawPath(drawn, paint);

        ReadOnlySpan<byte> touched = painted.GetPixelSpan();
        byte[] dots = [.. _dots];
        for (int row = 0; row < Height; row++)
        {
            for (int column = 0; column < Width; column++)
            {
                if (touched[row * painted.RowBytes + column] != 0)
                    dots[row * Width + column] = visible ? Revealed : Hidden;
            }
        }
        return new MapCover(Width, Height, dots);

        SKPoint PointAt(int i) => new((float)(points[i] * Width), (float)(points[i + 1] * Height));
    }

    /// <summary>What is seen in the end, as the opacity of each dot: 0 where it is hidden.</summary>
    /// <param name="rooms">The last ones are above the others.</param>
    /// <param name="elsewhere">Whether what is out of every room is seen.</param>
    public byte[] Seen(IReadOnlyList<OpenRoom> rooms, bool elsewhere)
    {
        byte[] seen = new byte[_dots.Length];
        if (elsewhere)
            Array.Fill(seen, byte.MaxValue);
        foreach (OpenRoom room in rooms)
        {
            int left = Math.Clamp((int)Math.Round(room.X * Width), 0, Width);
            int right = Math.Clamp((int)Math.Round((room.X + room.Width) * Width), left, Width);
            int bottom = Math.Min(Height, (int)Math.Round((room.Y + room.Height) * Height));
            for (int row = Math.Max(0, (int)Math.Round(room.Y * Height)); row < bottom; row++)
                seen.AsSpan(row * Width + left, right - left).Fill(room.Visible ? byte.MaxValue : (byte)0);
        }
        for (int i = 0; i < seen.Length; i++)
            seen[i] = Tell(_dots[i]) switch { true => byte.MaxValue, false => 0, null => seen[i] };
        return seen;
    }

    private static bool? Tell(byte dot) => dot switch { Revealed => true, Hidden => false, _ => null };
}
