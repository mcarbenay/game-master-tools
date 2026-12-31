using Atelier.Server.Data;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace Atelier.Server.Library;

public sealed record MediaChanges(int Version, string Name, MediaKind Kind, List<string> Tags);

public static class MediaEndpoints
{
    private const int MaxTags = 50;

    public static void MapMedias(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/medias");

        group.MapGet("/", (string? recherche, string? type, int? depuis, MediaCatalog catalog, CancellationToken cancellation) =>
            catalog.SearchAsync(recherche, ParseKind(type), Math.Max(0, depuis ?? 0), cancellation));

        group.MapGet("/etat", (LibraryReader reader) => reader.Status);

        group.MapPut("/lecture", (LibraryReader reader) =>
        {
            reader.RequestReading();
            return Results.Accepted();
        });

        // The file is the whole body: a form would be copied to a temporary folder first.
        group.MapPut("/fichiers/{fileName}", ReceiveAsync).WithMetadata(new DisableRequestSizeLimitAttribute());

        group.MapPut("/{id}", async (string id, MediaChanges input, MediaCatalog catalog, AtelierDatabase database, CancellationToken cancellation) =>
        {
            string[] tags = [.. input.Tags.Select(tag => tag.Trim()).Where(tag => tag.Length > 0).Distinct()];
            if (TextRules.Check(input.Name) is { } refusal)
                return Results.BadRequest(refusal);
            if (tags.Length > MaxTags || tags.Any(tag => tag.Length > TextRules.NameLength))
                return Results.BadRequest("Trop de mots-clés.");
            if (await catalog.FindAsync(id, cancellation) is not { } media)
                return Results.NotFound();
            if (input.Kind == MediaKind.Image != (media.Kind == MediaKind.Image))
                return Results.BadRequest("Une image ne peut pas devenir un son, ni l’inverse.");

            string name = input.Name.Trim();
            UpdateDefinition<Media> changes = Builders<Media>.Update
                .Set(other => other.Name, name)
                .Set(other => other.Kind, input.Kind)
                .Set(other => other.Tags, [.. tags])
                .Set(other => other.SearchText, Media.BuildSearchText(name, tags, media.Path));
            return (await database.Medias.UpdateAsync(Builders<Media>.Filter.Empty, id, input.Version, changes, cancellation)).ToHttp();
        });

        group.MapGet("/{id}/fichier", async (string id, MediaCatalog catalog, LibraryFolder folder, HttpContext http) =>
            await catalog.FindAsync(id, http.RequestAborted) is { Path: { } path }
                ? SendFile(http, folder.FullPath(path), FileConventions.ContentType(path))
                : Results.NotFound());

        group.MapGet("/{id}/vignette", async (string id, MediaCatalog catalog, LibraryFolder folder, Thumbnails thumbnails, HttpContext http) =>
        {
            if (await catalog.FindAsync(id, http.RequestAborted) is not { Path: { } path, Kind: MediaKind.Image } image)
                return Results.NotFound();
            return await thumbnails.GetAsync(image, http.RequestAborted) is { } thumbnail
                ? SendFile(http, thumbnail, "image/webp")
                : SendFile(http, folder.FullPath(path), FileConventions.ContentType(path));
        });
    }

    private static async Task<IResult> ReceiveAsync(
        string fileName, string? type, HttpRequest request, LibraryFolder folder, MediaCatalog catalog,
        ILogger<LibraryFolder> logger, CancellationToken cancellation)
    {
        string name = CleanFileName(fileName);
        bool image = FileConventions.IsImage(name);
        if (!image && !FileConventions.IsSound(name))
            return Results.BadRequest("Ce format n’est pas pris en charge.");
        MediaKind kind = image ? MediaKind.Image : ParseKind(type) is { } chosen and not MediaKind.Image ? chosen : MediaKind.Music;
        string target = FileConventions.FolderFor(kind);

        string? temporary = null;
        try
        {
            // Creating a missing root would fill the server's disk while the NAS is off.
            if (!Directory.Exists(folder.Root))
                return Results.Problem("Le dossier de la bibliothèque est introuvable.", statusCode: StatusCodes.Status507InsufficientStorage);
            (temporary, string hash) = await folder.ReceiveAsync(request.Body, target, cancellation);
            if (new FileInfo(temporary).Length == 0)
                return Results.BadRequest("Ce fichier est vide.");
            if (await catalog.FindAsync(hash, cancellation) is { Path: { } known } same && File.Exists(folder.FullPath(known)))
                return Results.Ok(same);
            FoundFile file = folder.Keep(temporary, target, name);
            return Results.Ok(await catalog.RegisterAsync(LibraryReader.ToMediaFile(file, hash), kind, cancellation));
        }
        catch (Exception error) when (error is (IOException or UnauthorizedAccessException) and not BadHttpRequestException)
        {
            logger.LogWarning("Envoi de {Name} refusé : {Reason}", name, error.Message);
            return Results.Problem("Impossible d’écrire dans le dossier de la bibliothèque.", statusCode: StatusCodes.Status507InsufficientStorage);
        }
        finally
        {
            if (temporary is not null)
                File.Delete(temporary);
        }
    }

    /// <summary>The address contains the hash of the content, so what it returns never changes.</summary>
    private static IResult SendFile(HttpContext http, string path, string contentType)
    {
        if (!File.Exists(path))
            return Results.NotFound();
        http.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        http.Response.Headers.XContentTypeOptions = "nosniff";
        return Results.File(path, contentType, enableRangeProcessing: true);
    }

    /// <summary>Removes folders and what Windows shares refuse in a name.</summary>
    private static string CleanFileName(string name)
    {
        // The address keeps an encoded slash as it is.
        char[] cleaned = [.. name.Replace("%2F", "/", StringComparison.OrdinalIgnoreCase).Split('/', '\\')[^1].Select(c => c < ' ' || "<>:\"|?*".Contains(c) ? '-' : c)];
        string result = new string(cleaned).TrimStart('.', ' ');
        string extension = Path.GetExtension(result);
        string stem = Path.GetFileNameWithoutExtension(result).Trim();
        return (stem.Length == 0 ? "sans nom" : stem.Length > 80 ? stem[..80].TrimEnd() : stem) + extension;
    }

    private static MediaKind? ParseKind(string? type) => type switch
    {
        "image" => MediaKind.Image,
        "musique" => MediaKind.Music,
        "fond" => MediaKind.Background,
        "effet" => MediaKind.Effect,
        _ => null,
    };
}
