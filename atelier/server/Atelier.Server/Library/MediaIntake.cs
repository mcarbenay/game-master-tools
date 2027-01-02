namespace Atelier.Server.Library;

/// <summary>Puts new files in the library.</summary>
public sealed class MediaIntake(LibraryFolder folder, MediaCatalog catalog, ILogger<LibraryFolder> logger)
{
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
