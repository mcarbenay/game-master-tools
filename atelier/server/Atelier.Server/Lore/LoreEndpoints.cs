using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using MongoDB.Driver;

namespace Atelier.Server.Lore;

public sealed record NewLoreEntry(LoreType Type, string Name);

public sealed record LoreEntryChanges(
    int Version, LoreType Type, string Name, string Text, bool KnownToPlayers, string Acting, string Rolls);

public static class LoreEndpoints
{
    public static void MapLore(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapCampaignCollection("fiches", database => database.Lore);

        group.MapPost("/", async (string campaignId, NewLoreEntry input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (TextRules.Check(input.Name) is { } refusal)
                return Results.BadRequest(refusal);
            LoreEntry entry = new() { CampaignId = campaignId, Type = input.Type, Name = input.Name.Trim() };
            await database.Lore.InsertAsync(entry, cancellation);
            return Results.Created($"/api/campagnes/{campaignId}/fiches/{entry.Id}", entry);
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
            return (await database.Lore.UpdateAsync(CampaignCollection.In<LoreEntry>(campaignId), id, input.Version, changes, cancellation)).ToHttp();
        });
    }
}
