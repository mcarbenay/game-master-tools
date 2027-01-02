using System.Collections.Concurrent;
using System.Globalization;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Characters;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using GameMaster.Server.Teams;

namespace GameMaster.Server.Maps;

/// <summary>How the settings kept the progress before there were teams. See <see cref="TeamMigration"/>.</summary>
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

    /// <summary>The items moved, turned, added or removed, by id.</summary>
    public Dictionary<string, LaidItem> Items { get; set; } = [];

    /// <summary>Whether the players miss it even in a room that they see, by id of a token or of an item.</summary>
    public Dictionary<string, bool> Hidden { get; set; } = [];

    /// <summary>By token id, for those without a character: see <see cref="Character.States"/>.</summary>
    public Dictionary<string, List<string>> States { get; set; } = [];

    /// <summary>What was revealed or hidden by hand, see <see cref="MapCover"/>, or null.</summary>
    public string? Cover { get; set; }

    /// <summary>The part that fills the common screen, or null for the whole map.</summary>
    public MapArea? View { get; set; }

    /// <summary>Null in peace.</summary>
    public Fight? Fight { get; set; }
}

/// <summary>From 0 to 1 across the map.</summary>
public sealed record MapArea(double X, double Y, double Width, double Height);

/// <summary>Where an item lies during the game.</summary>
/// <param name="Removed">Kept, so that it does not come back from the preparation.</param>
public sealed record LaidItem(string ItemId, double X, double Y, int Turns, bool Removed = false);

/// <summary>From 0 to 1 across the map. For a token, the top left corner of its cell.</summary>
public sealed record MapPoint(double X, double Y);

/// <summary>Everything about the maps, for the game master alone.</summary>
/// <param name="Open">The map on the table, or null when none has been chosen.</param>
/// <param name="Items">What can be laid on it.</param>
/// <param name="States">What can be put around a token.</param>
public sealed record MapsState(IReadOnlyList<MapName> Maps, OpenMap? Open, IReadOnlyList<MapName> Items, IReadOnlyList<TokenState> States);

public sealed record MapName(string Id, string Name);

/// <param name="Image">Address of the whole picture, which only the game master can read.</param>
/// <param name="Shade">Address of a drawing that darkens what the players miss, or null when the rooms tell it all.</param>
/// <param name="CanUndo">Whether the last stroke can be taken back.</param>
/// <param name="Players">What the players see of it when the common screen shows the map.</param>
public sealed record OpenMap(
    string Id, string Name, int Columns, int Rows, string? Image, string? Shade, bool CanUndo,
    IReadOnlyList<OpenRoom> Rooms, IReadOnlyList<OpenItem> Items, IReadOnlyList<OpenToken> Tokens, OpenFight? Fight, ShownMap Players);

public sealed record OpenRoom(string Id, string Name, double X, double Y, double Width, double Height, bool Visible);

/// <param name="Player">Whether it stands for a player. The others are played by the game master.</param>
/// <param name="Image">Address of its picture, or null.</param>
/// <param name="Visible">A token is seen when its room is, unless it is hidden. Without any room, the whole map is seen.</param>
public sealed record OpenToken(
    string Id, string Name, double X, double Y, bool Player, string? Image, IReadOnlyList<TokenState> States, bool Hidden, bool Visible);

/// <param name="X">As for a token. Measures go from 0 to 1 across the map.</param>
/// <param name="Shape">The cells it takes, once turned.</param>
/// <param name="Turns">Of its picture, in quarters, clockwise.</param>
/// <param name="Visible">Seen when one of its cells is in a room that the players see, and none in a hidden one.</param>
public sealed record OpenItem(
    string Id, string Name, double X, double Y, double Width, double Height, IReadOnlyList<string> Shape, int Turns,
    string? Image, bool Blocking, bool Hidden, bool Visible);

/// <summary>What anyone in the house may see of a map: nothing here tells that something else is hidden.</summary>
/// <param name="Image">Address of the picture, where only what is shown is drawn.</param>
/// <param name="Freehand">Whether some of it was revealed by hand: the picture tells what is seen, the rooms do not.</param>
/// <param name="CellSize">The length of the side of a cell, or 0 when distances are told in cells.</param>
/// <param name="Unit">Of that length, such as "m".</param>
/// <param name="View">The part that fills the common screen, or null for all of it.</param>
/// <param name="Fight">Null in peace.</param>
public sealed record ShownMap(
    int Columns, int Rows, string? Image, bool Freehand, double CellSize, string Unit,
    IReadOnlyList<ShownRoom> Rooms, IReadOnlyList<ShownItem> Items, IReadOnlyList<ShownToken> Tokens, MapArea? View, ShownFight? Fight);

