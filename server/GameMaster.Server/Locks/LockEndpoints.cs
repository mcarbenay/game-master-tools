using GameMaster.Server.People;
using Microsoft.AspNetCore.SignalR;

namespace GameMaster.Server.Locks;

public sealed record GivenCode(string Code);

public static class LockEndpoints
{
    public const string Path = "/lock";

    /// <summary>A locked table only tells its screens that it is locked, and only listens to the code.</summary>
    private static readonly string[] Silenced =
        [Ambiance.Remote.RemoteHub.Path, Updates.UpdateEndpoints.Path, Table.TableEndpoints.Path, PeopleEndpoints.Path, "/room", "/extras"];

    public static void UseLocks(this WebApplication app)
    {
        TableLocks locks = app.Services.GetRequiredService<TableLocks>();
        app.Use((context, next) =>
        {
            PathString path = context.Request.Path;
            if (!locks.Closed || path.StartsWithSegments(RoomHub.Path) || !Silenced.Any(one => path.StartsWithSegments(one)))
                return next(context);
            context.Response.StatusCode = StatusCodes.Status423Locked;
            return Task.CompletedTask;
        });
    }

    public static void MapLocks(this WebApplication app) =>
        // From any device of the house: whoever knows the code may wake the table.
        app.MapPost(Path + "/open", (GivenCode given, TableLocks locks) =>
        {
            try
            {
                locks.Open(given.Code ?? "");
                return Results.NoContent();
            }
            catch (PeopleException refusal)
            {
                return Results.Text(refusal.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
}

/// <summary>The links that were open before the table was locked no longer command anything.</summary>
public sealed class LockFilter(TableLocks locks) : IHubFilter
{
    public ValueTask<object?> InvokeMethodAsync(HubInvocationContext invocation, Func<HubInvocationContext, ValueTask<object?>> next) =>
        locks.Closed ? throw new HubException(Texts.Say($"La table est verrouillée.")) : next(invocation);
}
