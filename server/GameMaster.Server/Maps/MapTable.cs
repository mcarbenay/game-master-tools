using System.Globalization;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Characters;
using GameMaster.Server.People;
using GameMaster.Server.Table;

namespace GameMaster.Server.Maps;

/// <summary>What happened in a campaign during the game. Installing the campaign again leaves it untouched.</summary>
public sealed class CampaignProgress
{
    /// <summary>The map on the table, or null.</summary>
    public string? MapId { get; set; }

    public Dictionary<string, MapProgress> Maps { get; set; } = [];

    /// <summary>By person id.</summary>
    public Dictionary<string, Character> Characters { get; set; } = [];
}

/// <summary>Only what differs from the preparation.</summary>
public sealed class MapProgress
{
    /// <summary>Whether the players see it, by room id.</summary>
    public Dictionary<string, bool> Rooms { get; set; } = [];

    /// <summary>Where they were moved, by token id or by person id.</summary>
    public Dictionary<string, MapPoint> Tokens { get; set; } = [];
}

/// <summary>From 0 to 1 across the map. For a token, the top left corner of its cell.</summary>
public sealed record MapPoint(double X, double Y);

/// <summary>Everything about the maps, for the game master alone.</summary>
/// <param name="Open">The map on the table, or null when none has been chosen.</param>
public sealed record MapsState(IReadOnlyList<MapName> Maps, OpenMap? Open);

public sealed record MapName(string Id, string Name);

/// <param name="Image">Address of the whole picture, which only the game master can read.</param>
/// <param name="Players">What the players see of it when the common screen shows the map.</param>
public sealed record OpenMap(
    string Id, string Name, int Columns, int Rows, string? Image,
    IReadOnlyList<OpenRoom> Rooms, IReadOnlyList<OpenToken> Tokens, ShownMap Players);

public sealed record OpenRoom(string Id, string Name, double X, double Y, double Width, double Height, bool Visible);

/// <param name="Player">Whether it stands for a player. The others are played by the game master.</param>
/// <param name="Visible">A token is seen when its room is.</param>
public sealed record OpenToken(string Id, string Name, double X, double Y, bool Player, bool Visible);

/// <summary>What anyone in the house may see of a map: nothing here tells that something else is hidden.</summary>
/// <param name="Image">Address of the picture, where only the rooms shown are drawn.</param>
public sealed record ShownMap(
    int Columns, int Rows, string? Image, IReadOnlyList<ShownRoom> Rooms, IReadOnlyList<ShownToken> Tokens);

public sealed record ShownRoom(string Id, string Name, double X, double Y, double Width, double Height);

public sealed record ShownToken(string Id, string Name, double X, double Y, bool Player);

/// <summary>The map on the table: its rooms revealed one by one, its tokens moved.</summary>
public sealed class MapTable(SettingsStore settings, TableService table, PeopleStore people, MapPicture picture)
{
    public const string PlayersImageAddress = TableEndpoints.Path + "/map/players";

    private readonly Lock _lock = new();
    private string _pictureKey = "";
    private string _pictureVersion = "";

    public event Action? Changed;

    public MapsState State => table.Playing is { } content
        ? new MapsState([.. MapsOf(content).Select(map => new MapName(map.Id, map.Name))], OpenMap(content))
        : new MapsState([], null);

    /// <summary>What to show on the common screen, or null without an open map.</summary>
    public ShownMap? Shown(string imageAddress) =>
        table.Playing is { } content && OpenMap(content) is { Players: { } shown }
            ? shown with { Image = shown.Image?.Replace(PlayersImageAddress, imageAddress, StringComparison.Ordinal) }
            : null;

    /// <summary>The whole picture of a map, or null.</summary>
    public string? ImagePath(string mapId) =>
        table.Playing is { } content && MapsOf(content).FirstOrDefault(map => map.Id == mapId) is { } map
            ? table.ImagePath(content, map.ImageId)
            : null;

    /// <summary>The picture of the open map without what is hidden, as a JPEG file, or null.</summary>
    public byte[]? DrawForPlayers() =>
        table.Playing is { } content && OpenMap(content) is { } map && ImagePath(map.Id) is { } path
            ? picture.Draw(path, map.Rooms)
            : null;

    public void Open(string mapId)
    {
        (CampaignContent content, _) = Require(mapId);
        settings.Update(s => ProgressOf(s, content).MapId = mapId);
        Changed?.Invoke();
    }

    /// <summary>Opens the map of a scene. Returns false when it has none.</summary>
    public bool OpenForScene(string sceneId)
    {
        if (table.Playing is not { } content
            || content.Scenes.FirstOrDefault(scene => scene.Id == sceneId)?.MapId is not { } mapId
            || MapsOf(content).All(map => map.Id != mapId))
            return false;
        Open(mapId);
        return true;
    }

