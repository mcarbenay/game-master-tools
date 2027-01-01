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

    public static bool IsGameMaster(this HttpContext context) => context.Person() is { GameMaster: true };

    public static void MapPeople(this WebApplication app)
    {
        app.MapGet(Room.ImageAddress, (HttpContext context, Room room) =>
        {
            if (room.ImagePath is not { } path || !new FileExtensionContentTypeProvider().TryGetContentType(path, out string? type))
                return Results.NotFound();
            context.Response.Headers.CacheControl = "no-cache";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            context.Response.Headers.ContentSecurityPolicy = "sandbox"; // An SVG file may hold a script.
            return Results.File(path, type);
        });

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
