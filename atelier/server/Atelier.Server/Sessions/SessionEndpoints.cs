using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using MongoDB.Driver;

namespace Atelier.Server.Sessions;

public sealed record NewSession(string Name, double Position);

public sealed record SessionChanges(
    int Version,
    string Name,
    DateOnly? Date,
    SessionShape Shape,
    string Truth,
    string KnownToPlayers,
    string Intention,
    double Position);

public sealed record NewScene(string Name, string? SessionId, double Position);

public sealed record SceneChanges(
    int Version,
    string Name,
    string? SessionId,
    string Text,
    string Reminders,
    string? AmbianceId,
    string? ImageId,
    string? MapId,
    List<string> LoreIds,
    List<string> NextIds,
    double Position);

public static class SessionEndpoints
{
    private const int MaxLinks = 500;

    public static void MapSessions(this IEndpointRouteBuilder routes)
    {
        MapSessionCollection(routes.MapCampaignCollection("sessions", database => database.Sessions));
        MapSceneCollection(routes.MapCampaignCollection("scenes", database => database.Scenes));
    }

    private static void MapSessionCollection(RouteGroupBuilder group)
    {
        group.MapPost("/", async (string campaignId, NewSession input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (TextRules.Check(input.Name) is { } refusal)
                return Results.BadRequest(refusal);
            Session session = new() { CampaignId = campaignId, Name = input.Name.Trim(), Position = input.Position };
            await database.Sessions.InsertAsync(session, cancellation);
            return Results.Created($"/api/campaigns/{campaignId}/sessions/{session.Id}", session);
        });

        group.MapPut("/{id}", async (string campaignId, string id, SessionChanges input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (TextRules.Check(input.Name, input.Truth, input.KnownToPlayers, input.Intention) is { } refusal)
                return Results.BadRequest(refusal);
            UpdateDefinition<Session> changes = Builders<Session>.Update
                .Set(session => session.Name, input.Name.Trim())
                .Set(session => session.Date, input.Date)
                .Set(session => session.Shape, input.Shape)
                .Set(session => session.Truth, input.Truth)
                .Set(session => session.KnownToPlayers, input.KnownToPlayers)
                .Set(session => session.Intention, input.Intention)
                .Set(session => session.Position, input.Position);
            FilterDefinition<Session> scope = CampaignCollection.In<Session>(campaignId);
            return (await database.Sessions.UpdateAsync(scope, id, input.Version, changes, cancellation)).ToHttp();
        });
    }

    private static void MapSceneCollection(RouteGroupBuilder group)
    {
        group.MapPost("/", async (string campaignId, NewScene input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (TextRules.Check(input.Name) is { } refusal)
                return Results.BadRequest(refusal);
            Scene scene = new()
            {
                CampaignId = campaignId,
                Name = input.Name.Trim(),
                SessionId = input.SessionId,
                Position = input.Position,
            };
            await database.Scenes.InsertAsync(scene, cancellation);
            return Results.Created($"/api/campaigns/{campaignId}/scenes/{scene.Id}", scene);
        });

        group.MapPut("/{id}", async (string campaignId, string id, SceneChanges input, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (TextRules.Check(input.Name, input.Text, input.Reminders) is { } refusal)
                return Results.BadRequest(refusal);
            if (input.LoreIds.Count > MaxLinks || input.NextIds.Count > MaxLinks)
                return Results.BadRequest(Texts.Say($"Trop de liens."));
            UpdateDefinition<Scene> changes = Builders<Scene>.Update
                .Set(scene => scene.Name, input.Name.Trim())
                .Set(scene => scene.SessionId, input.SessionId)
                .Set(scene => scene.Text, input.Text)
                .Set(scene => scene.Reminders, input.Reminders)
                .Set(scene => scene.AmbianceId, input.AmbianceId)
                .Set(scene => scene.ImageId, input.ImageId)
                .Set(scene => scene.MapId, input.MapId)
                .Set(scene => scene.LoreIds, input.LoreIds)
                .Set(scene => scene.NextIds, input.NextIds)
                .Set(scene => scene.Position, input.Position);
            FilterDefinition<Scene> scope = CampaignCollection.In<Scene>(campaignId);
            return (await database.Scenes.UpdateAsync(scope, id, input.Version, changes, cancellation)).ToHttp();
        });
    }
}
