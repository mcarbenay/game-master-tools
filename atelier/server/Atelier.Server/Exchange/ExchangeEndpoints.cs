using Atelier.Server.Ambiances;
using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using Atelier.Server.Library;
using Atelier.Server.Lore;
using Atelier.Server.Maps;
using Atelier.Server.Sessions;
using Atelier.Server.Systems;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using Viginti.Rules;

namespace Atelier.Server.Exchange;

/// <param name="Existing">The campaign already here that would be replaced, if any.</param>
public sealed record WaitingImport(
    Guid Id, string Name, DateTime ExportedAt, int Sessions, int Lore, int Medias, Campaign? Existing);

public sealed record ImportChoice(bool AsCopy);

/// <summary>What a table shows of a campaign before it installs it.</summary>
/// <param name="System">Name of its pack, or null without one. So is the next one.</param>
/// <param name="ChangedAt">Of the last change, whatever it was.</param>
public sealed record OfferedCampaign(
    string Id, string Name, string Game, LocalText? System, int? SystemVersion, long Sessions, DateTime ChangedAt, string? CoverId);

public static class ExchangeEndpoints
{
    public static void MapExchange(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/campaigns/{id}/export", async (
            string id, HttpContext http, AtelierDatabase database, MediaCatalog catalog, SystemCatalog systems, CampaignExporter exporter, CancellationToken cancellation) =>
        {
            if (await CampaignContent.ReadAsync(database, catalog, systems, id, cancellation) is not { } content)
                return Results.NotFound();
            // The zip library still ends each entry with a small synchronous write.
            http.Features.Get<IHttpBodyControlFeature>()?.AllowSynchronousIO = true;
            return Results.Stream(
                output => exporter.WriteAsync(content, output, cancellation), "application/zip", FileNameOf(content.Campaign.Name));
        });

        routes.MapGet("/api/campaigns/offered", async (AtelierDatabase database, SystemCatalog systems, CancellationToken cancellation) =>
        {
            Dictionary<string, SystemPack> packs = (await systems.ListAsync(cancellation)).ToDictionary(one => one.Pack.Id, one => one.Pack);
            List<OfferedCampaign> offered = [];
            foreach (Campaign campaign in await database.Campaigns.ListAsync(Builders<Campaign>.Filter.Empty, cancellation))
            {
                DateTime?[] changes =
                [
                    campaign.UpdatedAt,
                    await database.Lore.LastChangeAsync(CampaignCollection.In<LoreEntry>(campaign.Id), cancellation),
                    await database.Ambiances.LastChangeAsync(CampaignCollection.In<Ambiance>(campaign.Id), cancellation),
                    await database.Maps.LastChangeAsync(CampaignCollection.In<GameMap>(campaign.Id), cancellation),
                    await database.MapItems.LastChangeAsync(CampaignCollection.In<MapItem>(campaign.Id), cancellation),
                    await database.Sessions.LastChangeAsync(CampaignCollection.In<Session>(campaign.Id), cancellation),
                    await database.Scenes.LastChangeAsync(CampaignCollection.In<Scene>(campaign.Id), cancellation),
                ];
                SystemPack? pack = packs.GetValueOrDefault(campaign.Game);
                offered.Add(new OfferedCampaign(
                    campaign.Id, campaign.Name, campaign.Game, pack?.Name, pack?.Version,
                    await database.Sessions.CountAsync(CampaignCollection.In<Session>(campaign.Id), cancellation),
                    changes.Max()!.Value, campaign.CoverId));
            }
            return offered;
        });

        RouteGroupBuilder imports = routes.MapGroup("/api/imports");

        imports.MapPost("/", (HttpRequest request, CampaignImporter importer, AtelierDatabase database, CancellationToken cancellation) =>
            ExplainAsync(async () =>
            {
                (Guid id, CampaignContent content) = await importer.ReceiveAsync(request.Body, cancellation);
                return Results.Ok(new WaitingImport(
                    id, content.Campaign.Name, content.ExportedAt, content.Sessions.Count, content.Lore.Count, content.Medias.Count,
                    await database.Campaigns.FindAsync(content.Campaign.Id, cancellation)));
            })).WithMetadata(new DisableRequestSizeLimitAttribute());

        // Not tied to the request: leaving the page must not stop an import halfway.
        imports.MapPut("/{id:guid}", (Guid id, ImportChoice choice, CampaignImporter importer, IHostApplicationLifetime application) =>
            ExplainAsync(async () => importer.IsWaiting(id)
                ? Results.Ok(new { campaignId = await importer.ImportAsync(id, choice.AsCopy, application.ApplicationStopping) })
                : Results.NotFound()));

        imports.MapDelete("/{id:guid}", (Guid id, CampaignImporter importer) => importer.Forget(id));
    }

    private static async Task<IResult> ExplainAsync(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (CampaignFileException refusal)
        {
            return Results.BadRequest(refusal.Message);
        }
        catch (InvalidDataException)
        {
            return Results.BadRequest(Texts.Say($"Ce fichier de campagne est abîmé."));
        }
        catch (Exception error) when (error is (IOException or UnauthorizedAccessException) and not BadHttpRequestException)
        {
            return Results.Problem(
                Texts.Say($"Impossible d’écrire les fichiers. Vérifie que la bibliothèque est accessible et qu’il reste de la place."),
                statusCode: StatusCodes.Status507InsufficientStorage);
        }
    }

    private static string FileNameOf(string campaign)
    {
        string plain = string.Concat(PlainText.From(campaign).Select(c => char.IsAsciiLetterOrDigit(c) ? c : ' '));
        string name = string.Join('-', plain.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return $"{(name.Length > 0 ? name : "campaign")}.vcampaign";
    }
}
