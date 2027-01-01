using GameMaster.Server.Characters;
using GameMaster.Server.People;
using GameMaster.Server.Table;

namespace GameMaster.Server.Teams;

public static class MediaEndpoints
{
    public const string Path = "/room/media";

    public static void MapTeamMedias(this WebApplication app)
    {
        // The name of a file is made from its content: only those who were given it can ask for it.
        app.MapGet($"{Path}/{{teamId}}/{{file}}", (string teamId, string file, HttpContext context, TeamStore teams) =>
        {
            if (teams.Files.Find(teamId, file) is not { } path)
                return Results.NotFound();
            context.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.File(path, file.EndsWith(TeamFiles.ImageExtension, StringComparison.Ordinal) ? "image/webp" : "audio/wav", enableRangeProcessing: true);
        });

        // The file is the raw body, for the character that the player is playing.
        app.MapPost(Path, (string name, HttpContext context, CharacterTable characters, TeamMedias medias, CancellationToken cancellation) =>
            TableEndpoints.ExplainAsync(async () =>
            {
                if (context.Person() is not { GameMaster: false } player)
                    throw new CampaignException(Texts.Say($"Cet appareil n'a pas de fiche."));
                (string teamId, string characterId) = characters.PlaceOf(player);
                await medias.AddAsync(teamId, characterId, name, context.Request.Body, cancellation);
                return true;
            }));

        // Under this path, only the game master gets an answer.
        app.MapPost($"{TableEndpoints.Path}/teams/{{teamId}}/media", (string teamId, string? character, string name, HttpRequest request, TeamMedias medias, CancellationToken cancellation) =>
            TableEndpoints.ExplainAsync(async () =>
            {
                await medias.AddAsync(teamId, character, name, request.Body, cancellation);
                return true;
            }));
    }
}
