using System.Text.RegularExpressions;
using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using MongoDB.Driver;

namespace Atelier.Server.Ambiances;

public sealed record NewAmbiance(string Name);

public sealed record AmbianceChanges(
    int Version,
    string Name,
    AmbianceMusic Music,
    List<AmbianceBackground> Backgrounds,
    List<string> EffectIds,
    AmbianceLight? Light,
    bool General);

public static partial class AmbianceEndpoints
{
    private const int MaxSounds = 100;

    public static void MapAmbiances(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapCampaignCollection("ambiances", database => database.Ambiances);

        group.MapPost("/", async (string campaignId, NewAmbiance input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (TextRules.Check(input.Name) is { } refusal)
                return Results.BadRequest(refusal);
            Ambiance ambiance = new() { CampaignId = campaignId, Name = input.Name.Trim() };
            await database.Ambiances.InsertAsync(ambiance, cancellation);
            return Results.Created($"/api/campaigns/{campaignId}/ambiances/{ambiance.Id}", ambiance);
        });

        group.MapPut("/{id}", async (string campaignId, string id, AmbianceChanges input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (Check(input) is { } refusal)
                return Results.BadRequest(refusal);
            UpdateDefinition<Ambiance> changes = Builders<Ambiance>.Update
                .Set(ambiance => ambiance.Name, input.Name.Trim())
                .Set(ambiance => ambiance.Music, input.Music)
                .Set(ambiance => ambiance.Backgrounds, input.Backgrounds)
                .Set(ambiance => ambiance.EffectIds, input.EffectIds)
                .Set(ambiance => ambiance.Light, input.Light)
                .Set(ambiance => ambiance.General, input.General);
            FilterDefinition<Ambiance> scope = CampaignCollection.In<Ambiance>(campaignId);
            return (await database.Ambiances.UpdateAsync(scope, id, input.Version, changes, cancellation)).ToHttp();
        });
    }

    /// <summary>Returns the reason for the refusal, or null when everything fits.</summary>
    public static string? Check(AmbianceChanges input)
    {
        if (TextRules.Check(input.Name) is { } refusal)
            return refusal;
        IEnumerable<int> levels = [input.Music.Volume, input.Light?.Power ?? 0, .. input.Backgrounds.Select(sound => sound.Volume)];
        if (levels.Any(level => level is < 0 or > 100))
            return Texts.Say($"Un volume ou une puissance est hors limites.");
        if (input.Light is { } light
            && (!Color().IsMatch(light.Color)
                || (light.Color2 is not null && !Color().IsMatch(light.Color2))
                || (light.Color3 is not null && (light.Color2 is null || !Color().IsMatch(light.Color3)))))
            return Texts.Say($"La couleur n’est pas valide.");
        if (input.Backgrounds.Count > MaxSounds || input.EffectIds.Count > MaxSounds)
            return Texts.Say($"Trop de sons.");
        return null;
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex Color();
}