public sealed record ShownRoom(string Id, string Name, double X, double Y, double Width, double Height);

public sealed record ShownToken(string Id, string Name, double X, double Y, bool Player, string? Image, IReadOnlyList<TokenState> States);

public sealed record ShownItem(
    string Id, string Name, double X, double Y, double Width, double Height, IReadOnlyList<string> Shape, int Turns, string? Image, bool Blocking);

/// <summary>The map on the table: its rooms revealed one by one, its tokens and its items moved.</summary>
public sealed partial class MapTable(
    SettingsStore settings, TeamStore teams, TableService table, PeopleStore people, CharacterTable characters, MapPicture picture)
{
    public const string PlayersImageAddress = TableEndpoints.Path + "/map/players";

    /// <summary>Followed by the id of the picture of a token or of an item.</summary>
    private const string PicturesAddress = TableEndpoints.Path + "/map/pictures/";

    private const int SmallSide = 512;
    private const int MaxLaid = 300;
    private const int MaxStates = 30;
    private const int MaxNameLength = 30;

    private readonly Lock _lock = new();
    private string _pictureKey = "";
    private string _pictureVersion = "";
    private readonly ConcurrentDictionary<string, byte[]?> _small = [];

    public event Action? Changed;

    public MapsState State => table.Playing is { } content
        ? new MapsState(
            [.. MapsOf(content).Select(map => new MapName(map.Id, map.Name))],
            OpenMap(content),
            [.. (content.MapItems ?? []).OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).Select(item => new MapName(item.Id, item.Name))],
            KnownStates())
        : new MapsState([], null, [], []);

    /// <summary>What to show on the common screen, or null without an open map.</summary>
    /// <param name="picturesAddress">Where the players find those of the tokens and of the items.</param>
    public ShownMap? Shown(string imageAddress, string picturesAddress)
    {
        if (table.Playing is not { } content || OpenMap(content) is not { Players: { } shown })
            return null;
        return shown with
        {
            Image = shown.Image?.Replace(PlayersImageAddress, imageAddress, StringComparison.Ordinal),
            Items = [.. shown.Items.Select(item => item with { Image = ForPlayers(item.Image) })],
            Tokens = [.. shown.Tokens.Select(token => token with { Image = ForPlayers(token.Image) })],
        };

        string? ForPlayers(string? image) => image?.Replace(PicturesAddress, picturesAddress, StringComparison.Ordinal);
    }

    /// <summary>The picture of a token or of an item of the open map, as a small WebP file, or null.</summary>
    /// <param name="forPlayers">Only what they see now: they cannot ask for another.</param>
    public byte[]? SmallPicture(string mediaId, bool forPlayers)
    {
        if (table.Playing is not { } content || OpenMap(content) is not { } map)
            return null;
        string address = PicturesAddress + mediaId;
        bool used = forPlayers
            ? map.Players.Items.Any(item => item.Image == address) || map.Players.Tokens.Any(token => token.Image == address)
            : map.Items.Any(item => item.Image == address) || map.Tokens.Any(token => token.Image == address);
        return used && table.ImagePath(content, mediaId) is { } path
            ? _small.GetOrAdd(path, _ => MapPicture.Shrink(path, SmallSide))
            : null;
    }

    /// <summary>The whole picture of a map, or null.</summary>
    public string? ImagePath(string mapId) =>
        table.Playing is { } content && MapsOf(content).FirstOrDefault(map => map.Id == mapId) is { } map
            ? table.ImagePath(content, map.ImageId)
            : null;

    /// <summary>The picture of the open map without what is hidden, as a JPEG file, or null.</summary>
    public byte[]? DrawForPlayers() =>
        table.Playing is { } content && OpenMap(content) is { } map
            ? ImagePath(map.Id) is { } path && picture.CanRead(path)
                ? map.Players.Freehand ? picture.Draw(path, map.Columns, map.Rows, Reveal(content, map)) : picture.Draw(path, map.Rooms.Count > 0 ? map.Rooms : [Everything])
                : map.Players.Freehand ? picture.Draw(null, map.Columns, map.Rows, Reveal(content, map)) : null
            : null;

    public void Open(string mapId)
    {
        (CampaignContent content, _) = Require(mapId);
        Update(content, run => run.MapId = mapId);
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
        CampaignContent.MapRoom shown = map.Rooms.First(room => room.Id == roomId);
        Update(content, run =>
        {
            MapProgress progress = MapOf(run, mapId);
            progress.Rooms[roomId] = visible;
            // The whole room, even where it was painted.
            progress.Cover = CoverOf(progress.Cover)?.Without(shown.X, shown.Y, shown.Width, shown.Height).Write();
        });
        ForgetStrokes();
        Changed?.Invoke();
    }

    /// <summary>Puts a token in the cell that contains the point.</summary>
    /// <param name="anyway">Even where an item leaves no room.</param>
    public void MoveToken(string mapId, string tokenId, double x, double y, bool anyway = false)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        RequireToken(map, tokenId);
        MapPoint cell = Cell(map, Math.Floor(x * map.Columns), Math.Floor(y * map.Rows));
        if (!anyway && BlockerAt(content, map, cell) is { } blocker)
            throw new CampaignException(Texts.Say($"Il y a déjà un objet sur cette case : {blocker}."));
        Update(content, run => MapOf(run, mapId).Tokens[tokenId] = cell);
        Changed?.Invoke();
    }

    /// <param name="id">Of a token or of an item.</param>
    public void Hide(string mapId, string id, bool hidden)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        if (!LaidOn(content, map).ContainsKey(id))
            RequireToken(map, id);
        Update(content, run => MapOf(run, mapId).Hidden[id] = hidden);
        Changed?.Invoke();
    }

    /// <summary>Lays one more of these items, its middle where the point is.</summary>
    public void LayItem(string mapId, string itemId, double x, double y)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        if (LaidOn(content, map).Count >= MaxLaid)
            throw new CampaignException(Texts.Say($"Il y a déjà trop d'objets sur cette carte."));
        Lay(content, map, Guid.NewGuid().ToString("N"), new LaidItem(itemId, 0, 0, 0), x, y);
    }

    public void MoveItem(string mapId, string id, double x, double y)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        Lay(content, map, id, RequireLaid(content, map, id), x, y);
    }

    /// <summary>A quarter of a turn, clockwise, around its middle.</summary>
    public void TurnItem(string mapId, string id)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        LaidItem laid = RequireLaid(content, map, id);
        IReadOnlyList<string> shape = ShapeOf(content, laid);
        Lay(content, map, id, laid with { Turns = (laid.Turns + 1) % 4 }, laid.X + shape[0].Length / 2.0 / map.Columns, laid.Y + shape.Count / 2.0 / map.Rows);
    }

    public void RemoveItem(string mapId, string id)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        LaidItem laid = RequireLaid(content, map, id);
        bool prepared = (map.Items ?? []).Any(item => item.Id == id);
        Update(content, run =>
        {
            MapProgress progress = MapOf(run, mapId);
            progress.Hidden.Remove(id);
            if (prepared)
                progress.Items[id] = laid with { Removed = true };
            else
                progress.Items.Remove(id);
        });
        Changed?.Invoke();
    }

    /// <summary>A state follows a character from one map to the next, and stays with the map for the others.</summary>
    public void SetState(string mapId, string tokenId, string stateId, bool on)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        RequireToken(map, tokenId);
        if (TeamId is not { } teamId)
            return;
        teams.Update(teamId, team =>
        {
            if (on && StatesFor(team).All(state => state.Id != stateId))
                throw new CampaignException(Texts.Say($"Cet état n'existe plus."));
            MapProgress progress = MapOf(team.RunOf(content), mapId);
            List<string> states = StatesOf(team, progress, tokenId);
            if (on && !states.Contains(stateId) && states.Count >= TokenStates.MaxPerToken)
                throw new CampaignException(Texts.Say($"Un pion porte {TokenStates.MaxPerToken} états au plus. Retires-en un d'abord."));
            Forget(progress.Fight, tokenId, stateId);
            states.Remove(stateId);
            if (on)
                states.Add(stateId);
        });
        Changed?.Invoke();
    }

    /// <summary>Makes up a state, and gives it to a token.</summary>
    public void AddState(string mapId, string tokenId, string name, bool good)
    {
        (_, CampaignContent.Map map) = Require(mapId);
        RequireToken(map, tokenId);
        string given = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (given.Length is 0 or > MaxNameLength)
            throw new CampaignException(Texts.Say($"Donne un nom de {MaxNameLength} lettres au plus à cet état."));
        if (TeamId is not { } teamId)
            return;
        string id = teams.Update(teamId, team =>
        {
            if (StatesFor(team).FirstOrDefault(state => string.Equals(state.Name, given, StringComparison.CurrentCultureIgnoreCase)) is { } known)
                return known.Id;
            if (team.States.Count >= MaxStates)
                throw new CampaignException(Texts.Say($"Il y a déjà {MaxStates} états à toi. Retires-en un d'abord."));
            TokenState made = new(Guid.NewGuid().ToString("N"), given, good, Own: true);
            team.States.Add(made);
            return made.Id;
        });
        SetState(mapId, tokenId, id, on: true);
    }

    /// <summary>Forgets a state made up here, and takes it away from everyone.</summary>
    public void RemoveState(string stateId)
    {
        if (TeamId is not { } teamId)
            return;
        teams.Update(teamId, team =>
        {
            if (team.States.RemoveAll(state => state.Id == stateId) == 0)
                return;
            IEnumerable<List<string>> everywhere = team.Campaigns.Values
                .SelectMany(run => run.Maps.Values).SelectMany(map => map.States.Values)
                .Concat(team.Characters.Select(character => character.States));
            foreach (List<string> states in everywhere)
                states.Remove(stateId);
            foreach (MapProgress map in team.Campaigns.Values.SelectMany(run => run.Maps.Values))
                map.Fight?.Timed.RemoveAll(timed => timed.StateId == stateId);
        });
        Changed?.Invoke();
    }

    /// <summary>A map without rooms hides nothing by itself.</summary>
    private static readonly OpenRoom Everything = new("", "", 0, 0, 1, 1, true);

    private static IEnumerable<TokenState> StatesFor(Team team) => TokenStates.Common.Concat(team.States);

    private IReadOnlyList<TokenState> KnownStates() =>
        teams.Read(all => all.GetValueOrDefault(TeamId ?? "") is { } team ? StatesFor(team).ToArray() : []);

    /// <summary>Who a player plays, or null. Never for the other tokens.</summary>
    private Character? CharacterOf(Team team, string tokenId) =>
        people.All.FirstOrDefault(person => person.Id == tokenId && !person.GameMaster) is { } person
            ? teams.PlayedBy(team, TeamStore.RefOf(person))
            : null;

    /// <summary>The ids of the states of a token, to change them.</summary>
    private List<string> StatesOf(Team team, MapProgress progress, string tokenId)
    {
        if (CharacterOf(team, tokenId) is { } character)
            return character.States;
        if (!progress.States.TryGetValue(tokenId, out List<string>? states))
            progress.States[tokenId] = states = [];
        return states;
    }

    private bool IsToken(CampaignContent.Map map, string id) => map.Tokens.Any(token => token.Id == id) || IsPlayer(id);

    private void RequireToken(CampaignContent.Map map, string tokenId)
    {
        if (!IsToken(map, tokenId))
            throw new CampaignException(Texts.Say($"Ce pion n'existe plus."));
    }

    private LaidItem RequireLaid(CampaignContent content, CampaignContent.Map map, string id) =>
        LaidOn(content, map).GetValueOrDefault(id) ?? throw NoItem();

    private static CampaignException NoItem() => new(Texts.Say($"Cet objet n'existe plus."));

    private static CampaignContent.MapItem? ItemOf(CampaignContent content, LaidItem laid) =>
        (content.MapItems ?? []).FirstOrDefault(item => item.Id == laid.ItemId);

    /// <summary>Once turned.</summary>
    private static IReadOnlyList<string> ShapeOf(CampaignContent content, LaidItem laid) =>
        ItemShape.Turn((ItemOf(content, laid) ?? throw NoItem()).Shape, laid.Turns);

    /// <param name="x">Of its middle, like y.</param>
    private void Lay(CampaignContent content, CampaignContent.Map map, string id, LaidItem laid, double x, double y)
    {
        IReadOnlyList<string> shape = ShapeOf(content, laid);
        // The cell touched is the one of the middle, or the one just after it.
        MapPoint corner = new(
            Corner(Math.Floor(x * map.Columns + Nudge) - shape[0].Length / 2, shape[0].Length, map.Columns),
            Corner(Math.Floor(y * map.Rows + Nudge) - shape.Count / 2, shape.Count, map.Rows));
        Update(content, run => MapOf(run, map.Id).Items[id] = laid with { X = corner.X, Y = corner.Y });
        Changed?.Invoke();

        static double Corner(double cell, int length, int count) => Math.Clamp(cell, 0, Math.Max(0, count - length)) / count;
    }

    /// <summary>A point on the line between two cells is in the second one, even once rounded.</summary>
    private const double Nudge = 1e-6;

    /// <summary>What lies on a map now, from the preparation and from the game, without what was removed.</summary>
    private Dictionary<string, LaidItem> LaidOn(CampaignContent content, CampaignContent.Map map)
    {
        Dictionary<string, LaidItem> laid = (map.Items ?? []).ToDictionary(
            item => item.Id, item => new LaidItem(item.ItemId, item.X, item.Y, item.Turns));
        foreach ((string id, LaidItem item) in ProgressOf(content, map.Id).Items)
            laid[id] = item;
        // Another version of the campaign may have lost some.
        return laid.Where(one => !one.Value.Removed && ItemOf(content, one.Value) is not null).ToDictionary();
    }

    private static IEnumerable<(int Column, int Row)> CellsOf(CampaignContent.Map map, IReadOnlyList<string> shape, double x, double y) =>
        ItemShape.Cells(shape, (int)Math.Round(x * map.Columns), (int)Math.Round(y * map.Rows));

    /// <summary>The name of what leaves no room in a cell, or null.</summary>
    private string? BlockerAt(CampaignContent content, CampaignContent.Map map, MapPoint cell)
    {
        (int Column, int Row) wanted = ((int)Math.Round(cell.X * map.Columns), (int)Math.Round(cell.Y * map.Rows));
        return LaidOn(content, map).Values
            .Where(laid => ItemOf(content, laid) is { Blocking: true } && CellsOf(map, ShapeOf(content, laid), laid.X, laid.Y).Contains(wanted))
            .Select(laid => ItemOf(content, laid)!.Name)
            .FirstOrDefault();
    }

    /// <summary>A copy: the team may change meanwhile.</summary>
    private MapProgress ProgressOf(CampaignContent content, string mapId) => teams.Read(all =>
    {
        MapProgress? map = all.GetValueOrDefault(TeamId ?? "")?.Campaigns.GetValueOrDefault(content.Campaign.Id)?.Maps.GetValueOrDefault(mapId);
        return new MapProgress
        {
            Rooms = new(map?.Rooms ?? []),
            Tokens = new(map?.Tokens ?? []),
            Items = new(map?.Items ?? []),
            Hidden = new(map?.Hidden ?? []),
            States = (map?.States ?? []).ToDictionary(one => one.Key, one => one.Value.ToList()),
            Cover = map?.Cover,
            View = map?.View,
            Fight = map?.Fight?.Copy(),
        };
    });

    private IEnumerable<Person> Players => people.All.Where(person => !person.GameMaster);

    private static IReadOnlyList<CampaignContent.Map> MapsOf(CampaignContent content) => content.Maps ?? [];

    private static MapPoint Cell(CampaignContent.Map map, double column, double row) => new(
        Math.Clamp(column, 0, map.Columns - 1) / map.Columns, Math.Clamp(row, 0, map.Rows - 1) / map.Rows);

    private (CampaignContent Content, CampaignContent.Map Map) Require(string mapId) =>
        table.Playing is { } content && MapsOf(content).FirstOrDefault(map => map.Id == mapId) is { } map
            ? (content, map)
            : throw new CampaignException(Texts.Say($"Cette carte n'existe plus."));

    private string? TeamId => settings.Read(s => s.Active)?.TeamId;

    private void Update(CampaignContent content, Action<CampaignRun> update) => UpdateTeam(team => update(team.RunOf(content)));

    private void UpdateTeam(Action<Team> update)
    {
        if (TeamId is { } id)
            teams.Update(id, update);
    }

    /// <summary>The map on the table, or null.</summary>
    public string? OpenId => table.Playing is { } content
        ? teams.Read(all => all.GetValueOrDefault(TeamId ?? "")?.Campaigns.GetValueOrDefault(content.Campaign.Id)?.MapId)
        : null;

    private OpenMap? OpenMapNow => table.Playing is { } content ? OpenMap(content) : null;

    private static MapProgress MapOf(CampaignRun run, string mapId)
    {
        if (!run.Maps.TryGetValue(mapId, out MapProgress? progress))
            run.Maps[mapId] = progress = new MapProgress();
        return progress;
    }

    private OpenMap? OpenMap(CampaignContent content)
    {
        string? mapId = teams.Read(all =>
            all.GetValueOrDefault(TeamId ?? "")?.Campaigns.GetValueOrDefault(content.Campaign.Id)?.MapId);
        if (MapsOf(content).FirstOrDefault(map => map.Id == mapId) is not { } map)
            return null;

        MapProgress progress = ProgressOf(content, map.Id);
        // What their characters look like and what happens to them, by person id.
        Dictionary<string, (string? Image, List<string> States)> played = teams.Read(all =>
            all.GetValueOrDefault(TeamId ?? "") is { } team
                ? Players
                    .Select(person => (person.Id, Character: teams.PlayedBy(team, TeamStore.RefOf(person))))
                    .Where(one => one.Character is not null)
                    .ToDictionary(one => one.Id, one => (
                        one.Character!.PawnMedia is { } media ? ShownMedia.AddressOf(team, media) : null,
                        one.Character.States.ToList()))
                : []);
        IReadOnlyList<TokenState> known = KnownStates();
        Fighter[] fighters = progress.Fight is { } fought ? [.. InOrder(map, fought)] : [];
        string[] order = [.. fighters.Select(fighter => fighter.Id)];
        MapCover? cover = CoverOf(progress.Cover);
        bool covered = map.Covered && map.Rooms.Count == 0;
        bool freehand = cover is not null || covered;

        OpenRoom[] rooms = [.. map.Rooms.Select(room => new OpenRoom(
            room.Id, room.Name, room.X, room.Y, room.Width, room.Height, progress.Rooms.GetValueOrDefault(room.Id, room.Visible)))];
        MapPoint start = map.Start ?? new MapPoint(0, 0);
        OpenToken[] tokens =
        [
            // Two by two from the start, until they are moved.
            .. Players.Select((person, index) => Token(
                person.Id, person.Name, Cell(map, Math.Round(start.X * map.Columns) + index % 2, Math.Round(start.Y * map.Rows) + index / 2), true,
                played.GetValueOrDefault(person.Id).Image, false)),
            .. map.Tokens.Select(token => Token(
                token.Id, token.Name, new MapPoint(token.X, token.Y), false, SmallAddress(content, EntryOf(content, token)?.PawnId), token.Hidden)),
        ];
        OpenItem[] items = [.. LaidOn(content, map).Select(one => Item(one.Key, one.Value))];
        string? path = table.ImagePath(content, map.ImageId);
        bool readable = path is not null && picture.CanRead(path);
        string version = readable || freehand ? VersionOf($"{map.Id} {path} {covered} {progress.Cover}", rooms) : "";
        ShownMap players = new(
            map.Columns,
            map.Rows,
            version.Length > 0 ? $"{PlayersImageAddress}?v={version}" : null,
            freehand,
            map.CellSize,
            map.Unit,
            [.. rooms.Where(room => room.Visible && !PaintedOver(room)).Select(room => new ShownRoom(room.Id, room.Name, room.X, room.Y, room.Width, room.Height))],
            [.. items.Where(item => item.Visible).Select(item => new ShownItem(
                item.Id, item.Name, item.X, item.Y, item.Width, item.Height, item.Shape, item.Turns, item.Image, item.Blocking))],
            [.. tokens.Where(token => token.Visible).Select(token => new ShownToken(
                token.Id, token.Name, token.X, token.Y, token.Player, token.Image, token.States))],
            progress.View,
            ShownTo(progress.Fight, fighters, tokens));
        return new OpenMap(
            map.Id, map.Name, map.Columns, map.Rows,
            path is null ? null : $"{TableEndpoints.Path}/maps/{Uri.EscapeDataString(map.Id)}/image",
            freehand ? $"{ShadeAddress}?v={version}" : null,
            HasStrokes(map.Id),
            rooms, items, tokens,
            progress.Fight is { } fight
                ? new OpenFight(fight.Round, fight.ActiveId, fighters, characters.System?.InitiativeRoll is not null)
                : null,
            players);

        OpenToken Token(string id, string name, MapPoint prepared, bool player, string? image, bool hiddenFirst)
        {
            MapPoint at = progress.Tokens.GetValueOrDefault(id, prepared);
            bool hidden = progress.Hidden.GetValueOrDefault(id, hiddenFirst);
            List<string> states = played.TryGetValue(id, out (string? Image, List<string> States) character)
                ? character.States
                : progress.States.GetValueOrDefault(id, []);
            return new OpenToken(
                id, name, at.X, at.Y, player, image, [.. states.Select(state => known.FirstOrDefault(one => one.Id == state)).OfType<TokenState>().Select(state => state with { Left = LeftOf(id, state.Id) })],
                hidden, !hidden && SeenAt(at.X + 0.5 / map.Columns, at.Y + 0.5 / map.Rows) == true);
        }

        int? LeftOf(string id, string stateId) =>
            progress.Fight is { Round: > 0 } fight && fight.Timed.Find(timed => timed.TokenId == id && timed.StateId == stateId && !timed.Ended) is { } timed
                ? fight.Left(timed, order)
                : null;

        OpenItem Item(string id, LaidItem laid)
        {
            CampaignContent.MapItem item = ItemOf(content, laid)!;
            IReadOnlyList<string> shape = ShapeOf(content, laid);
            bool hidden = progress.Hidden.GetValueOrDefault(id, (map.Items ?? []).Any(one => one.Id == id && one.Hidden));
            bool[] seen = [.. CellsOf(map, shape, laid.X, laid.Y)
                .Select(cell => SeenAt((cell.Column + 0.5) / map.Columns, (cell.Row + 0.5) / map.Rows)).OfType<bool>()];
            return new OpenItem(
                id, item.Name, laid.X, laid.Y, (double)shape[0].Length / map.Columns, (double)shape.Count / map.Rows, shape, laid.Turns,
                SmallAddress(content, item.ImageId), item.Blocking, hidden, !hidden && seen.Length > 0 && seen.All(visible => visible));
        }

        // What was painted is above the rooms, and the last room drawn is above the others. Null out of all of them.
        bool? SeenAt(double x, double y) => cover?.At(x, y) ?? (rooms.Length == 0
            ? !covered
            : rooms.LastOrDefault(r => x >= r.X && x < r.X + r.Width && y >= r.Y && y < r.Y + r.Height)?.Visible);

        // Then its name would tell what the picture hides.
        bool PaintedOver(OpenRoom room) => cover is not null && !(
            from row in Enumerable.Range(0, map.Rows)
            from column in Enumerable.Range(0, map.Columns)
            let x = (column + 0.5) / map.Columns
            let y = (row + 0.5) / map.Rows
            where x >= room.X && x < room.X + room.Width && y >= room.Y && y < room.Y + room.Height
            select SeenAt(x, y)).Contains(true);
    }

    /// <summary>The entry that a token stands for. An older workshop only gives its name, such as "Goule 2".</summary>
    private static CampaignContent.LoreEntry? EntryOf(CampaignContent content, CampaignContent.MapToken token) => token.EntryId is { } id
        ? content.Lore?.FirstOrDefault(entry => entry.Id == id)
        : content.Lore?.FirstOrDefault(entry => entry.Type == "pnj"
            && (string.Equals(entry.Name, token.Name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(entry.Name, token.Name.TrimEnd(Digits).TrimEnd(), StringComparison.OrdinalIgnoreCase)));

    private static readonly char[] Digits = [.. "0123456789"];

    /// <summary>Null without a picture that the table can read.</summary>
    private string? SmallAddress(CampaignContent content, string? mediaId) =>
        table.ImagePath(content, mediaId) is { } path && picture.CanRead(path) ? PicturesAddress + mediaId : null;

    /// <summary>Changes with what the picture shows, so that the screens load it again. Random: it tells nothing.</summary>
    private string VersionOf(string rest, IEnumerable<OpenRoom> rooms)
    {
        string key = string.Join('|', rooms
            .Select(room => string.Create(CultureInfo.InvariantCulture, $"{room.X} {room.Y} {room.Width} {room.Height} {room.Visible}"))
            .Prepend(rest));
        lock (_lock)
        {
            if (key != _pictureKey)
                (_pictureKey, _pictureVersion) = (key, Guid.NewGuid().ToString("N"));
            return _pictureVersion;
        }
    }
}
