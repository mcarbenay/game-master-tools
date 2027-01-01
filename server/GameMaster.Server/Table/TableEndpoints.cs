using GameMaster.Server.Maps;
using GameMaster.Server.People;
using Microsoft.AspNetCore.Mvc;

namespace GameMaster.Server.Table;

public static class TableEndpoints
{
    public const string Path = "/table";

    /// <summary>What takes too long for the live link, where commands wait for one another.</summary>
    public static void MapTable(this WebApplication app)
    {
        RouteGroupBuilder group = app.MapGroup(Path);

        // A .campagne file as the raw body, from a screen or from the workshop.
        group.MapPost("/campaigns", (HttpRequest request, TableService table, CancellationToken cancellation) =>
            ExplainAsync(() => table.InstallAsync(request.Body, cancellation)))
            .WithMetadata(new DisableRequestSizeLimitAttribute());

        // Under this path, only the game master gets an answer.
        group.MapGet("/story", (TableService table) => table.Story);
        group.MapGet("/maps/{id}/image", (string id, HttpContext context, MapTable maps) => context.Picture(maps.ImagePath(id)));
        group.MapGet("/map/players", (HttpContext context, MapTable maps) => context.Picture(maps.DrawForPlayers()));

        group.MapGet("/workshop", (TableService table) => ExplainAsync(table.ListWorkshopAsync));
        group.MapPost("/workshop/{id}", (string id, string name, TableService table) =>
            ExplainAsync(() => table.InstallFromWorkshopAsync(id, name)));
    }

    private static async Task<IResult> ExplainAsync<T>(Func<Task<T>> action)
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
