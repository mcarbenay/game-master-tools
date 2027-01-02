using GameMaster.Server.Characters;
using GameMaster.Server.Table;
using GameMaster.Server.Teams;
using Microsoft.AspNetCore.StaticFiles;

namespace GameMaster.Server.People;

public sealed record NewName(string Name);

public sealed record InvitationCode(string Code);

public static class PeopleEndpoints
{
    public const string Path = "/accounts";
    private const string Cookie = "table";

    /// <summary>Who holds the device that sent this request, or null.</summary>
    public static Person? Person(this HttpContext context) =>
        context.RequestServices.GetRequiredService<PeopleStore>().Find(context.Request.Cookies[Cookie]);

    /// <summary>What tells this device from the others of the same person, or null for a stranger.</summary>
    public static string? Device(this HttpContext context) =>
        context.Person() is null ? null : PeopleStore.Hash(context.Request.Cookies[Cookie]!);

    public static bool IsGameMaster(this HttpContext context) => context.Person() is { GameMaster: true };

    /// <summary>A picture of a campaign, or "not found" without one.</summary>
    public static IResult Picture(this HttpContext context, string? path)
    {
        if (path is null || !new FileExtensionContentTypeProvider().TryGetContentType(path, out string? type))
            return Results.NotFound();
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.ContentSecurityPolicy = "sandbox"; // An SVG file may hold a script.
        return Results.File(path, type);
    }

    /// <summary>A picture that changes during the game: nothing of it stays on the devices.</summary>
    public static IResult Picture(this HttpContext context, byte[]? jpeg)
    {
        context.Response.Headers.CacheControl = "no-store";
        return jpeg is null ? Results.NotFound() : Results.Bytes(jpeg, "image/jpeg");
    }

    public static void MapPeople(this WebApplication app)
    {
        app.MapGet(Room.ImageAddress, (HttpContext context, Room room) => context.Picture(room.ImagePath));
        app.MapGet(Room.EntryImageAddress + "/{id}", (string id, HttpContext context, Room room) => context.Picture(room.EntryImagePath(id)));
        app.MapGet(Room.MapImageAddress, (HttpContext context, Room room) => context.Picture(room.DrawMap()));

        app.MapGet(Room.MapPictureAddress + "{id}", (string id, HttpContext context, Room room) => TableEndpoints.Small(context, room.MapPicture(id)));

        // The rules of the game hold no secret.
        app.MapGet(CharacterTable.SystemAddress, (CharacterTable characters) =>
            characters.System is { } system ? Results.Ok(system) : Results.NotFound());

        // For those who have an account here, without what the game master keeps secret.
        app.MapGet("/room/journal", (int count, HttpContext context, Journal journal) =>
            context.Person() is null ? Results.Unauthorized() : Results.Ok(journal.ForPlayers(count)));

        RouteGroupBuilder group = app.MapGroup(Path);

        group.MapGet("/me", (HttpContext context) => new { Person = context.Person() });

        // Proposed to whoever arrives: the game master cannot be chosen there.
        group.MapGet("/players", (PeopleStore people) => people.All.Where(p => !p.GameMaster).Select(p => p.Name));

        group.MapPost("/players", (NewName input, HttpContext context, PeopleStore people) =>
            Remember(context, () => people.Join(input.Name)));

        group.MapPost("/game-master", (NewName input, HttpContext context, PeopleStore people) =>
            Remember(context, () => people.BecomeGameMaster(input.Name)));

        group.MapPost("/game-master/devices", (InvitationCode input, HttpContext context, PeopleStore people) =>
            Remember(context, () => people.AcceptInvitation(input.Code)));

        group.MapDelete("/me", (HttpContext context, PeopleStore people) =>
        {
            if (context.Request.Cookies[Cookie] is { Length: > 0 } token)
                people.Forget(token);
            context.Response.Cookies.Delete(Cookie);
        });
    }

    private static IResult Remember(HttpContext context, Func<string> join)
    {
        try
        {
            string? previous = context.Request.Cookies[Cookie];
            string token = join();
            context.Response.Cookies.Append(Cookie, token, new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                MaxAge = TimeSpan.FromDays(400), // The most that browsers accept.
            });
            if (!string.IsNullOrEmpty(previous))
                context.RequestServices.GetRequiredService<PeopleStore>().Forget(previous);
            return Results.NoContent();
        }
        catch (PeopleException refusal)
        {
            return Results.Text(refusal.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
