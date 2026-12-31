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
        RouteGroupBuilder group = routes.MapGroup("/api/campagnes/{campaignId}/fiches");
        group.AddEndpointFilter(async (context, next) =>
        {
            HttpContext http = context.HttpContext;
            AtelierDatabase database = http.RequestServices.GetRequiredService<AtelierDatabase>();
            string campaignId = (string)http.GetRouteValue("campaignId")!;
            return await database.Campaigns.ExistsAsync(campaignId, http.RequestAborted)
                ? await next(context)
                : Results.NotFound();
        });

        group.MapGet("/", (string campaignId, AtelierDatabase database, CancellationToken cancellation) =>
            database.Lore.ListAsync(In(campaignId), cancellation));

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
            return (await database.Lore.UpdateAsync(In(campaignId), id, input.Version, changes, cancellation)).ToHttp();
        });

        group.MapDelete("/{id}", async (string campaignId, string id, AtelierDatabase database, CancellationToken cancellation) =>
            await database.Lore.DeleteAsync(In(campaignId), id, cancellation) ? Results.NoContent() : Results.NotFound());

        group.MapPut("/{id}/restauration", async (string campaignId, string id, AtelierDatabase database, CancellationToken cancellation) =>
            await database.Lore.RestoreAsync(In(campaignId), id, cancellation) is { } entry
                ? Results.Ok(entry)
                : Results.NotFound());
    }

    private static FilterDefinition<LoreEntry> In(string campaignId) =>
        Builders<LoreEntry>.Filter.Eq(entry => entry.CampaignId, campaignId);
}
