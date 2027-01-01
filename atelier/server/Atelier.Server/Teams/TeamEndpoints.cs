using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Atelier.Server.Data;
using MongoDB.Driver;

namespace Atelier.Server.Teams;

/// <summary>A copy of a team, as its table sent it. Only the table changes it.</summary>
/// <param name="Characters">Their names, for the lists.</param>
/// <param name="Campaigns">Identifiers of those it has played.</param>
/// <param name="File">The whole file, kept as it came: a newer table may write more than this version knows.</param>
public sealed record StoredTeam(
    string Id, string Name, string Game, DateTime UpdatedAt, DateTime ReceivedAt, List<string> Characters, List<string> Campaigns, string File);

public sealed record TeamSummary(
    string Id, string Name, string Game, DateTime UpdatedAt, DateTime ReceivedAt, List<string> Characters, List<string> Campaigns);

public static partial class TeamEndpoints
{
    private const int KnownFormat = 1;

    /// <summary>MongoDB stops at 16 MB for a document. This is years of games.</summary>
    private const int MaxLength = 15_000_000;

    public static void MapTeams(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/teams");

        group.MapGet("/", async (AtelierDatabase database, CancellationToken cancellation) => await database.Teams
            .Find(Builders<StoredTeam>.Filter.Empty)
            .SortByDescending(team => team.UpdatedAt)
            .Project(team => new TeamSummary(
                team.Id, team.Name, team.Game, team.UpdatedAt, team.ReceivedAt, team.Characters, team.Campaigns))
            .ToListAsync(cancellation));

        group.MapGet("/{id}", async (string id, AtelierDatabase database, CancellationToken cancellation) =>
            await FindAsync(database, id, cancellation) is { } team ? Results.Text(team.File, "application/json") : Results.NotFound());

        // To give it back to a table that has lost it.
        group.MapGet("/{id}/file", async (string id, AtelierDatabase database, CancellationToken cancellation) =>
            await FindAsync(database, id, cancellation) is { } team
                ? Results.File(Encoding.UTF8.GetBytes(team.File), "application/octet-stream", $"{FileName(team.Name)}.equipe")
                : Results.NotFound());

        // The raw body is the file of the team. The table sends it again after each game.
        group.MapPost("/", async (HttpRequest request, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (request.ContentLength > MaxLength)
                return Results.BadRequest(Texts.Say($"Cette équipe est trop grosse."));
            using StreamReader reader = new(request.Body, Encoding.UTF8);
            string file = await reader.ReadToEndAsync(cancellation);
            if (Encoding.UTF8.GetByteCount(file) > MaxLength)
                return Results.BadRequest(Texts.Say($"Cette équipe est trop grosse."));
            if (Read(file) is not { } team)
                return Results.BadRequest(Texts.Say($"Ce fichier n’est pas une équipe, ou il vient d’une version plus récente de Viginti."));
            // Someone may have played on another table since.
            if (await FindAsync(database, team.Id, cancellation) is { } known && known.UpdatedAt > team.UpdatedAt)
                return Results.Conflict();
            await database.Teams.ReplaceOneAsync(one => one.Id == team.Id, team, new ReplaceOptions { IsUpsert = true }, cancellation);
            return Results.NoContent();
        });

        group.MapDelete("/{id}", async (string id, AtelierDatabase database, CancellationToken cancellation) =>
            (await database.Teams.DeleteOneAsync(team => team.Id == id, cancellation)).DeletedCount > 0 ? Results.NoContent() : Results.NotFound());
    }

    private static Task<StoredTeam?> FindAsync(AtelierDatabase database, string id, CancellationToken cancellation) =>
        database.Teams.Find(team => team.Id == id).FirstOrDefaultAsync(cancellation)!;

    /// <summary>Checks what the pages rely on. Null when it is not there.</summary>
    private static StoredTeam? Read(string file)
    {
        try
        {
            using JsonDocument json = JsonDocument.Parse(file);
            JsonElement team = json.RootElement.GetProperty("team");
            string id = team.GetProperty("id").GetString() ?? "";
            if (json.RootElement.GetProperty("format").GetInt32() > KnownFormat || !Identifier().IsMatch(id))
                return null;
            foreach (JsonElement line in team.GetProperty("journal").EnumerateArray())
                _ = (line.GetProperty("id").GetString(), line.GetProperty("at").GetDateTimeOffset(), line.GetProperty("kind").GetString(), line.GetProperty("text").GetString());
            return new StoredTeam(
                id,
                team.GetProperty("name").GetString()!,
                team.GetProperty("game").GetString()!,
                // MongoDB keeps milliseconds.
                Milliseconds(team.GetProperty("updatedAt").GetDateTimeOffset().UtcDateTime),
                DateTime.UtcNow,
                [.. team.GetProperty("characters").EnumerateArray().Select(character => character.GetProperty("name").GetString()!)],
                [.. team.GetProperty("campaigns").EnumerateObject().Select(campaign => campaign.Name)],
                file);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private static DateTime Milliseconds(DateTime date) => new(date.Ticks - date.Ticks % TimeSpan.TicksPerMillisecond, DateTimeKind.Utc);

    private static string FileName(string name) => string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c is ' ' or '-' ? c : '_'));

    [GeneratedRegex(@"\A[0-9a-f]{32}\z")]
    private static partial Regex Identifier();
}
