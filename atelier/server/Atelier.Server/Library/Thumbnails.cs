using SkiaSharp;

namespace Atelier.Server.Library;

/// <summary>Small versions of the images, made once and kept on the server's own disk.</summary>
public sealed class Thumbnails(IConfiguration configuration, LibraryFolder folder, ILogger<Thumbnails> logger)
{
    private const int Side = 480;
    private const long MaxPixels = 120_000_000;

    private readonly string _directory = Path.GetFullPath(configuration["Library:Thumbnails"]!);

    // A decoded photo takes a lot of memory.
    private readonly SemaphoreSlim _turn = new(2);

    /// <returns>The path of the thumbnail, or null when the image cannot be decoded.</returns>
    public async Task<string?> GetAsync(Media image, CancellationToken cancellation)
    {
        string path = Path.Combine(_directory, image.Id[..2], $"{image.Id}.webp");
        if (File.Exists(path))
            return path;

        await _turn.WaitAsync(cancellation);
        try
        {
            return File.Exists(path) || Create(folder.FullPath(image.Path!), path) ? path : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Vignette impossible pour {Path} : {Reason}", image.Path, error.Message);
            return null;
        }
        finally
        {
            _turn.Release();
        }
    }

    /// <summary>Width over height, once upright. Null when the image cannot be read.</summary>
    public double? RatioOf(Media image)
    {
        using SKCodec? codec = image.Path is { } path ? SKCodec.Create(folder.FullPath(path)) : null;
        return codec is null ? null
            : IsSideways(codec.EncodedOrigin) ? (double)codec.Info.Height / codec.Info.Width
            : (double)codec.Info.Width / codec.Info.Height;
    }

    private static bool IsSideways(SKEncodedOrigin origin) =>
        origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

    private static bool Create(string source, string target)
    {
        using SKCodec? codec = SKCodec.Create(source);
        if (codec is null)
            return false;

        SKSizeI size = codec.GetScaledDimensions(Math.Min(1f, Side * 2f / Math.Max(codec.Info.Width, codec.Info.Height)));
        if ((long)size.Width * size.Height > MaxPixels)
            return false;
        using SKBitmap decoded = new(new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (codec.GetPixels(decoded.Info, decoded.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
            return false;

        float scale = Math.Min(1f, (float)Side / Math.Max(size.Width, size.Height));
        int width = Math.Max(1, (int)(size.Width * scale));
        int height = Math.Max(1, (int)(size.Height * scale));
        bool sideways = IsSideways(codec.EncodedOrigin);
        using SKSurface surface = SKSurface.Create(
            new SKImageInfo(sideways ? height : width, sideways ? width : height, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.SetMatrix(Upright(codec.EncodedOrigin, width, height));
        using SKImage image = SKImage.FromBitmap(decoded);
        surface.Canvas.DrawImage(
            image, new SKRect(0, 0, width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

        using SKImage result = surface.Snapshot();
        using SKData data = result.Encode(SKEncodedImageFormat.Webp, 82);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        string temporary = $"{target}.{Guid.NewGuid():N}";
        using (FileStream file = File.Create(temporary))
            data.SaveTo(file);
        File.Move(temporary, target, overwrite: true);
        return true;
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
