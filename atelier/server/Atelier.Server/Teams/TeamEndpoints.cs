using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Atelier.Server.Data;
using Atelier.Server.Systems;
using MongoDB.Driver;
using Viginti.Rules;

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

    /// <summary>Ten seconds of sound take a megabyte, a picture less.</summary>
    private const int MaxFileLength = 10_000_000;

    public static void MapTeams(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/teams");

        group.MapGet("/", async (AtelierDatabase database, CancellationToken cancellation) => await database.Teams
            .Find(Builders<StoredTeam>.Filter.Empty)
            .SortByDescending(team => team.UpdatedAt)
            .Project(team => new TeamSummary(
                team.Id, team.Name, team.Game, team.UpdatedAt, team.ReceivedAt, team.Characters, team.Campaigns))
            .ToListAsync(cancellation));

        group.MapGet("/{id}", async (string id, AtelierDatabase database, SystemCatalog systems, CancellationToken cancellation) =>
        {
            if (await FindAsync(database, id, cancellation) is not { } team)
                return Results.NotFound();
            SystemPack? pack = await systems.FindAsync(team.Game, cancellation);
            return Results.Text(pack is null ? team.File : Sheets.Complete(team.File, pack), "application/json");
        });

        // To give it back to a table that has lost it.
        group.MapGet("/{id}/file", async (string id, AtelierDatabase database, CancellationToken cancellation) =>
            await FindAsync(database, id, cancellation) is { } team
                ? Results.File(await WithFilesAsync(database, team, cancellation), "application/octet-stream", $"{FileName(team.Name)}.vteam")
                : Results.NotFound());

        group.MapGet("/{id}/files/{name}", async (string id, string name, HttpResponse response, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (await database.TeamFiles.Find(file => file.Id == $"{id}/{name}").FirstOrDefaultAsync(cancellation) is not { } file)
                return Results.NotFound();
            response.Headers.CacheControl = "private, max-age=31536000, immutable";
            response.Headers.XContentTypeOptions = "nosniff";
            return Results.File(file.Content, name.EndsWith(".webp", StringComparison.Ordinal) ? "image/webp" : "audio/wav", enableRangeProcessing: true);
        });

        // The table sends each of those that were missing.
        group.MapPut("/{id}/files/{name}", async (string id, string name, HttpRequest request, AtelierDatabase database, CancellationToken cancellation) =>
        {
            if (!Identifier().IsMatch(id) || !MediaName().IsMatch(name) || request.ContentLength is not (> 0 and <= MaxFileLength))
                return Results.BadRequest();
            using MemoryStream content = new();
            await request.Body.CopyToAsync(content, cancellation);
            TeamFile file = new($"{id}/{name}", id, name, content.ToArray());
            if (NameOf(file.Content) != Path.GetFileNameWithoutExtension(name))
                return Results.BadRequest();
            await database.TeamFiles.ReplaceOneAsync(one => one.Id == file.Id, file, new ReplaceOptions { IsUpsert = true }, cancellation);
            return Results.NoContent();
        });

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
            string[] used = MediaNames(file);
            await database.TeamFiles.DeleteManyAsync(one => one.TeamId == team.Id && !used.Contains(one.Name), cancellation);
            List<string> here = await database.TeamFiles.Find(one => one.TeamId == team.Id).Project(one => one.Name).ToListAsync(cancellation);
            string[] missing = [.. used.Except(here)];
            return missing.Length == 0 ? Results.NoContent() : Results.Ok(new { missing });
        });

        group.MapDelete("/{id}", async (string id, AtelierDatabase database, CancellationToken cancellation) =>
        {
            await database.TeamFiles.DeleteManyAsync(file => file.TeamId == id, cancellation);
            return (await database.Teams.DeleteOneAsync(team => team.Id == id, cancellation)).DeletedCount > 0 ? Results.NoContent() : Results.NotFound();
        });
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

    /// <summary>The pictures and the sounds of the team and of its characters. Older tables have none.</summary>
    private static string[] MediaNames(string file)
    {
        JsonNode team = JsonNode.Parse(file)!["team"]!;
        return [.. team["characters"]!.AsArray().Append(team)
            .SelectMany(owner => owner?["medias"] as JsonArray ?? [])
            .Select(media => media?["file"]?.ToString() ?? "")
            .Where(name => MediaName().IsMatch(name))
            .Distinct()];
    }

    /// <summary>What a table reads back: the medias travel inside the file.</summary>
    private static async Task<byte[]> WithFilesAsync(AtelierDatabase database, StoredTeam team, CancellationToken cancellation)
    {
        List<TeamFile> files = await database.TeamFiles.Find(file => file.TeamId == team.Id).ToListAsync(cancellation);
        if (files.Count == 0)
            return Encoding.UTF8.GetBytes(team.File);
        JsonNode whole = JsonNode.Parse(team.File)!;
        whole["files"] = new JsonObject(files.Select(file => KeyValuePair.Create(file.Name, (JsonNode?)Convert.ToBase64String(file.Content))));
        return JsonSerializer.SerializeToUtf8Bytes(whole);
    }

    private static string NameOf(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content).AsSpan(0, 16));

    private static DateTime Milliseconds(DateTime date) => new(date.Ticks - date.Ticks % TimeSpan.TicksPerMillisecond, DateTimeKind.Utc);

    private static string FileName(string name) => string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c is ' ' or '-' ? c : '_'));

    [GeneratedRegex(@"\A[0-9a-f]{32}\.(webp|wav)\z")]
    private static partial Regex MediaName();

    [GeneratedRegex(@"\A[0-9a-f]{32}\z")]
    private static partial Regex Identifier();
}
