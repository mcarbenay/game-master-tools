using Microsoft.AspNetCore.Http.HttpResults;

namespace Atelier.Server.Library;

/// <summary>Puts new files in the library.</summary>
public sealed class MediaIntake(LibraryFolder folder, MediaCatalog catalog, ILogger<LibraryFolder> logger)
{
    /// <summary>For what comes from the Internet: looks at the content, and stops at a size.</summary>
    /// <param name="name">Of the file. Its extension is put right.</param>
    /// <param name="sound">What it is when it is a sound.</param>
    /// <returns>The media, or the reason why not.</returns>
    public async Task<(Media? Media, string? Refusal)> ReceiveUnknownAsync(
        Stream body, string name, MediaKind sound, long maxSize, CancellationToken cancellation)
    {
        try
        {
            byte[] start = new byte[FileSignature.Length];
            await using TransferStream transfer = new(body, maxSize);
            int length = await transfer.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false, cancellation);
            string clean = FileConventions.CleanFileName(name);
            if (FileSignature.ExtensionOf(start.AsSpan(0, length), Path.GetExtension(clean)) is not { } extension)
                return (null, Texts.Say($"Ce n’est ni une image ni un son que la bibliothèque sait lire."));
            transfer.PutBack(start.AsMemory(0, length));
            // A dot in a title is not an extension.
            bool named = FileConventions.IsImage(clean) || FileConventions.IsSound(clean);
            string file = (named ? Path.GetFileNameWithoutExtension(clean) : clean) + extension;
            (Media? media, IResult? refusal) = await ReceiveAsync(
                transfer, file, FileConventions.IsImage(file) ? MediaKind.Image : sound, cancellation);
            return (media, refusal switch
            {
                null => null,
                ProblemHttpResult problem => problem.ProblemDetails.Detail,
                _ => (refusal as IValueHttpResult)?.Value?.ToString(),
            });
        }
        catch (TransferException error)
        {
            return (null, error.Message);
        }
    }

    /// <summary>The media, which may have been there before under another name, or the answer that says why not.</summary>
    /// <param name="name">A clean file name, with its extension.</param>
    public async Task<(Media? Media, IResult? Refusal)> ReceiveAsync(Stream body, string name, MediaKind kind, CancellationToken cancellation)
    {
        string target = FileConventions.FolderFor(kind);
        string? temporary = null;
        try
        {
            // Creating a missing root would fill the server's disk while the NAS is off.
            if (!Directory.Exists(folder.Root))
                return (null, Results.Problem(Texts.Say($"Le dossier de la bibliothèque est introuvable."), statusCode: StatusCodes.Status507InsufficientStorage));
            (temporary, string hash) = await folder.ReceiveAsync(body, target, cancellation);
            if (new FileInfo(temporary).Length == 0)
                return (null, Results.BadRequest(Texts.Say($"Ce fichier est vide.")));
            if (await catalog.FindAsync(hash, cancellation) is { Path: { } known } same && File.Exists(folder.FullPath(known)))
                return (same, null);
            FoundFile file = folder.Keep(temporary, target, name);
            return (await catalog.RegisterAsync(LibraryReader.ToMediaFile(file, hash), kind, cancellation), null);
        }
        catch (Exception error) when (error is (IOException or UnauthorizedAccessException) and not BadHttpRequestException)
        {
            logger.LogWarning("Envoi de {Name} refusé : {Reason}", name, error.Message);
            return (null, Results.Problem(Texts.Say($"Impossible d’écrire dans le dossier de la bibliothèque."), statusCode: StatusCodes.Status507InsufficientStorage));
        }
        finally
        {
            if (temporary is not null)
                File.Delete(temporary);
        }
    }
}
