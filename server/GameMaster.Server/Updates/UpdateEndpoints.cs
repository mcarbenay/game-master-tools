namespace GameMaster.Server.Updates;

public static class UpdateEndpoints
{
    public const string Path = "/updates";

    public static void MapUpdates(this WebApplication app)
    {
        RouteGroupBuilder group = app.MapGroup(Path);
        group.MapGet("", (UpdateService updates) => updates.Status);
        group.MapPost("/check", async (UpdateService updates, CancellationToken cancellation) =>
        {
            await updates.CheckAsync(cancellation);
            return updates.Status;
        });
        group.MapPost("/install", (UpdateService updates) =>
        {
            updates.TryInstall();
            return updates.Status;
        });
    }
}
