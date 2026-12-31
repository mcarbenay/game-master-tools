namespace Atelier.Server.Library;

/// <summary>What a file name and its folders say about its content. Same folder names as on the game table.</summary>
public static class FileConventions
{
    private static readonly Dictionary<string, string> ImageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".gif"] = "image/gif",
        [".avif"] = "image/avif",
    };

    private static readonly Dictionary<string, string> SoundTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".wav"] = "audio/wav",
        [".mp3"] = "audio/mpeg",
        [".flac"] = "audio/flac",
        [".ogg"] = "audio/ogg",
        [".opus"] = "audio/ogg",
        [".m4a"] = "audio/mp4",
        [".aac"] = "audio/aac",
    };

    public static bool IsImage(string path) => ImageTypes.ContainsKey(Path.GetExtension(path));

    public static bool IsSound(string path) => SoundTypes.ContainsKey(Path.GetExtension(path));

    public static string ContentType(string path) =>
        ImageTypes.GetValueOrDefault(Path.GetExtension(path))
        ?? SoundTypes.GetValueOrDefault(Path.GetExtension(path))
        ?? "application/octet-stream";

    /// <summary>Hidden entries, uploads in progress, and the service folders that a NAS adds.</summary>
    public static bool IsIgnored(FileSystemInfo entry) =>
        entry.Name[0] == '.'
        || (entry is DirectoryInfo && (entry.Name[0] is '@' or '#' or '$' || entry.Name is "System Volume Information" or "lost+found"));

    public static MediaKind KindOf(string path)
    {
        if (IsImage(path))
            return MediaKind.Image;
        foreach (string folder in path.Split('/').SkipLast(1))
        {
            switch (PlainText.From(folder))
            {
                case "musique" or "musiques" or "music":
                    return MediaKind.Music;
                case "ambiance" or "ambiances" or "ambience" or "fond" or "fonds" or "fonds sonores":
                    return MediaKind.Background;
                case "effet" or "effets" or "effects" or "bruitages" or "sfx" or "fx":
                    return MediaKind.Effect;
            }
        }
        return MediaKind.Music;
    }

    public static string FolderFor(MediaKind kind) => kind switch
    {
        MediaKind.Image => "images",
        MediaKind.Background => "ambiances",
        MediaKind.Effect => "effets",
        _ => "musiques",
    };

    /// <summary>Removes folders and what Windows shares refuse in a name.</summary>
    public static string CleanFileName(string name)
    {
        // The address keeps an encoded slash as it is.
        char[] cleaned = [.. name.Replace("%2F", "/", StringComparison.OrdinalIgnoreCase).Split('/', '\\')[^1].Select(c => c < ' ' || "<>:\"|?*".Contains(c) ? '-' : c)];
        string result = new string(cleaned).TrimStart('.', ' ');
        string extension = Path.GetExtension(result);
        string stem = Path.GetFileNameWithoutExtension(result).Trim();
        return (stem.Length == 0 ? "sans nom" : stem.Length > 80 ? stem[..80].TrimEnd() : stem) + extension;
    }

    public static string TitleOf(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        string text = string.Join(' ', name.Replace('_', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return text.Length > 0 ? char.ToUpperInvariant(text[0]) + text[1..] : name;
    }
}
