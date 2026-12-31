namespace GameMaster.Server;

/// <summary>
/// The French addresses used until version 0.3, for what may still call them after an update:
/// the launcher already on the Pi, the pages left open, and the one kept on the television.
/// </summary>
public static class OldAddresses
{
    private static readonly (string Old, string New)[] Renamed =
    [
        ("/sante", "/health"),
        ("/salle/direct", People.RoomHub.Path),
        ("/mise-a-jour", Updates.UpdateEndpoints.Path),
    ];

    public static void UseOldAddresses(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/ecran"))
            {
                context.Response.Redirect("/screen");
                return Task.CompletedTask;
            }
            foreach ((string old, string @new) in Renamed)
            {
                if (context.Request.Path.StartsWithSegments(old, out PathString rest))
                    context.Request.Path = @new + rest;
            }
            return next(context);
        });
        app.UseRouting(); // Otherwise the route would be chosen before the change.
    }
}
