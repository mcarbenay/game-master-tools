using System.Text.Json.Serialization;

namespace Atelier.Server.Library;

[JsonConverter(typeof(JsonStringEnumConverter<LibraryState>))]
public enum LibraryState
{
    [JsonStringEnumMemberName("lecture")]
    Reading,

    [JsonStringEnumMemberName("a-jour")]
    UpToDate,

    /// <summary>The folder is missing or empty while files were known: the NAS is probably off.</summary>
    [JsonStringEnumMemberName("introuvable")]
    Unreachable,

    [JsonStringEnumMemberName("erreur")]
    Failed,
}

/// <param name="Done">Files read so far, out of the new or changed ones.</param>
/// <param name="Unreadable">Files or folders skipped because they could not be opened.</param>
public sealed record LibraryStatus(LibraryState State, int Done, int Total, int Unreadable);

/// <summary>
/// Reads the folder at regular intervals: notifications of changes are not reliable on a network drive.
/// </summary>
public sealed class LibraryReader(LibraryFolder folder, MediaCatalog catalog, ILogger<LibraryReader> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan SettlingTime = TimeSpan.FromSeconds(10);

    private readonly SemaphoreSlim _request = new(0, 1);

    public LibraryStatus Status { get; private set; } = new(LibraryState.Reading, 0, 0, 0);

    public void RequestReading()
    {
        try
        {
            _request.Release();
        }
        catch (SemaphoreFullException)
        {
            // A reading is already requested.
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        while (true)
        {
            bool complete = true;
            try
            {
                complete = await ReadAsync(stopping);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogError(error, "La lecture de la bibliothèque a échoué.");
                Status = Status with { State = LibraryState.Failed };
            }
            await _request.WaitAsync(complete ? Interval : SettlingTime, stopping);
        }
    }

    /// <returns>False when files still being copied were left for the next reading.</returns>
    private async Task<bool> ReadAsync(CancellationToken cancellation)
    {
        Status = new(LibraryState.Reading, 0, 0, 0);
        Dictionary<string, MediaFile> known = (await catalog.ListFilesAsync(cancellation)).ToDictionary(file => file.Path);

        FolderContent content;
        try
        {
            content = folder.List();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Bibliothèque inaccessible : {Reason}", error.Message);
            Status = new(LibraryState.Unreachable, 0, 0, 0);
            return true;
        }
        // An unmounted drive looks like an empty folder. Forgetting everything would mean reading it all again.
        if (content.Files.Count == 0 && known.Count > 0)
        {
            Status = new(LibraryState.Unreachable, 0, 0, 0);
            return true;
        }

        FoundFile[] changed = [.. content.Files.Where(file =>
            !known.TryGetValue(file.Path, out MediaFile? before)
            || before.Size != file.Size
            || before.ModifiedTicks != file.ModifiedAt.Ticks)];
        FoundFile[] settled = [.. changed.Where(file => (DateTime.UtcNow - file.ModifiedAt).Duration() > SettlingTime)];
        int unreadable = content.Unreadable.Count;
        for (int done = 0; done < settled.Length; done++)
        {
            Status = new(LibraryState.Reading, done, settled.Length, unreadable);
            FoundFile file = settled[done];
            try
            {
                string hash = await folder.HashAsync(file.Path, cancellation);
                await catalog.RegisterAsync(ToMediaFile(file, hash), FileConventions.KindOf(file.Path), cancellation);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning("Fichier illisible, ignoré : {Path} ({Reason})", file.Path, error.Message);
                unreadable++;
            }
        }

        HashSet<string> present = [.. content.Files.Select(file => file.Path)];
        await catalog.ForgetFilesAsync(
            [.. known.Keys.Where(path => !present.Contains(path) && !content.Unreadable.Any(path.StartsWith))], cancellation);
        await catalog.UpdatePathsAsync(cancellation);
        Status = new(LibraryState.UpToDate, settled.Length, settled.Length, unreadable);
        return settled.Length == changed.Length;
    }

    public static MediaFile ToMediaFile(FoundFile file, string hash) =>
        new() { Path = file.Path, Size = file.Size, ModifiedTicks = file.ModifiedAt.Ticks, MediaId = hash };
}
