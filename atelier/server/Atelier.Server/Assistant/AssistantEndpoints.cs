using Atelier.Server.Campaigns;
using MongoDB.Bson;

namespace Atelier.Server.Assistant;

public sealed record AssistantAddress(string Address);

/// <summary>What the pages of the workshop use. None of it exists on the port of the assistants.</summary>
public static class AssistantEndpoints
{
    public static void MapAssistant(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/assistant");

        group.MapGet("/", async (AssistantDoor door, CancellationToken cancellation) => new
        {
            (await door.SettingsAsync(cancellation)).Address,
            Path = OAuthEndpoints.McpPath,
            Accesses = await door.AccessesAsync(cancellation),
        });

        // An empty address closes the port.
        group.MapPut("/address", async (AssistantAddress input, AssistantDoor door, CancellationToken cancellation) =>
        {
            string typed = input.Address.Trim();
            string? address = typed.Length == 0 ? null : Clean(typed);
            if (typed.Length > 0 && address is null)
                return Results.BadRequest(Texts.Say($"Il faut une adresse complète en https, comme https://mcp.exemple.fr, sans rien après le nom."));
            await door.SetAddressAsync(address, cancellation);
            return Results.NoContent();
        });

        group.MapPost("/code", async (AssistantDoor door, CancellationToken cancellation) =>
        {
            if ((await door.SettingsAsync(cancellation)).Address is null)
                return Results.NotFound();
            (string code, DateTime expiresAt) = await door.NewCodeAsync(cancellation);
            return Results.Ok(new { code, expiresAt });
        });

        group.MapDelete("/accesses/{id}", async (string id, AssistantDoor door, CancellationToken cancellation) =>
        {
            await door.CloseAsync(id, cancellation);
            return Results.NoContent();
        });

        RouteGroupBuilder changes = routes.MapCampaignGroup("assistant-changes");

        changes.MapGet("/", async (string campaignId, AssistantHistory history, CancellationToken cancellation) =>
            (await history.ListAsync(campaignId, cancellation)).Select(change => new
            {
                change.Id,
                change.At,
                change.By,
                change.Kind,
                change.DocumentId,
                change.Name,
                change.Created,
                change.UndoneAt,
                Before = Plain(change.Before),
                After = Plain(change.After),
            }));

        changes.MapPut("/{id}/undo", async (string campaignId, string id, AssistantHistory history, CancellationToken cancellation) =>
            await history.UndoAsync(campaignId, id, cancellation) switch
            {
                UndoOutcome.Undone => Results.NoContent(),
                UndoOutcome.ChangedSince => Results.Conflict(),
                _ => Results.NotFound(),
            });
    }

    /// <summary>Plain http only works on the computer itself, for a trial.</summary>
    private static string? Clean(string typed) =>
        Uri.TryCreate(typed, UriKind.Absolute, out Uri? uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
        && uri is { UserInfo: "", AbsolutePath: "/", Query: "", Fragment: "" }
            ? uri.GetLeftPart(UriPartial.Authority)
            : null;

    private static Dictionary<string, object?> Plain(BsonDocument values) =>
        values.ToDictionary(field => field.Name, field => BsonTypeMapper.MapToDotNetValue(field.Value) is var value && value is BsonNull ? null : value);
}
