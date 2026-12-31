using Atelier.Server.Data;
using MongoDB.Driver;

namespace Atelier.Server.Campaigns;

public sealed record NewCampaign(string Name, GameSystem Game);

public sealed record CampaignChanges(int Version, string Name, GameSystem Game, string Text);

public static class CampaignEndpoints
{
    private static readonly FilterDefinition<Campaign> Everything = Builders<Campaign>.Filter.Empty;

    public static void MapCampaigns(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/campagnes");

        group.MapGet("/", (AtelierDatabase database, CancellationToken cancellation) =>
            database.Campaigns.ListAsync(Everything, cancellation));

        group.MapPost("/", async (NewCampaign input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (TextRules.Check(input.Name) is { } refusal)
                return Results.BadRequest(refusal);
            Campaign campaign = new() { Name = input.Name.Trim(), Game = input.Game };
            await database.Campaigns.InsertAsync(campaign, cancellation);
            return Results.Created($"/api/campagnes/{campaign.Id}", campaign);
        });

        group.MapPut("/{id}", async (string id, CampaignChanges input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (TextRules.Check(input.Name, input.Text) is { } refusal)
                return Results.BadRequest(refusal);
            UpdateDefinition<Campaign> changes = Builders<Campaign>.Update
                .Set(campaign => campaign.Name, input.Name.Trim())
                .Set(campaign => campaign.Game, input.Game)
                .Set(campaign => campaign.Text, input.Text);
            return (await database.Campaigns.UpdateAsync(Everything, id, input.Version, changes, cancellation)).ToHttp();
        });

        group.MapDelete("/{id}", async (string id, AtelierDatabase database, CancellationToken cancellation) =>
            await database.Campaigns.DeleteAsync(Everything, id, cancellation) ? Results.NoContent() : Results.NotFound());

        group.MapPut("/{id}/restauration", async (string id, AtelierDatabase database, CancellationToken cancellation) =>
            await database.Campaigns.RestoreAsync(Everything, id, cancellation) is { } campaign
                ? Results.Ok(campaign)
                : Results.NotFound());
    }
}