    public void ShowRoom(string mapId, string roomId, bool visible)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        if (map.Rooms.All(room => room.Id != roomId))
            throw new CampaignException(Texts.Say($"Cette pièce n'existe plus."));
        settings.Update(s => ProgressOf(s, content, mapId).Rooms[roomId] = visible);
        Changed?.Invoke();
    }

    /// <summary>Puts a token in the cell that contains the point.</summary>
    public void MoveToken(string mapId, string tokenId, double x, double y)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        if (map.Tokens.All(token => token.Id != tokenId) && Players.All(person => person.Id != tokenId))
            throw new CampaignException(Texts.Say($"Ce pion n'existe plus."));
        MapPoint cell = Cell(map, Math.Floor(x * map.Columns), Math.Floor(y * map.Rows));
        settings.Update(s => ProgressOf(s, content, mapId).Tokens[tokenId] = cell);
        Changed?.Invoke();
    }

    private IEnumerable<Person> Players => people.All.Where(person => !person.GameMaster);

    private static IReadOnlyList<CampaignContent.Map> MapsOf(CampaignContent content) => content.Maps ?? [];

    private static MapPoint Cell(CampaignContent.Map map, double column, double row) => new(
        Math.Clamp(column, 0, map.Columns - 1) / map.Columns, Math.Clamp(row, 0, map.Rows - 1) / map.Rows);

    private (CampaignContent Content, CampaignContent.Map Map) Require(string mapId) =>
        table.Playing is { } content && MapsOf(content).FirstOrDefault(map => map.Id == mapId) is { } map
            ? (content, map)
            : throw new CampaignException(Texts.Say($"Cette carte n'existe plus."));

    private static CampaignProgress ProgressOf(AppSettings s, CampaignContent content)
    {
        if (!s.Progress.TryGetValue(content.Campaign.Id, out CampaignProgress? progress))
            s.Progress[content.Campaign.Id] = progress = new CampaignProgress();
        return progress;
    }

    private static MapProgress ProgressOf(AppSettings s, CampaignContent content, string mapId)
    {
        CampaignProgress campaign = ProgressOf(s, content);
        if (!campaign.Maps.TryGetValue(mapId, out MapProgress? progress))
            campaign.Maps[mapId] = progress = new MapProgress();
        return progress;
    }

    private OpenMap? OpenMap(CampaignContent content)
    {
        (string? mapId, Dictionary<string, bool> shown, Dictionary<string, MapPoint> moved) = settings.Read(s =>
        {
            CampaignProgress? campaign = s.Progress.GetValueOrDefault(content.Campaign.Id);
            MapProgress? map = campaign?.Maps.GetValueOrDefault(campaign.MapId ?? "");
            return (campaign?.MapId, new Dictionary<string, bool>(map?.Rooms ?? []), new Dictionary<string, MapPoint>(map?.Tokens ?? []));
        });
        if (MapsOf(content).FirstOrDefault(map => map.Id == mapId) is not { } map)
            return null;

        OpenRoom[] rooms = [.. map.Rooms.Select(room => new OpenRoom(
            room.Id, room.Name, room.X, room.Y, room.Width, room.Height, shown.GetValueOrDefault(room.Id, room.Visible)))];
        MapPoint start = map.Start ?? new MapPoint(0, 0);
        OpenToken[] tokens =
        [
            // Two by two from the start, until they are moved.
            .. Players.Select((person, index) => Token(
                person.Id, person.Name, Cell(map, Math.Round(start.X * map.Columns) + index % 2, Math.Round(start.Y * map.Rows) + index / 2), true)),
            .. map.Tokens.Select(token => Token(token.Id, token.Name, new MapPoint(token.X, token.Y), false)),
        ];
        string? path = table.ImagePath(content, map.ImageId);
        ShownMap players = new(
            map.Columns,
            map.Rows,
            path is not null && picture.CanRead(path) ? $"{PlayersImageAddress}?v={VersionOf(path, rooms)}" : null,
            [.. rooms.Where(room => room.Visible).Select(room => new ShownRoom(room.Id, room.Name, room.X, room.Y, room.Width, room.Height))],
            [.. tokens.Where(token => token.Visible).Select(token => new ShownToken(token.Id, token.Name, token.X, token.Y, token.Player))]);
        return new OpenMap(
            map.Id, map.Name, map.Columns, map.Rows,
            path is null ? null : $"{TableEndpoints.Path}/maps/{Uri.EscapeDataString(map.Id)}/image",
            rooms, tokens, players);

        OpenToken Token(string id, string name, MapPoint prepared, bool player)
        {
            MapPoint at = moved.GetValueOrDefault(id, prepared);
            double x = at.X + 0.5 / map.Columns;
            double y = at.Y + 0.5 / map.Rows;
            // The last room drawn is above the others.
            OpenRoom? room = rooms.LastOrDefault(r => x >= r.X && x < r.X + r.Width && y >= r.Y && y < r.Y + r.Height);
            return new OpenToken(id, name, at.X, at.Y, player, room is { Visible: true });
        }
    }

    /// <summary>Changes with what the picture shows, so that the screens load it again. Random: it tells nothing.</summary>
    private string VersionOf(string path, IEnumerable<OpenRoom> rooms)
    {
        string key = string.Join('|', rooms
            .Select(room => string.Create(CultureInfo.InvariantCulture, $"{room.X} {room.Y} {room.Width} {room.Height} {room.Visible}"))
            .Prepend(path));
        lock (_lock)
        {
            if (key != _pictureKey)
                (_pictureKey, _pictureVersion) = (key, Guid.NewGuid().ToString("N"));
            return _pictureVersion;
        }
    }
}
