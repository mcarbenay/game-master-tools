namespace GameMaster.Server.Ambiance.Remote;

public static class SameOrigin
{
    /// <summary>
    /// Browsers let any website open a WebSocket to the local network.
    /// Only the pages served by this application may send commands.
    /// </summary>
    public static bool IsAllowed(HttpRequest request)
    {
        string? origin = request.Headers.Origin;
        return string.IsNullOrEmpty(origin)
            || (Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri)
                && string.Equals(uri.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase));
    }
}
