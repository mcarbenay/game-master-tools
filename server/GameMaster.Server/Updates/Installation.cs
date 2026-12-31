using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

namespace GameMaster.Server.Updates;

/// <summary>
/// The installed versions on disk, shared with deploy/lancer.sh. This class only prepares
/// a new version: the launcher tries it, then adopts it or goes back to the current one.
/// </summary>
public sealed class Installation(string root)
{
    /// <summary>The exit code that asks the launcher to start again.</summary>
    public const int RestartExitCode = 75;

    private readonly string _versions = Path.Combine(root, "versions");
    private readonly string _toTry = Path.Combine(root, "a-essayer");
    private readonly string _failed = Path.Combine(root, "echec");

    /// <summary>The version the launcher gave up on, if the last update failed.</summary>
    public string? FailedVersion => File.Exists(_failed) ? File.ReadAllText(_failed).Trim() : null;

    /// <summary>Checks the archive, unpacks it and asks the launcher to try it at the next start.</summary>
    public async Task PrepareAsync(Release release, string archive, CancellationToken cancellation)
    {
        await using (FileStream file = File.OpenRead(archive))
        {
            string sha256 = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellation));
            if (!string.Equals(sha256, release.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The downloaded archive is damaged.");
        }

        string unpacked = Path.Combine(root, "en-preparation");
        DeleteFolder(unpacked);
        Directory.CreateDirectory(unpacked);
        try
        {
            await using (FileStream file = File.OpenRead(archive))
            await using (GZipStream content = new(file, CompressionMode.Decompress))
                await TarFile.ExtractToDirectoryAsync(content, unpacked, overwriteFiles: false, cancellation);

            string application = Path.Combine(unpacked, "game-master-tools", "application");
            if (!File.Exists(Path.Combine(application, "game-master-tools")))
                throw new InvalidDataException("The archive does not contain the application.");

            string version = release.Version.ToString();
            string target = Path.Combine(_versions, version);
            DeleteFolder(target);
            Directory.CreateDirectory(_versions);
            Directory.Move(application, target);

            File.Delete(_failed);
            // Written elsewhere then renamed: the launcher never reads half a file.
            string temporary = _toTry + ".tmp";
            await File.WriteAllTextAsync(temporary, version, cancellation);
            File.Move(temporary, _toTry, overwrite: true);
        }
        finally
        {
            DeleteFolder(unpacked);
        }
    }

    private static void DeleteFolder(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
    }
}
