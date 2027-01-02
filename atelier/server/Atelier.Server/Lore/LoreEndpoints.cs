using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using MongoDB.Driver;

namespace Atelier.Server.Lore;

public sealed record NewLoreEntry(LoreType Type, string Name);

/// <param name="PawnId">Goes with the pictures, among which it is.</param>
/// <param name="ImageIds">Null leaves them alone: a page opened before they existed does not send them.</param>
public sealed record LoreEntryChanges(
    int Version, LoreType Type, string Name, string Text, bool KnownToPlayers, string Acting, string Rolls, List<string>? ImageIds = null,
    string? PawnId = null);

public static class LoreEndpoints
{
    public static void MapLore(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapCampaignCollection("lore", database => database.Lore);

        group.MapPost("/", async (string campaignId, NewLoreEntry input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (TextRules.Check(input.Name) is { } refusal)
                return Results.BadRequest(refusal);
            LoreEntry entry = new() { CampaignId = campaignId, Type = input.Type, Name = input.Name.Trim() };
            await database.Lore.InsertAsync(entry, cancellation);
            return Results.Created($"/api/campaigns/{campaignId}/lore/{entry.Id}", entry);
        });

        group.MapPut("/{id}", async (string campaignId, string id, LoreEntryChanges input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (TextRules.Check(input.Name, input.Text, input.Acting, input.Rolls) is { } refusal)
                return Results.BadRequest(refusal);
            UpdateDefinition<LoreEntry> changes = Builders<LoreEntry>.Update
                .Set(entry => entry.Type, input.Type)
                .Set(entry => entry.Name, input.Name.Trim())
                .Set(entry => entry.Text, input.Text)
                .Set(entry => entry.KnownToPlayers, input.KnownToPlayers)
                .Set(entry => entry.Acting, input.Acting)
                .Set(entry => entry.Rolls, input.Rolls);
            if (input.ImageIds is { } images)
            {
                changes = changes
                    .Set(entry => entry.ImageIds, [.. images.Distinct()])
                    .Set(entry => entry.PawnId, images.Contains(input.PawnId ?? "") ? input.PawnId : null);
            }
            return (await database.Lore.UpdateAsync(CampaignCollection.In<LoreEntry>(campaignId), id, input.Version, changes, cancellation)).ToHttp();
        });
    }
}
