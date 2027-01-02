using System.Text.Json;
using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using Atelier.Server.Library;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace Atelier.Server.Maps;

public static class MapImportEndpoint
{
    /// <summary>The picture is inside, a third larger than in its own file.</summary>
    private const int MaxSize = 200_000_000;

    /// <param name="group">The maps of a campaign.</param>
    public static void MapMapImport(this RouteGroupBuilder group) =>
        group.MapPost("/import", ImportAsync).WithMetadata(new RequestSizeLimitAttribute(MaxSize));

    /// <summary>The file is the whole body.</summary>
    /// <param name="name">Of the file, which becomes the one of the map.</param>
    private static async Task<IResult> ImportAsync(
        string campaignId, string name, HttpRequest request, MediaIntake intake, AtelierDatabase database, CancellationToken cancellation)
    {
        string title = Path.GetFileNameWithoutExtension(FileConventions.CleanFileName(name)).Trim();
        title = title.Length > TextRules.NameLength ? title[..TextRules.NameLength] : title;
        if (TextRules.Check(title) is { } refusal)
            return Results.BadRequest(refusal);

        UniversalMap? read = null;
        try
        {
            using JsonDocument file = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellation);
            read = UniversalMap.Read(file.RootElement);
        }
        catch (JsonException)
        {
            // Said below.
        }
        if (read is null)
            return Results.BadRequest(Texts.Say($"Ce fichier n’est pas une carte Universal VTT, ou il n’a pas d’image."));

        using MemoryStream image = new(read.Image);
        (Media? media, IResult? failure) = await intake.ReceiveAsync(image, title + read.Extension, MediaKind.Image, cancellation);
        if (media is null)
            return failure!;
        await database.Campaigns.PatchAsync(
            campaignId, Builders<Campaign>.Update.AddToSet(campaign => campaign.MediaIds, media.Id), cancellation);
        GameMap map = new()
        {
            CampaignId = campaignId,
            Name = title,
            ImageId = media.Id,
            Columns = read.Columns,
            Rows = read.Rows,
            Covered = true,
            Walls = read.Walls,
            Doors = read.Doors,
            Lights = read.Lights,
        };
        await database.Maps.InsertAsync(map, cancellation);
        return Results.Created($"/api/campaigns/{campaignId}/maps/{map.Id}", map);
    }
}
