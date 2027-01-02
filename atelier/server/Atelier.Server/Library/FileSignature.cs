using System.Text;

namespace Atelier.Server.Library;

/// <summary>What a file really is, whatever its name says: a link to a picture often gives the page around it.</summary>
public static class FileSignature
{
    /// <summary>How many bytes it takes to tell.</summary>
    public const int Length = 16;

    /// <param name="start">The first bytes of the file.</param>
    /// <param name="typed">The extension it came with, kept when it fits.</param>
    /// <returns>The extension to give it, or null when it is none of the images and sounds that the library takes.</returns>
    public static string? ExtensionOf(ReadOnlySpan<byte> start, string typed)
    {
        string[] possible = Possible(start);
        return possible.Contains(typed, StringComparer.OrdinalIgnoreCase) ? typed : possible.FirstOrDefault();
    }

    private static string[] Possible(ReadOnlySpan<byte> start)
    {
        if (start.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
            return [".jpg", ".jpeg"];
        if (start.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
            return [".png"];
        if (start.StartsWith("GIF8"u8))
            return [".gif"];
        if (start.StartsWith("RIFF"u8) && start.Length >= 12)
            return start[8..12].SequenceEqual("WEBP"u8) ? [".webp"] : start[8..12].SequenceEqual("WAVE"u8) ? [".wav"] : [];
        if (start.StartsWith("fLaC"u8))
            return [".flac"];
        if (start.StartsWith("OggS"u8))
            return [".ogg", ".opus"];
        if (start.StartsWith("ID3"u8))
            return [".mp3", ".aac"];
        if (start.Length >= 12 && start[4..8].SequenceEqual("ftyp"u8))
        {
            // The same box holds pictures, sounds and films: only the brand tells.
            return Encoding.ASCII.GetString(start[8..12]) switch
            {
                "avif" or "avis" => [".avif"],
                "M4A " or "M4B " => [".m4a"],
                _ => [],
            };
        }
        // A sound without a header starts with its first frame: eleven bits at one, then the layer, which is zero for AAC.
        if (start.Length >= 2 && start[0] == 0xFF && (start[1] & 0xE0) == 0xE0)
            return (start[1] & 0x06) == 0 ? [".aac"] : [".mp3"];
        return [];
    }
}
