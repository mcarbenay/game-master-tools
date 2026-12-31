using System.Security.Cryptography;

namespace Atelier.Server.Library;

/// <param name="Path">From the root of the library, with slashes.</param>
public sealed record FoundFile(string Path, long Size, DateTime ModifiedAt);

/// <param name="Unreadable">Folders that could not be opened: nothing can be said about their files.</param>
public sealed record FolderContent(List<FoundFile> Files, List<string> Unreadable);

/// <summary>The folder of images and sounds, usually on a NAS that may be off.</summary>
public sealed class LibraryFolder(IConfiguration configuration)
{
    public string Root { get; } = Path.GetFullPath(configuration["Library:Directory"]!);

    public string FullPath(string relative) => Path.Combine(Root, relative);

    /// <summary>Throws when the root itself cannot be opened.</summary>
    public FolderContent List()
    {
        FolderContent content = new([], []);
        Visit(new DirectoryInfo(Root), "", content);
        return content;
    }

    public async Task<string> HashAsync(string relative, CancellationToken cancellation)
    {
        await using FileStream stream = File.OpenRead(FullPath(relative));
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellation));
    }

    /// <summary>
    /// Writes an upload next to its final place under a hidden name, so that a reading
    /// of the folder never sees half a file.
    /// </summary>
    public async Task<(string TemporaryPath, string Hash)> ReceiveAsync(Stream body, string folder, CancellationToken cancellation)
    {
        Directory.CreateDirectory(FullPath(folder));
        string temporary = Path.Combine(FullPath(folder), $".envoi-{Guid.NewGuid():N}");
        try
        {
            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (FileStream file = new(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                byte[] buffer = new byte[128 * 1024];
                int read;
                while ((read = await body.ReadAsync(buffer, cancellation)) > 0)
                {
                    hash.AppendData(buffer, 0, read);
                    await file.WriteAsync(buffer.AsMemory(0, read), cancellation);
                }
            }
            return (temporary, Convert.ToHexStringLower(hash.GetHashAndReset()));
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    /// <summary>Gives an upload its name, or "name (2)" when another file has it.</summary>
    public FoundFile Keep(string temporaryPath, string folder, string fileName)
    {
        string name = Path.GetFileNameWithoutExtension(fileName);
        string extension = Path.GetExtension(fileName);
        for (int copy = 1; ; copy++)
        {
            string relative = $"{folder}/{(copy == 1 ? name : $"{name} ({copy})")}{extension}";
            if (File.Exists(FullPath(relative)))
                continue;
            File.Move(temporaryPath, FullPath(relative));
            return Describe(new FileInfo(FullPath(relative)), relative);
        }
    }

    private static void Visit(DirectoryInfo directory, string prefix, FolderContent content)
    {
        FileSystemInfo[] children;
        try
        {
            children = directory.GetFileSystemInfos();
        }
        catch (Exception error) when (prefix != "" && error is IOException or UnauthorizedAccessException)
        {
            content.Unreadable.Add(prefix);
            return;
        }
        foreach (FileSystemInfo child in children)
        {
            // Links could lead outside the library, or in circles.
            if (FileConventions.IsIgnored(child) || child.LinkTarget is not null)
                continue;
            if (child is DirectoryInfo folder)
                Visit(folder, $"{prefix}{child.Name}/", content);
            else if (FileConventions.IsImage(child.Name) || FileConventions.IsSound(child.Name))
                content.Files.Add(Describe((FileInfo)child, prefix + child.Name));
        }
    }

    private static FoundFile Describe(FileInfo file, string relative) => new(relative, file.Length, file.LastWriteTimeUtc);
}
