using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

namespace GameMaster.Server.People;

/// <summary>The remote controls that are connected. The right to be there is only checked when they connect.</summary>
public sealed class GameMasterConnections
{
    private readonly ConcurrentDictionary<string, HubCallerContext> _connections = [];

    public void Add(HubCallerContext connection) => _connections[connection.ConnectionId] = connection;

    public void Remove(HubCallerContext connection) => _connections.TryRemove(connection.ConnectionId, out _);

    public IEnumerable<HubCallerContext> All => _connections.Values;

    /// <summary>The table is locked.</summary>
    public void CloseAll()
    {
        foreach (HubCallerContext connection in _connections.Values)
            connection.Abort();
    }

    /// <summary>Cuts those who are no longer the game master.</summary>
    public void CloseOthers()
    {
        foreach (HubCallerContext connection in _connections.Values)
        {
            if (connection.GetHttpContext() is not { } http || !http.IsGameMaster())
                connection.Abort();
        }
    }
}
