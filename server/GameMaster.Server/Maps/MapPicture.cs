using SkiaSharp;

namespace GameMaster.Server.Maps;

/// <summary>
/// Draws the picture of a map without the rooms that are hidden. Covering them on the screens would not be enough:
/// any phone in the house can open the address of a picture.
/// </summary>
public sealed class MapPicture(ILogger<MapPicture> logger) : IDisposable
{
    private const int Side = 2048;
    private const long MaxPixels = 60_000_000;

    /// <summary>The color around the rooms, --map-ground in the design system.</summary>
    private static readonly SKColor Ground = new(0x0e, 0x0f, 0x1c);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, bool> _readable = [];
    private string? _path;
    private SKImage? _whole;

    public bool CanRead(string path)
    {
        lock (_lock)
        {
            if (_readable.TryGetValue(path, out bool readable))
                return readable;
            using SKCodec? codec = SKCodec.Create(path);
            readable = codec is not null && Fits(SizeOf(codec, Side));
            if (!readable)
                logger.LogWarning("Image de carte illisible pour l'écran des joueurs : {Path}", path);
            return _readable[path] = readable;
        }
    }

    /// <param name="rooms">The last ones are above the others.</param>
    /// <returns>A JPEG file, or null when the picture cannot be read.</returns>
    public byte[]? Draw(string path, IReadOnlyList<OpenRoom> rooms)
    {
        lock (_lock)
        {
            if (path != _path)
            {
                _whole?.Dispose();
                _whole = Load(path, Side);
                _path = path;
            }
            if (_whole is not { } whole)
                return null;

            using SKSurface surface = SKSurface.Create(new SKImageInfo(whole.Width, whole.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
            using SKPaint ground = new() { Color = Ground };
            surface.Canvas.Clear(Ground);
            foreach (OpenRoom room in rooms)
            {
                SKRect area = new(
                    MathF.Round((float)(room.X * whole.Width)),
                    MathF.Round((float)(room.Y * whole.Height)),
                    MathF.Round((float)((room.X + room.Width) * whole.Width)),
                    MathF.Round((float)((room.Y + room.Height) * whole.Height)));
                if (room.Visible)
                    surface.Canvas.DrawImage(whole, area, area, SKSamplingOptions.Default);
                else
                    surface.Canvas.DrawRect(area, ground);
            }
            using SKImage result = surface.Snapshot();
            using SKData data = result.Encode(SKEncodedImageFormat.Jpeg, 88);
            return data.ToArray();
        }
    }

    public void Dispose() => _whole?.Dispose();

    private static bool Fits(SKSizeI size) => (long)size.Width * size.Height <= MaxPixels;

    /// <summary>Some formats can be decoded smaller than they are.</summary>
    private static SKSizeI SizeOf(SKCodec codec, int side) =>
        codec.GetScaledDimensions(Math.Min(1f, side * 2f / Math.Max(codec.Info.Width, codec.Info.Height)));

    /// <summary>A picture, upright and no larger than needed. Null when it cannot be read.</summary>
    public static SKImage? Load(string path, int side)
    {
        using SKCodec? codec = SKCodec.Create(path);
        if (codec is null)
            return null;
        SKSizeI size = SizeOf(codec, side);
        if (!Fits(size))
            return null;
        using SKBitmap decoded = new(new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (codec.GetPixels(decoded.Info, decoded.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
            return null;

        float scale = Math.Min(1f, (float)side / Math.Max(size.Width, size.Height));
        int width = Math.Max(1, (int)(size.Width * scale));
        int height = Math.Max(1, (int)(size.Height * scale));
        bool sideways = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        using SKSurface surface = SKSurface.Create(
            new SKImageInfo(sideways ? height : width, sideways ? width : height, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.SetMatrix(Upright(codec.EncodedOrigin, width, height));
        using SKImage image = SKImage.FromBitmap(decoded);
        surface.Canvas.DrawImage(
            image, new SKRect(0, 0, width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return surface.Snapshot();
    }

    /// <summary>A WebP file of that picture, or null when it cannot be read.</summary>
    public static byte[]? Shrink(string path, int side)
    {
        using SKImage? image = Load(path, side);
        using SKData? data = image?.Encode(SKEncodedImageFormat.Webp, 82);
        return data?.ToArray();
    }

    /// <summary>Phones store photos lying down, with a note saying how to turn them.</summary>
    private static SKMatrix Upright(SKEncodedOrigin origin, float w, float h) => origin switch
    {
        SKEncodedOrigin.TopRight => new(-1, 0, w, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new(-1, 0, w, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new(1, 0, 0, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new(0, -1, h, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new(0, -1, h, -1, 0, w, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new(0, 1, 0, -1, 0, w, 0, 0, 1),
        _ => SKMatrix.Identity,
    };
}
