using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Belote;
using GameMaster.Server.Characters;
using GameMaster.Server.Extras;
using GameMaster.Server.Horses;
using GameMaster.Server.Locks;
using GameMaster.Server.Maps;
using GameMaster.Server.Poker;
using GameMaster.Server.Table;
using GameMaster.Server.Tarot;
using GameMaster.Server.Teams;
using GameMaster.Server.Tricks;
using GameMaster.Server.Updates;
using GameMaster.Server.Yams;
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
    private readonly TableTools _tools;
    private readonly YamsTable _yams;
    private readonly PokerTable _poker;
    private readonly BeloteTable _belote;
    private readonly TarotTable _tarot;
    private readonly HorseTable _horses;
    private readonly ExtraTable _extra;
    private readonly TableLocks _locks;
    private readonly IHubContext<RoomHub, IRoomClient> _hub;
    private readonly string _version;
    private readonly ConcurrentDictionary<string, string?> _connections = [];
    private volatile int _port = 5080;
    private volatile ScreenMode _screen;
    private volatile string? _sceneId;
    private volatile Cards _cards = Cards.None;
    private volatile Marked _marked = new("", MapMarks.None);
    private readonly Lock _cardsLock = new();
    private volatile ScreenMode _inGame;
    private (string? Name, ActiveGame? Game) _lastPlaying;

    public Room(
        PeopleStore people, TableService table, MapTable maps, CharacterTable characters, Journal journal, TeamStore teams, AudioService audio, TableTools tools, YamsTable yams, PokerTable poker, BeloteTable belote, TarotTable tarot, HorseTable horses, ExtraTable extra, TableLocks locks, UpdateService updates,
        IHubContext<RoomHub, IRoomClient> hub)
    {
        _people = people;
        _table = table;
        _maps = maps;
        _characters = characters;
        _journal = journal;
        _teams = teams;
        _audio = audio;
        _tools = tools;
        _yams = yams;
        _poker = poker;
        _belote = belote;
        _tarot = tarot;
        _horses = horses;
        _extra = extra;
        _locks = locks;
        _hub = hub;
        _version = updates.Status.Current;
        _lastPlaying = (Playing(), _table.Status.Active);
        _people.Changed += Send;
        _table.Changed += OnTableChanged;
        _maps.Changed += OnMapsChanged;
        _characters.Changed += SendSheets;
        _characters.Rolled += _maps.TakeRoll;
        _audio.Changed += OnAudioChanged;
        _tools.Changed += Send;
        _yams.Changed += Send;
        _poker.Changed += SendCards;
        _belote.Changed += SendHands;
        _tarot.Changed += SendHands;
        _horses.Changed += Send;
        _extra.Changed += SendViews;
        _locks.Changed += OnLocksChanged;
    }

    public RoomState State
    {
        get
        {
            if (_locks.Closed)
                return new RoomState(_version, Texts.Language, false, true, null, ScreenMode.Join, null, null, [], null, [], JoinAddress, [], [], null, null, null, null, null, null);
            IReadOnlyList<Person> people = _people.All;
            HashSet<string?> present = [.. _connections.Values];
            ScreenMode screen = _screen;
            ShownMap? map = screen == ScreenMode.Map ? _maps.Shown(MapImageAddress, MapPictureAddress) : null;
            return new RoomState(
                _version,
                Texts.Language,
                _people.NeedsGameMaster,
                false,
                Playing(),
                screen == ScreenMode.Map && map is null ? ScreenMode.Scene : screen,
                Shown() is { } shown ? new ShownScene(shown.Title, shown.ImagePath is null || map is not null ? null : $"{ImageAddress}?scene={_sceneId}") : null,
                map,
                InGame ? [.. _cards.All.Select(Picture).OfType<ShownPicture>()] : [],
                _tools.Timer is { Shown: true } timer ? timer : null,
                [.. (_tools.Counters ?? []).Where(counter => counter.Shown).Select(counter => new ShownCounter(counter.Id, counter.Name, counter.Value))],
                JoinAddress,
                [.. people.Where(p => present.Contains(p.Id)).Select(p => p.Name)],
                _characters.LastRolls,
                _yams.State,
                _poker.State,
                _belote.State,
                _tarot.State,
                _horses.State,
                _extra.State);
        }
    }

    /// <summary>Always the picture of the scene being shown, and not under a map: the others stay a surprise.</summary>
    public const string ImageAddress = "/room/image";

    public const string MapImageAddress = "/room/map";

    /// <summary>Followed by the id of the picture of a token or of an item.</summary>
    public const string MapPictureAddress = "/room/map/pictures/";

    public string? ImagePath => _screen is ScreenMode.Black or ScreenMode.Map ? null : Shown()?.ImagePath;

    public const string EntryImageAddress = "/room/pictures";

    /// <summary>Only a picture being shown: the players cannot ask for another.</summary>
    public string? EntryImagePath(string mediaId) => InGame && _cards.All.FirstOrDefault(card => card.MediaId == mediaId) is { } card
        ? EntryPicture(card)?.ImagePath
        : null;

    /// <summary>Whether the screen shows the scene or the map, on which a picture may lie.</summary>
    private bool InGame => _screen is ScreenMode.Scene or ScreenMode.Map;

    public byte[]? DrawMap() => _screen == ScreenMode.Map ? _maps.DrawForPlayers() : null;

    /// <summary>Only while the players see what it stands for.</summary>
    public byte[]? MapPicture(string mediaId) => _screen == ScreenMode.Map ? _maps.SmallPicture(mediaId, forPlayers: true) : null;

    /// <summary>With the number of the machine: some phones cannot find it by its name.</summary>
    public string JoinAddress => $"http://{LocalAddress()?.ToString() ?? Dns.GetHostName()}:{_port}/";

    public ScreenMode Screen
    {
        get => _screen;
        set
        {
            _screen = value;
            if (InGame)
                _inGame = value;
            Send();
            _ = _hub.Clients.All.Marks(Marks);
        }
    }

    public MapMarks Marks => _screen == ScreenMode.Map && !_locks.Closed ? _marked.Marks : MapMarks.None;

    public Task MarkAsync(string mapId, MapMarks marks)
    {
        if (_maps.OpenId != mapId)
            return Task.CompletedTask;
        _marked = new Marked(mapId, marks);
        return _hub.Clients.All.Marks(Marks);
    }

    /// <summary>Lays a picture, as a card, on the scene or on the map, after those already there.</summary>
    /// <param name="entryId">Null for a picture of the team or of a character.</param>
    public void ShowPicture(string mediaId, string? entryId = null)
    {
        ChangeCards(cards => new Cards([.. cards.Without(mediaId), new Card(mediaId, entryId)], null));
        Screen = _inGame;
    }

    /// <param name="mediaId">The one to put large in the middle of the screen. Null: all of them are small.</param>
    public void FocusPicture(string? mediaId)
    {
        ChangeCards(cards => cards with { FocusedId = mediaId });
        Send();
    }

    /// <param name="mediaId">Null for all of them.</param>
    public void HidePicture(string? mediaId)
    {
        ChangeCards(cards => mediaId is null ? Cards.None : cards with { All = [.. cards.Without(mediaId)] });
        Send();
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
        _maps.Changed -= OnMapsChanged;
        _characters.Changed -= SendSheets;
        _characters.Rolled -= _maps.TakeRoll;
        _audio.Changed -= OnAudioChanged;
        _tools.Changed -= Send;
        _yams.Changed -= Send;
        _poker.Changed -= SendCards;
        _belote.Changed -= SendHands;
        _tarot.Changed -= SendHands;
        _horses.Changed -= Send;
        _extra.Changed -= SendViews;
        _locks.Changed -= OnLocksChanged;
    }

    private void WriteWhoIsThere()
    {
        HashSet<string?> present = [.. _connections.Values];
        _journal.Arrive([.. _people.All.Where(person => !person.GameMaster && present.Contains(person.Id)).Select(person => person.Name)]);
    }

    private void OnLocksChanged()
    {
        // Those who arrived before the code know nothing yet.
        if (!_locks.Closed)
        {
            SendSheets();
            SendCards();
            SendHands();
            SendViews();
        }
        Send();
    }

    private void Send() => _ = SendAsync();

    private void OnMapsChanged()
    {
        // What was shown on a map means nothing on the next one.
        if (_marked.MapId != _maps.OpenId && _marked.Marks != MapMarks.None)
        {
            _marked = new Marked("", MapMarks.None);
            _ = _hub.Clients.All.Marks(MapMarks.None);
        }
        Send();
    }

    private void SendSheets()
    {
        Send();
        Dictionary<string, Person> people = _people.All.ToDictionary(person => person.Id);
        foreach ((string connection, string? personId) in _connections)
            _ = _hub.Clients.Client(connection).Sheet(_characters.SheetFor(people.GetValueOrDefault(personId ?? "")));
    }

    private void SendCards()
    {
        // Each one's own first: the new state of the match already counts on them.
        Dictionary<string, Person> people = _people.All.ToDictionary(person => person.Id);
        foreach ((string connection, string? personId) in _connections)
            _ = _hub.Clients.Client(connection).Cards(_poker.CardsOf(people.GetValueOrDefault(personId ?? "")));
        Send();
    }

    /// <summary>For the games of tricks: one of them at most is being played.</summary>
    public OwnHand? HandOf(Person? person) => _belote.HandOf(person) ?? _tarot.HandOf(person);

    private void SendHands()
    {
        // Like the above.
        Dictionary<string, Person> people = _people.All.ToDictionary(person => person.Id);
        foreach ((string connection, string? personId) in _connections)
            _ = _hub.Clients.Client(connection).Hand(HandOf(people.GetValueOrDefault(personId ?? "")));
        Send();
    }

    private void SendViews()
    {
        Dictionary<string, Person> people = _people.All.ToDictionary(person => person.Id);
        foreach ((string connection, string? personId) in _connections)
            _ = _hub.Clients.Client(connection).Extra(_extra.ViewOf(people.GetValueOrDefault(personId ?? "")));
        Send();
    }

    private void OnTableChanged()
    {
        // The progress of an installation does not concern the players.
        (string? Name, ActiveGame? Game) playing = (Playing(), _table.Status.Active);
        if (playing == _lastPlaying)
            return;
        _lastPlaying = playing;
        WriteWhoIsThere();
        _screen = _inGame = ScreenMode.Scene;
        _sceneId = null;
        _cards = Cards.None;
        Send();
    }

    /// <summary>A general ambiance changes the sound, not what everyone sees.</summary>
    private void OnAudioChanged()
    {
        if (_audio.State.SceneId is not { } id || id == _sceneId || _table.PictureOf(id) is null)
            return;
        // Before the map opens, which already tells the screens.
        _cards = Cards.None;
        _sceneId = id;
        _journal.Scene(id, _table.PictureOf(id)!.Value.Title);
        bool mapped = _maps.OpenForScene(id);
        _inGame = mapped ? ScreenMode.Map : ScreenMode.Scene;
        if (InGame)
            _screen = _inGame;
        Send();
    }

    private (string Title, string? ImagePath)? Shown() => _sceneId is { } id ? _table.PictureOf(id) : null;

    /// <summary>Two devices of the game master may change them at the same time.</summary>
    private void ChangeCards(Func<Cards, Cards> change)
    {
        lock (_cardsLock)
            _cards = change(_cards);
    }

    private (string Title, string ImagePath)? EntryPicture(Card card) =>
        card.EntryId is { } entry ? _table.PictureOfEntry(entry, card.MediaId) : null;

    /// <summary>Null once it has been removed from the team.</summary>
    private ShownPicture? Picture(Card card)
    {
        (string Title, string Image)? shown = card.EntryId is null
            ? TeamPicture(card.MediaId)
            : EntryPicture(card) is { } entry ? (entry.Title, $"{EntryImageAddress}/{card.MediaId}") : null;
        return shown is { } found ? new ShownPicture(card.MediaId, found.Title, found.Image, card.MediaId == _cards.FocusedId) : null;
    }

    private (string Title, string Image)? TeamPicture(string id) => _table.Status.Active?.TeamId is { } teamId
        ? _teams.Read(all =>
        {
            if (all.GetValueOrDefault(teamId) is not { } team)
                return ((string, string)?)null;
            if (team.Medias.Find(media => media.Id == id) is { Kind: MediaKind.Image } own)
                return (team.Name, ShownMedia.AddressOf(team, own));
            return team.Characters
                .Select(character => (character.Name, Media: character.Medias.Find(media => media.Id == id)))
                .Where(found => found.Media is { Kind: MediaKind.Image })
                .Select(found => ((string, string)?)(found.Name, ShownMedia.AddressOf(team, found.Media!)))
                .FirstOrDefault();
        })
        : null;

    private sealed record Marked(string MapId, MapMarks Marks);

    /// <param name="EntryId">Null for a picture of the team or of a character.</param>
    private sealed record Card(string MediaId, string? EntryId);

    private sealed record Cards(IReadOnlyList<Card> All, string? FocusedId)
    {
        public static readonly Cards None = new([], null);

        public IEnumerable<Card> Without(string mediaId) => All.Where(card => card.MediaId != mediaId);
    }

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
