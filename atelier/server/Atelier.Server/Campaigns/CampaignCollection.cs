using Atelier.Server.Data;
using MongoDB.Driver;

namespace Atelier.Server.Campaigns;

/// <summary>What works the same way for all the contents of a campaign.</summary>
public static class CampaignCollection
{
    /// <summary>Addresses under a campaign, which answer 404 when it does not exist.</summary>
    public static RouteGroupBuilder MapCampaignGroup(this IEndpointRouteBuilder routes, string name)
    {
        RouteGroupBuilder group = routes.MapGroup($"/api/campagnes/{{campaignId}}/{name}");
        group.AddEndpointFilter(async (context, next) =>
        {
            HttpContext http = context.HttpContext;
            AtelierDatabase database = http.RequestServices.GetRequiredService<AtelierDatabase>();
            string campaignId = (string)http.GetRouteValue("campaignId")!;
            return await database.Campaigns.ExistsAsync(campaignId, http.RequestAborted)
                ? await next(context)
                : Results.NotFound();
        });
        return group;
    }

    /// <summary>Listing, deleting and restoring. Creating and changing depend on the content.</summary>
    public static RouteGroupBuilder MapCampaignCollection<T>(
        this IEndpointRouteBuilder routes, string name, Func<AtelierDatabase, VersionedCollection<T>> collection)
        where T : CampaignDocument
    {
        RouteGroupBuilder group = routes.MapCampaignGroup(name);

        group.MapGet("/", (string campaignId, AtelierDatabase database, CancellationToken cancellation) =>
            collection(database).ListAsync(In<T>(campaignId), cancellation));

        group.MapDelete("/{id}", async (string campaignId, string id, AtelierDatabase database, CancellationToken cancellation) =>
            await collection(database).DeleteAsync(In<T>(campaignId), id, cancellation) ? Results.NoContent() : Results.NotFound());

        group.MapPut("/{id}/restauration", async (string campaignId, string id, AtelierDatabase database, CancellationToken cancellation) =>
            await collection(database).RestoreAsync(In<T>(campaignId), id, cancellation) is { } document
                ? Results.Ok(document)
                : Results.NotFound());

        return group;
    }

    public static FilterDefinition<T> In<T>(string campaignId)
        where T : CampaignDocument => Builders<T>.Filter.Eq(document => document.CampaignId, campaignId);
}
