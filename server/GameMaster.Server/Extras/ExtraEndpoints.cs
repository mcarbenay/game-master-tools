using System.Security.Cryptography;
using GameMaster.Server.Locks;
using GameMaster.Server.Table;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace GameMaster.Server.Extras;

public static class ExtraEndpoints
{
    public const string PagesPath = "/extras/pages";

    /// <summary>What the pages of the games may use: the link with the table and its look.</summary>
    public const string KitPath = "/kit";

    public static void MapExtras(this WebApplication app)
    {
        // Under this path, only the game master gets an answer. The file is the raw body.
        app.MapPost(ExtraAbout.Path, (HttpRequest request, ExtraLibrary library, TableLocks locks, CancellationToken cancellation) =>
            TableEndpoints.ExplainAsync(async () =>
            {
                string name = await library.InstallAsync(request.Body, cancellation);
                // Otherwise they would seem to have vanished.
                bool hidden = !locks.IsPrivateOpen(request.HttpContext)
                    && library.State.Packages.Any(package => package.Name == name && package.Games.Any(game => game.Private));
                return new { Name = name, Hidden = hidden };
            }))
            .WithMetadata(new DisableRequestSizeLimitAttribute());

        app.MapGet(ExtraAbout.Path + "/{package}/{game}/{what}", async (
            string package, string game, string what, HttpContext context, ExtraLibrary library, TableLocks locks) =>
        {
            // The same answer as for a game that is not there.
            bool hidden = library.IsPrivate(package, game);
            if (hidden && !locks.IsPrivateOpen(context))
                return Results.NotFound();
            if (await library.AboutAsync(package, game, what, context.RequestAborted) is not { } about)
                return Results.NotFound();
            string type = new FileExtensionContentTypeProvider().TryGetContentType(about.Name, out string? known) && known.StartsWith("image/", StringComparison.Ordinal)
                ? known
                : "text/plain; charset=utf-8";
            context.Response.Headers.CacheControl = hidden ? "no-store" : "private, no-cache";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            context.Response.Headers.ContentSecurityPolicy = "sandbox"; // An SVG file may hold a script.
            return Results.Bytes(about.Content, type, entityTag: new EntityTagHeaderValue($"\"{Convert.ToHexString(SHA256.HashData(about.Content))}\""));
        });

        // The pages hold no secret: those of a match come through the live link.
        app.MapGet(PagesPath + "/{match}/{**path}", async (string match, string path, HttpContext context, ExtraTable extra) =>
        {
            HttpResponseMessage? file;
            try
            {
                file = await extra.PageAsync(match, path, context.RequestAborted);
            }
            catch (Exception exception) when (exception is CampaignException or HttpRequestException or OperationCanceledException)
            {
                return Results.StatusCode(StatusCodes.Status502BadGateway);
            }
            using (file)
            {
                if (file is not { IsSuccessStatusCode: true })
                    return Results.NotFound();
                IHeaderDictionary headers = context.Response.Headers;
                // Code from elsewhere: even opened on its own, it is a stranger to the table and to its accounts.
                headers.ContentSecurityPolicy = "sandbox allow-scripts allow-forms";
                headers.AccessControlAllowOrigin = "*"; // Without which a stranger cannot load its own modules.
                headers.XContentTypeOptions = "nosniff";
                headers.CacheControl = "private, max-age=86400"; // Another match has another address.
                return Results.Bytes(
                    await file.Content.ReadAsByteArrayAsync(context.RequestAborted),
                    file.Content.Headers.ContentType?.ToString() ?? "application/octet-stream");
            }
        });
    }
}
