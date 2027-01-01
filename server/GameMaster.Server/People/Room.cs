using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Characters;
using GameMaster.Server.Maps;
using GameMaster.Server.Table;
using GameMaster.Server.Teams;
using GameMaster.Server.Updates;
using Microsoft.AspNetCore.SignalR;

namespace GameMaster.Server.People;

/// <summary>Keeps the common screen and the players up to date.</summary>
public sealed class Room : IDisposable
{
    private readonly PeopleStore _people;
    private readonly TableService _table;
    private readonly MapTable _maps;
    private readonly CharacterTable _characters;
    private readonly Journal _journal;
    private readonly TeamStore _teams;
    private readonly AudioService _audio;
    private readonly IHubContext<RoomHub, IRoomClient> _hub;
    private readonly string _version;
    private readonly ConcurrentDictionary<string, string?> _connections = [];
    private volatile int _port = 5080;
    private volatile ScreenMode _screen;
    private volatile string? _sceneId;
    private volatile string? _pictureId;
    private volatile string? _pictureEntryId;
    private volatile ScreenMode _beforePicture;
    private (string? Name, ActiveGame? Game) _lastPlaying;

    public Room(
        PeopleStore people, TableService table, MapTable maps, CharacterTable characters, Journal journal, TeamStore teams, AudioService audio, UpdateService updates,
        IHubContext<RoomHub, IRoomClient> hub)
    {
        _people = people;
        _table = table;
        _maps = maps;
        _characters = characters;
        _journal = journal;
        _teams = teams;
        _audio = audio;
        _hub = hub;
        _version = updates.Status.Current;
        _lastPlaying = (Playing(), _table.Status.Active);
        _people.Changed += Send;
        _table.Changed += OnTableChanged;
        _maps.Changed += Send;
        _characters.Changed += SendSheets;
        _audio.Changed += OnAudioChanged;
    }

    public RoomState State
    {
        get
        {
            IReadOnlyList<Person> people = _people.All;
            HashSet<string?> present = [.. _connections.Values];
            ScreenMode screen = _screen;
            ShownMap? map = screen == ScreenMode.Map ? _maps.Shown(MapImageAddress) : null;
            ShownPicture? picture = screen == ScreenMode.Picture ? Picture() : null;
            bool gone = (screen == ScreenMode.Map && map is null) || (screen == ScreenMode.Picture && picture is null);
            return new RoomState(
                _version,
                Texts.Language,
                _people.NeedsGameMaster,
                Playing(),
                gone ? ScreenMode.Scene : screen,
                Shown() is { } shown ? new ShownScene(shown.Title, shown.ImagePath is null || map is not null || picture is not null ? null : $"{ImageAddress}?scene={_sceneId}") : null,
                map,
                picture,
                JoinAddress,
                [.. people.Where(p => present.Contains(p.Id)).Select(p => p.Name)],
                _characters.LastRolls);
        }
    }

    /// <summary>Always the picture of the scene being shown, and not under a map: the others stay a surprise.</summary>
    public const string ImageAddress = "/room/image";

    public const string MapImageAddress = "/room/map";

    public string? ImagePath => _screen is ScreenMode.Black or ScreenMode.Map ? null : Shown()?.ImagePath;

    public const string EntryImageAddress = "/room/picture";

    /// <summary>Only the picture being shown: the players cannot ask for another.</summary>
    public string? EntryImagePath => _screen == ScreenMode.Picture ? EntryPicture()?.ImagePath : null;

    public byte[]? DrawMap() => _screen == ScreenMode.Map ? _maps.DrawForPlayers() : null;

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

    /// <param name="entryId">Null for a picture of the team or of a character.</param>
    public void ShowPicture(string mediaId, string? entryId = null)
    {
        if (_screen != ScreenMode.Picture)
            _beforePicture = _screen;
        _pictureId = mediaId;
        _pictureEntryId = entryId;
        Screen = ScreenMode.Picture;
    }

    /// <summary>Back to what the screen showed before the picture.</summary>
    public void HidePicture()
    {
        if (_screen == ScreenMode.Picture)
            Screen = _beforePicture;
    }

    public void Enter(string connection, string? personId, int port)
    {
        _connections[connection] = personId;
        _port = port;
        WriteWhoIsThere();
    }

    public void Leave(string connection) => _connections.TryRemove(connection, out _);

    public Task SendAsync() => _hub.Clients.All.Room(State);

    public void Dispose()
    {
        _people.Changed -= Send;
        _table.Changed -= OnTableChanged;
        _maps.Changed -= Send;
        _characters.Changed -= SendSheets;
        _audio.Changed -= OnAudioChanged;
    }

    private void WriteWhoIsThere()
    {
        HashSet<string?> present = [.. _connections.Values];
        _journal.Arrive([.. _people.All.Where(person => !person.GameMaster && present.Contains(person.Id)).Select(person => person.Name)]);
    }

    private void Send() => _ = SendAsync();

    private void SendSheets()
    {
        Send();
        Dictionary<string, Person> people = _people.All.ToDictionary(person => person.Id);
        foreach ((string connection, string? personId) in _connections)
            _ = _hub.Clients.Client(connection).Sheet(_characters.SheetFor(people.GetValueOrDefault(personId ?? "")));
    }

    private void OnTableChanged()
    {
        // The progress of an installation does not concern the players.
        (string? Name, ActiveGame? Game) playing = (Playing(), _table.Status.Active);
        if (playing == _lastPlaying)
            return;
        _lastPlaying = playing;
        WriteWhoIsThere();
        _screen = ScreenMode.Scene;
        _sceneId = null;
        _pictureId = null;
        Send();
    }

    /// <summary>A general ambiance changes the sound, not what everyone sees.</summary>
    private void OnAudioChanged()
    {
        if (_audio.State.SceneId is not { } id || id == _sceneId || _table.PictureOf(id) is null)
            return;
        _sceneId = id;
        _journal.Scene(id, _table.PictureOf(id)!.Value.Title);
        bool mapped = _maps.OpenForScene(id);
        if (_screen is ScreenMode.Scene or ScreenMode.Map or ScreenMode.Picture)
            _screen = mapped ? ScreenMode.Map : ScreenMode.Scene;
        Send();
    }

    private (string Title, string? ImagePath)? Shown() => _sceneId is { } id ? _table.PictureOf(id) : null;

    private (string Title, string ImagePath)? EntryPicture() =>
        _pictureEntryId is { } entry && _pictureId is { } id ? _table.PictureOfEntry(entry, id) : null;

    private ShownPicture? Picture() => _pictureEntryId is not null
        ? EntryPicture() is { } shown ? new ShownPicture(shown.Title, $"{EntryImageAddress}?v={_pictureId}") : null
        : TeamPicture();

    private ShownPicture? TeamPicture() => _pictureId is { } id && _table.Status.Active?.TeamId is { } teamId
        ? _teams.Read(all =>
        {
            if (all.GetValueOrDefault(teamId) is not { } team)
                return null;
            if (team.Medias.Find(media => media.Id == id) is { Kind: MediaKind.Image } own)
                return new ShownPicture(team.Name, ShownMedia.AddressOf(team, own));
            return team.Characters
                .Select(character => (character.Name, Media: character.Medias.Find(media => media.Id == id)))
                .Where(found => found.Media is { Kind: MediaKind.Image })
                .Select(found => new ShownPicture(found.Name, ShownMedia.AddressOf(team, found.Media!)))
                .FirstOrDefault();
        })
        : null;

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
