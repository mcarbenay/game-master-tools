using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using MongoDB.Driver;

namespace Atelier.Server.Maps;

public sealed record NewMap(string Name);

/// <summary>What is null is left alone: a page opened before it existed does not send it.</summary>
public sealed record MapChanges(
    int Version,
    string Name,
    string? ImageId,
    int Columns,
    int Rows,
    List<MapRoom> Rooms,
    MapPoint Start,
    List<MapToken> Tokens,
    List<PlacedItem>? Items = null,
    bool? Covered = null,
    double? CellSize = null,
    string? Unit = null);

public static class MapEndpoints
{
    private const int MaxItems = 300;
    public const int MaxCells = 500;
    private const int MaxCellSize = 100_000;
    private const int MaxUnitLength = 20;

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

        group.MapMapImport();

        group.MapPut("/{id}", async (string campaignId, string id, MapChanges input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (Check(input) is { } refusal)
                return Results.BadRequest(refusal);
            UpdateDefinition<GameMap> changes = Builders<GameMap>.Update
                .Set(map => map.Name, input.Name.Trim())
                .Set(map => map.ImageId, input.ImageId)
                .Set(map => map.Columns, input.Columns)
                .Set(map => map.Rows, input.Rows)
                .Set(map => map.Rooms, input.Rooms)
                .Set(map => map.Start, input.Start)
                .Set(map => map.Tokens, input.Tokens);
            if (input.Items is { } items)
                changes = changes.Set(map => map.Items, items);
            if (input.Covered is { } covered)
                changes = changes.Set(map => map.Covered, covered);
            if (input.CellSize is { } cellSize)
                changes = changes.Set(map => map.CellSize, cellSize);
            if (input.Unit is { } unit)
                changes = changes.Set(map => map.Unit, unit.Trim());
            FilterDefinition<GameMap> scope = CampaignCollection.In<GameMap>(campaignId);
            return (await database.Maps.UpdateAsync(scope, id, input.Version, changes, cancellation)).ToHttp();
        });
    }

    /// <summary>Returns the reason for the refusal, or null when everything fits.</summary>
    public static string? Check(MapChanges input)
    {
        if (TextRules.Check(input.Name) is { } refusal)
            return refusal;
        if (input.Columns is < 1 or > MaxCells || input.Rows is < 1 or > MaxCells)
            return Texts.Say($"Le nombre de cases est hors limites.");
        if (input.CellSize is < 0 or > MaxCellSize || input.Unit is { Length: > MaxUnitLength })
            return Texts.Say($"La taille d’une case n’est pas valable.");
        List<PlacedItem> items = input.Items ?? [];
        if (input.Rooms.Count > MaxItems || input.Tokens.Count > MaxItems || items.Count > MaxItems)
            return Texts.Say($"Trop de pièces, de pions ou d’objets.");
        IEnumerable<string> texts = input.Rooms.SelectMany(room => new[] { room.Id, room.Name })
            .Concat(input.Tokens.SelectMany(token => new[] { token.Id, token.Name, token.EntryId ?? "" }))
            .Concat(items.SelectMany(item => new[] { item.Id, item.ItemId }));
        if (texts.Any(text => text.Length > TextRules.NameLength))
            return Texts.Say($"Un nom dépasse {TextRules.NameLength} caractères.");
        IEnumerable<double> measures = input.Rooms.SelectMany(room => new[] { room.X, room.Y, room.Width, room.Height })
            .Concat(input.Tokens.SelectMany(token => new[] { token.X, token.Y }))
            .Concat(items.SelectMany(item => new[] { item.X, item.Y }))
            .Concat([input.Start.X, input.Start.Y]);
        return items.Any(item => item.Turns is < 0 or > 3) || measures.Any(measure => measure is < 0 or > 1) ? Texts.Say($"Une position est hors de la carte.") : null;
    }
}
