using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using GameMaster.Server.Ambiance.Settings;

namespace GameMaster.Server.Ambiance.Library;

/// <summary>Turns a folder into a list of sounds. The first subfolder gives the category.</summary>
public static partial class SoundScanner
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".wav", ".mp3", ".flac", ".ogg", ".opus", ".m4a", ".aac",
    };

    private static readonly EnumerationOptions Enumeration = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
    };

    public static List<Sound> Scan(SoundFolder folder, Func<string, SoundCategory?> chosenCategory)
    {
        string root = Path.GetFullPath(folder.Path);
        List<Sound> sounds = [];
        foreach (string file in Directory.EnumerateFiles(root, "*", Enumeration))
        {
            if (!Extensions.Contains(Path.GetExtension(file)))
                continue;

            string relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            string[] parents = relative.Split('/')[..^1];
            SoundCategory? fromFolder = parents.Length > 0 ? CategoryFromName(parents[0]) : null;
            string[] group = fromFolder is null ? parents : parents[1..];
            string id = CreateId(root, relative);

            sounds.Add(new Sound(
                id,
                CleanName(Path.GetFileNameWithoutExtension(file)),
                group.Length > 0 ? string.Join(" / ", group.Select(CleanName)) : null,
                chosenCategory(id) ?? folder.Category ?? fromFolder ?? SoundCategory.Music)
            {
                FilePath = file,
                CopyBeforePlaying = folder.CopyBeforePlaying,
            });
        }
        return GroupVariants(root, sounds);
    }

    /// <summary>
    /// "Tonnerre 1", "Tonnerre 2"… become one effect. Its id ignores the number, so a scene keeps
    /// working when a second variant is added later.
    /// </summary>
    private static List<Sound> GroupVariants(string root, List<Sound> sounds)
    {
        IEnumerable<Sound> effects = sounds
            .Where(s => s.Category == SoundCategory.Effect)
            .GroupBy(s => (Folder: Path.GetRelativePath(root, Path.GetDirectoryName(s.FilePath)!), Base: BaseName(s.Name)))
            .Select(g =>
            {
                Sound[] variants = [.. g.OrderBy(s => s.FilePath, StringComparer.OrdinalIgnoreCase)];
                string folder = g.Key.Folder.Replace('\\', '/');
                return variants[0] with
                {
                    Id = CreateId(root, $"{folder}/{g.Key.Base.ToLowerInvariant()}#"),
                    Name = variants.Length > 1 ? g.Key.Base : variants[0].Name,
                    Variants = variants,
                };
            });
        return [.. sounds.Where(s => s.Category != SoundCategory.Effect), .. effects];
    }

    private static string BaseName(string name)
    {
        string text = TrailingNumber().Replace(name, "");
        return text.Length > 0 ? text : name;
    }

    [GeneratedRegex(@"[\s\-]*\(?\d{1,3}\)?$")]
    private static partial Regex TrailingNumber();

    private static SoundCategory? CategoryFromName(string name) => name.ToLowerInvariant() switch
    {
        "musique" or "musiques" or "music" => SoundCategory.Music,
        "ambiance" or "ambiances" or "ambience" or "fond" or "fonds" => SoundCategory.Ambience,
        "effet" or "effets" or "effects" or "bruitages" or "sfx" or "fx" => SoundCategory.Effect,
        _ => null,
    };

    private static string CleanName(string name)
    {
        string text = string.Join(' ', name.Replace('_', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return text.Length > 0 ? char.ToUpperInvariant(text[0]) + text[1..] : name;
    }

    private static string CreateId(string root, string relative) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(root + "|" + relative)))[..16];
}
