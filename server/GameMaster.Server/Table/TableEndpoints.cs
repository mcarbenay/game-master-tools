using GameMaster.Server.Characters;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Teams;
using Microsoft.AspNetCore.Mvc;

namespace GameMaster.Server.Table;

public static class TableEndpoints
{
    public const string Path = "/table";

    /// <summary>What takes too long for the live link, where commands wait for one another.</summary>
    public static void MapTable(this WebApplication app)
    {
        RouteGroupBuilder group = app.MapGroup(Path);

        // A .vcampaign file as the raw body, from a screen or from the workshop.
        group.MapPost("/campaigns", (HttpRequest request, TableService table, CancellationToken cancellation) =>
            ExplainAsync(() => table.InstallAsync(request.Body, cancellation)))
            .WithMetadata(new DisableRequestSizeLimitAttribute());

        // Under this path, only the game master gets an answer.
        group.MapGet("/campaigns/{id}/cover", (string id, bool? small, HttpContext context, TableService table) => small == true
            ? Small(context, table.SmallCover(id))
            : context.Picture(table.CoverPath(id)));
        group.MapGet("/workshop/covers/{id}", async (string id, HttpContext context, TableService table, CancellationToken cancellation) =>
            Small(context, await table.WorkshopCoverAsync(id, cancellation)));
        group.MapGet("/story", (TableService table) => table.Story);
        group.MapGet("/entries/{id}/images/{mediaId}", (string id, string mediaId, HttpContext context, TableService table) =>
            context.Picture(table.PictureOfEntry(id, mediaId)?.ImagePath));
        group.MapGet("/maps/{id}/image", (string id, HttpContext context, MapTable maps) => context.Picture(maps.ImagePath(id)));
        group.MapGet("/map/pictures/{id}", (string id, HttpContext context, MapTable maps) => Small(context, maps.SmallPicture(id, forPlayers: false)));
        group.MapGet("/map/shade", (HttpContext context, MapTable maps) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return maps.DrawShade() is { } png ? Results.Bytes(png, "image/png") : Results.NotFound();
        });
        group.MapGet("/map/players", (HttpContext context, MapTable maps) => context.Picture(maps.DrawForPlayers()));

        // What was written of every game, and the file to keep or to take to another table.
        group.MapGet("/teams/{id}/journal", (string id, int count, Journal journal) =>
            Explain(() => Results.Ok(journal.Page(id, count, withSecrets: true))));
        group.MapGet("/characters/{id}", (string id, CharacterTable characters) =>
            Explain(() => Results.Ok(characters.Open(id, teamId => $"{Path}/teams/{teamId}/system"))));
        group.MapGet("/teams/{id}/system", (string id, TeamStore teams, TableService table) =>
            teams.Read(all => all.GetValueOrDefault(id)?.Game) is { } game && table.SystemOf(game) is { } system ? Results.Ok(system) : Results.NotFound());
        group.MapGet("/teams/{id}/file", (string id, TeamStore teams) => Explain(() =>
        {
            (string name, byte[] content) = teams.Export(id, withFiles: true);
            return Results.File(content, "application/octet-stream", $"{string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c is ' ' or '-' ? c : '_'))}.vteam");
        }));

        // The file is the raw body. "Known" is the copy already here, when it takes a yes to replace it.
        group.MapPost("/teams", (HttpRequest request, bool? replace, TeamStore teams, CancellationToken cancellation) => ExplainAsync(async () =>
        {
            (Team team, Team? known) = await teams.ImportAsync(request.Body, replace ?? false, cancellation);
            return new { team.Id, team.Name, team.UpdatedAt, Known = known?.UpdatedAt };
        })).WithMetadata(new DisableRequestSizeLimitAttribute());

        group.MapGet("/workshop", (TableService table) => ExplainAsync(table.ListWorkshopAsync));
        group.MapPost("/workshop/{id}", (string id, string name, TableService table) =>
            ExplainAsync(() => table.InstallFromWorkshopAsync(id, name)));
    }

    /// <summary>The address changes with the picture.</summary>
    public static IResult Small(HttpContext context, byte[]? webp)
    {
        if (webp is null)
            return Results.NotFound();
        context.Response.Headers.CacheControl = "private, max-age=604800";
        return Results.Bytes(webp, "image/webp");
    }

    private static IResult Explain(Func<IResult> action)
    {
        try
        {
            return action();
        }
        catch (CampaignException refusal)
        {
            return Results.Text(refusal.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    public static async Task<IResult> ExplainAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return Results.Ok(await action());
        }
        catch (CampaignException refusal)
        {
            return Results.Text(refusal.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
