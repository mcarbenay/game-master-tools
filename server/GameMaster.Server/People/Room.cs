using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Table;
using GameMaster.Server.Updates;
using Microsoft.AspNetCore.SignalR;

namespace GameMaster.Server.People;

/// <summary>Keeps the common screen and the players up to date.</summary>
public sealed class Room : IDisposable
{
    private readonly PeopleStore _people;
    private readonly TableService _table;
    private readonly AudioService _audio;
    private readonly IHubContext<RoomHub, IRoomClient> _hub;
    private readonly string _version;
    private readonly ConcurrentDictionary<string, string?> _connections = [];
    private volatile int _port = 5080;
    private volatile ScreenMode _screen;
    private volatile string? _sceneId;
    private volatile string? _lastPlaying;

    public Room(
        PeopleStore people, TableService table, AudioService audio, UpdateService updates, IHubContext<RoomHub, IRoomClient> hub)
    {
        _people = people;
        _table = table;
        _audio = audio;
        _hub = hub;
        _version = updates.Status.Current;
        _lastPlaying = Playing();
        _people.Changed += Send;
        _table.Changed += OnTableChanged;
        _audio.Changed += OnAudioChanged;
    }

    public RoomState State
    {
        get
        {
            IReadOnlyList<Person> people = _people.All;
            HashSet<string?> present = [.. _connections.Values];
            return new RoomState(
                _version,
                Texts.Language,
                _people.NeedsGameMaster,
                Playing(),
                _screen,
                Shown() is { } shown ? new ShownScene(shown.Title, shown.ImagePath is null ? null : $"{ImageAddress}?scene={_sceneId}") : null,
                JoinAddress,
                [.. people.Where(p => present.Contains(p.Id)).Select(p => p.Name)]);
        }
    }

    /// <summary>Always the picture of the scene being shown: the others stay a surprise.</summary>
    public const string ImageAddress = "/room/image";

    public string? ImagePath => _screen == ScreenMode.Black ? null : Shown()?.ImagePath;

    /// <summary>With the number of the machine: some phones cannot find it by its name.</summary>
    public string JoinAddress => $"http://{LocalAddress()?.ToString() ?? Dns.GetHostName()}:{_port}/";

    public ScreenMode Screen
    {
        get => _screen;
        set
        {
            _screen = value;
            Send();
        }
    }

    public void Enter(string connection, string? personId, int port)
    {
        _connections[connection] = personId;
        _port = port;
    }

    public void Leave(string connection) => _connections.TryRemove(connection, out _);

    public Task SendAsync() => _hub.Clients.All.Room(State);

    public void Dispose()
    {
        _people.Changed -= Send;
        _table.Changed -= OnTableChanged;
        _audio.Changed -= OnAudioChanged;
    }

    private void Send() => _ = SendAsync();

    private void OnTableChanged()
    {
        // The progress of an installation does not concern the players.
        string? playing = Playing();
        if (playing == _lastPlaying)
            return;
        _lastPlaying = playing;
        _screen = ScreenMode.Scene;
        _sceneId = null;
        Send();
    }

    /// <summary>A general ambiance changes the sound, not what everyone sees.</summary>
    private void OnAudioChanged()
    {
        if (_audio.State.SceneId is not { } id || id == _sceneId || _table.PictureOf(id) is null)
            return;
        _sceneId = id;
        Send();
    }

    private (string Title, string? ImagePath)? Shown() => _sceneId is { } id ? _table.PictureOf(id) : null;

    private string? Playing() => _table.Status is { Active: { } active } status
        ? status.Campaigns.FirstOrDefault(c => c.Id == active.CampaignId)?.Name ?? ""
        : null;

    /// <summary>The address on the network that leads outside, not that of a virtual network.</summary>
    private static IPAddress? LocalAddress() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(card => card.OperationalStatus == OperationalStatus.Up
                && card.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .Select(card => card.GetIPProperties())
            .OrderByDescending(card => card.GatewayAddresses.Count > 0)
            .SelectMany(card => card.UnicastAddresses)
            .Select(address => address.Address)
            .FirstOrDefault(address => address.AddressFamily == AddressFamily.InterNetwork);
}
