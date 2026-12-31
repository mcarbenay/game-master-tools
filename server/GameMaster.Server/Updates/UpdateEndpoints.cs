namespace GameMaster.Server.Updates;

public static class UpdateEndpoints
{
    public const string Path = "/mise-a-jour";

    public static void MapUpdates(this WebApplication app)
    {
        RouteGroupBuilder group = app.MapGroup(Path);
        group.MapGet("", (UpdateService updates) => updates.Status);
        group.MapPost("/chercher", async (UpdateService updates, CancellationToken cancellation) =>
        {
            await updates.CheckAsync(cancellation);
            return updates.Status;
        });
        group.MapPost("/installer", (UpdateService updates) =>
        {
            updates.TryInstall();
            return updates.Status;
        });
    }
}
