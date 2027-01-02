using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using MongoDB.Driver;

namespace Atelier.Server.Maps;

/// <param name="Shape">Null for a single cell.</param>
public sealed record NewMapItem(string Name, List<string>? Shape = null, bool Blocking = true);

public sealed record MapItemChanges(int Version, string Name, List<string> Shape, string? ImageId, bool Blocking);

public static class MapItemEndpoints
{
    public static void MapMapItems(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapCampaignCollection("map-items", database => database.MapItems);

        group.MapPost("/", async (string campaignId, NewMapItem input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            List<string> shape = input.Shape ?? ["#"];
            if (Check(input.Name, shape) is { } refusal)
                return Results.BadRequest(refusal);
            MapItem item = new() { CampaignId = campaignId, Name = input.Name.Trim(), Shape = shape, Blocking = input.Blocking };
            await database.MapItems.InsertAsync(item, cancellation);
            return Results.Created($"/api/campaigns/{campaignId}/map-items/{item.Id}", item);
        });

        group.MapPut("/{id}", async (string campaignId, string id, MapItemChanges input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (Check(input.Name, input.Shape) is { } refusal)
                return Results.BadRequest(refusal);
            UpdateDefinition<MapItem> changes = Builders<MapItem>.Update
                .Set(item => item.Name, input.Name.Trim())
                .Set(item => item.Shape, input.Shape)
                .Set(item => item.ImageId, input.ImageId)
                .Set(item => item.Blocking, input.Blocking);
            return (await database.MapItems.UpdateAsync(CampaignCollection.In<MapItem>(campaignId), id, input.Version, changes, cancellation)).ToHttp();
        });
    }

    private static string? Check(string name, List<string> shape) =>
        TextRules.Check(name) ?? (MapItem.IsShape(shape) ? null : Texts.Say($"La forme de l’objet n’est pas valable."));
}
