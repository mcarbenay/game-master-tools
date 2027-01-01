using GameMaster.Server.Maps;
using Microsoft.AspNetCore.SignalR;

namespace GameMaster.Server.People;

/// <summary>What the game master chose to show on the common screen during a game.</summary>
public enum ScreenMode
{
    Scene,
    Map,
    Join,
    Black,
}

/// <summary>What any screen of the house may know, without an account.</summary>
/// <param name="Version">Of the application: a page made by another version must reload.</param>
/// <param name="Playing">The campaign being played, an empty text without a campaign, or null when the table is free.</param>
/// <param name="Scene">The scene shown to everyone, once the first one has started.</param>
/// <param name="Map">Null unless the screen shows it. Then, only what the game master has revealed.</param>
/// <param name="JoinAddress">What the QR code contains.</param>
/// <param name="Present">Names of those whose screen is on.</param>
public sealed record RoomState(
    string Version,
    string Language,
    bool NeedsGameMaster,
    string? Playing,
    ScreenMode Screen,
    ShownScene? Scene,
    ShownMap? Map,
    string JoinAddress,
    IReadOnlyList<string> Present);

/// <param name="Image">Address of its picture, or null.</param>
public sealed record ShownScene(string Title, string? Image);

public interface IRoomClient
{
    Task Room(RoomState state);
}

/// <summary>Live link of the common screen and of the players.</summary>
public sealed class RoomHub(Room room) : Hub<IRoomClient>
{
    public const string Path = "/room/live";

    public override async Task OnConnectedAsync()
    {
        HttpContext http = Context.GetHttpContext()!;
        room.Enter(Context.ConnectionId, http.Person()?.Id, http.Connection.LocalPort);
        await Clients.Caller.Room(room.State);
        await room.SendAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        room.Leave(Context.ConnectionId);
        return room.SendAsync();
    }
}
