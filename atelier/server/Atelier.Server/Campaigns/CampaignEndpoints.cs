using Atelier.Server.Data;
using Atelier.Server.Systems;
using MongoDB.Driver;
using Viginti.Rules;

namespace Atelier.Server.Campaigns;

public sealed record NewCampaign(string Name, string Game);

public sealed record CampaignChanges(int Version, string Name, string Game, string Text, string? CoverId);

public static class CampaignEndpoints
{
    private static readonly FilterDefinition<Campaign> Everything = Builders<Campaign>.Filter.Empty;

    public static void MapCampaigns(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/campaigns");

        group.MapGet("/", (AtelierDatabase database, CancellationToken cancellation) =>
            database.Campaigns.ListAsync(Everything, cancellation));

        group.MapPost("/", async (NewCampaign input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (TextRules.Check(input.Name) is { } refusal)
                return Results.BadRequest(refusal);
            if (!PackFile.IsIdentifier(input.Game))
                return Results.BadRequest(Texts.Say($"Ce jeu n’existe pas."));
            Campaign campaign = new() { Name = input.Name.Trim(), Game = input.Game };
            await database.Campaigns.InsertAsync(campaign, cancellation);
            return Results.Created($"/api/campaigns/{campaign.Id}", campaign);
        });

        group.MapPut("/{id}", async (string id, CampaignChanges input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (TextRules.Check(input.Name, input.Text) is { } refusal)
                return Results.BadRequest(refusal);
            if (!PackFile.IsIdentifier(input.Game))
                return Results.BadRequest(Texts.Say($"Ce jeu n’existe pas."));
            UpdateDefinition<Campaign> changes = Builders<Campaign>.Update
                .Set(campaign => campaign.Name, input.Name.Trim())
                .Set(campaign => campaign.Game, input.Game)
                .Set(campaign => campaign.Text, input.Text)
                .Set(campaign => campaign.CoverId, input.CoverId);
            return (await database.Campaigns.UpdateAsync(Everything, id, input.Version, changes, cancellation)).ToHttp();
        });

        group.MapDelete("/{id}", async (string id, AtelierDatabase database, CancellationToken cancellation) =>
            await database.Campaigns.DeleteAsync(Everything, id, cancellation) ? Results.NoContent() : Results.NotFound());

        group.MapPut("/{id}/restore", async (string id, AtelierDatabase database, CancellationToken cancellation) =>
            await database.Campaigns.RestoreAsync(Everything, id, cancellation) is { } campaign
                ? Results.Ok(campaign)
                : Results.NotFound());
    }
}
