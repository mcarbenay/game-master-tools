using System.Security.Cryptography;
using System.Text;
using GameMaster.Server.Ambiance.Settings;

namespace GameMaster.Server.Ambiance.Library;

/// <summary>Turns a folder into a list of sounds. The first subfolder gives the category.</summary>
public static class SoundScanner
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
        return sounds;
    }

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
