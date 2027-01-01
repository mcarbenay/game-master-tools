using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace GameMaster.Server.Teams;

/// <summary>The pictures and the sounds of the teams: one folder each, beside their file.</summary>
public sealed partial class TeamFiles(string folder)
{
    public const string ImageExtension = ".webp";
    public const string SoundExtension = ".wav";

    /// <summary>Names come from files and from addresses: nothing else may reach the disk.</summary>
    public static bool IsName(string file) => Name().IsMatch(file);

    public static string NameOf(byte[] content, string extension) =>
        Convert.ToHexStringLower(SHA256.HashData(content).AsSpan(0, 16)) + extension;

    /// <summary>Path of a file, or null when it is not there.</summary>
    public string? Find(string teamId, string file)
    {
        if (!TeamId().IsMatch(teamId) || !IsName(file))
            return null;
        string path = Path.Combine(folder, teamId, file);
        return File.Exists(path) ? path : null;
    }

    public void Write(string teamId, string file, byte[] content)
    {
        string path = Path.Combine(folder, teamId, file);
        if (File.Exists(path))
            return;
        Directory.CreateDirectory(Path.Combine(folder, teamId));
        string temporary = path + ".tmp";
        File.WriteAllBytes(temporary, content);
        File.Move(temporary, path, overwrite: true);
    }

    public Dictionary<string, byte[]> Read(Team team)
    {
        Dictionary<string, byte[]> files = [];
        foreach (string file in team.AllMedias.Select(media => media.File).Distinct())
        {
            if (Find(team.Id, file) is { } path)
                files[file] = File.ReadAllBytes(path);
        }
        return files;
    }

    public long Size(Team team) => team.AllMedias.Select(media => media.File).Distinct()
        .Sum(file => Find(team.Id, file) is { } path ? new FileInfo(path).Length : 0);

    /// <summary>Removes what the team no longer uses.</summary>
    public void Sweep(Team team)
    {
        string own = Path.Combine(folder, team.Id);
        if (!Directory.Exists(own))
            return;
        HashSet<string> used = [.. team.AllMedias.Select(media => media.File)];
        foreach (string path in Directory.GetFiles(own).Where(path => !used.Contains(Path.GetFileName(path))))
            TryDelete(path);
    }

    public void DeleteAll(string teamId)
    {
        string own = Path.Combine(folder, teamId);
        if (!Directory.Exists(own))
            return;
        foreach (string path in Directory.GetFiles(own))
            TryDelete(path);
        if (!Directory.EnumerateFileSystemEntries(own).Any())
            Directory.Delete(own);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Windows refuses while the sound is playing. The next sweep takes it.
        }
    }

    [GeneratedRegex(@"\A[0-9a-f]{32}\.(webp|wav)\z")]
    private static partial Regex Name();

    [GeneratedRegex(@"\A[0-9a-f]{32}\z")]
    private static partial Regex TeamId();
}
