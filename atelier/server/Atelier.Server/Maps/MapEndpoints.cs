using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using MongoDB.Driver;

namespace Atelier.Server.Maps;

public sealed record NewMap(string Name);

public sealed record MapChanges(
    int Version,
    string Name,
    string? ImageId,
    int Columns,
    int Rows,
    List<MapRoom> Rooms,
    MapPoint Start,
    List<MapToken> Tokens);

public static class MapEndpoints
{
    private const int MaxItems = 300;
    private const int MaxCells = 500;

    public static void MapMaps(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapCampaignCollection("maps", database => database.Maps);

        group.MapPost("/", async (string campaignId, NewMap input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (TextRules.Check(input.Name) is { } refusal)
                return Results.BadRequest(refusal);
            GameMap map = new() { CampaignId = campaignId, Name = input.Name.Trim() };
            await database.Maps.InsertAsync(map, cancellation);
            return Results.Created($"/api/campaigns/{campaignId}/maps/{map.Id}", map);
        });

        group.MapPut("/{id}", async (string campaignId, string id, MapChanges input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if ((TextRules.Check(input.Name) ?? CheckContent(input)) is { } refusal)
                return Results.BadRequest(refusal);
            UpdateDefinition<GameMap> changes = Builders<GameMap>.Update
                .Set(map => map.Name, input.Name.Trim())
                .Set(map => map.ImageId, input.ImageId)
                .Set(map => map.Columns, input.Columns)
                .Set(map => map.Rows, input.Rows)
                .Set(map => map.Rooms, input.Rooms)
                .Set(map => map.Start, input.Start)
                .Set(map => map.Tokens, input.Tokens);
            FilterDefinition<GameMap> scope = CampaignCollection.In<GameMap>(campaignId);
            return (await database.Maps.UpdateAsync(scope, id, input.Version, changes, cancellation)).ToHttp();
        });
    }

    private static string? CheckContent(MapChanges input)
    {
        if (input.Columns is < 1 or > MaxCells || input.Rows is < 1 or > MaxCells)
            return Texts.Say($"Le nombre de cases est hors limites.");
        if (input.Rooms.Count > MaxItems || input.Tokens.Count > MaxItems)
            return Texts.Say($"Trop de pièces ou de pions.");
        IEnumerable<string> texts = input.Rooms.SelectMany(room => new[] { room.Id, room.Name })
            .Concat(input.Tokens.SelectMany(token => new[] { token.Id, token.Name }));
        if (texts.Any(text => text.Length > TextRules.NameLength))
            return Texts.Say($"Un nom dépasse {TextRules.NameLength} caractères.");
        IEnumerable<double> measures = input.Rooms.SelectMany(room => new[] { room.X, room.Y, room.Width, room.Height })
            .Concat(input.Tokens.SelectMany(token => new[] { token.X, token.Y }))
            .Concat([input.Start.X, input.Start.Y]);
        return measures.Any(measure => measure is < 0 or > 1) ? Texts.Say($"Une position est hors de la carte.") : null;
    }
}
