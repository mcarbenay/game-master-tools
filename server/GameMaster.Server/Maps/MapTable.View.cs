using GameMaster.Server.Table;

namespace GameMaster.Server.Maps;

/// <summary>What the players see of a map: revealed by hand, and framed on the common screen.</summary>
public sealed partial class MapTable
{
    private const string ShadeAddress = TableEndpoints.Path + "/map/shade";
    private const int MaxPoints = 2000;
    private const int MaxUndo = 30;

    /// <summary>What was painted before each stroke, the last one at the end, for one map at a time.</summary>
    private readonly List<string?> _strokes = [];
    private string? _strokesOf;

    private string? _coverText;
    private MapCover? _cover;

    /// <summary>Paints over the rooms.</summary>
    /// <param name="points">From 0 to 1 across the map: x, y, x, y…</param>
    /// <param name="thickness">Of the brush, in cells. 0 fills the shape that the points surround.</param>
    public void Paint(string mapId, IReadOnlyList<double> points, double thickness, bool visible)
    {
        bool drawn = points.Count % 2 == 0 && points.Count >= (thickness > 0 ? 2 : 6) && points.Count <= 2 * MaxPoints;
        if (!drawn || !double.IsFinite(thickness) || points.Any(point => point is not (>= -1 and <= 2)))
            throw new CampaignException(Texts.Say($"Ce tracé n'est pas valable."));
        (_, CampaignContent.Map map) = Require(mapId);
        Cover(mapId, cover => cover.Paint(points, Math.Clamp(thickness, 0, map.Columns) / map.Columns, visible));
    }

    /// <summary>The whole map, whatever its rooms.</summary>
    public void PaintAll(string mapId, bool visible) => Cover(mapId, cover => cover.Everywhere(visible));

    public void UndoPaint(string mapId)
    {
        (CampaignContent content, _) = Require(mapId);
        string? before;
        lock (_lock)
        {
            if (!HasStrokes(mapId))
                return;
            before = _strokes[^1];
            _strokes.RemoveAt(_strokes.Count - 1);
        }
        Update(content, run => MapOf(run, mapId).Cover = before);
        Changed?.Invoke();
    }

    /// <summary>Fills the common screen with a part of the map.</summary>
    /// <param name="area">Null for all of it.</param>
    public void Frame(string mapId, MapArea? area)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        if (area is { } wanted)
        {
            if (!double.IsFinite(wanted.X + wanted.Y + wanted.Width + wanted.Height))
                return;
            // At least two cells wide: closer, nobody would know where they are.
            double width = Math.Clamp(wanted.Width, Math.Min(1, 2.0 / map.Columns), 1);
            double height = Math.Clamp(wanted.Height, Math.Min(1, 2.0 / map.Rows), 1);
            area = new MapArea(Math.Clamp(wanted.X, 0, 1 - width), Math.Clamp(wanted.Y, 0, 1 - height), width, height);
        }
        Update(content, run => MapOf(run, mapId).View = area);
        Changed?.Invoke();
    }

    /// <summary>For the game master: a PNG file that darkens what the players miss, or null.</summary>
    public byte[]? DrawShade() =>
        table.Playing is { } content && OpenMap(content) is { Shade: not null } map ? MapPicture.Shade(Reveal(content, map)) : null;

    private (int Width, int Height, byte[] Dots) Reveal(CampaignContent content, OpenMap map)
    {
        MapCover cover = CoverOf(ProgressOf(content, map.Id).Cover) ?? MapCover.For(map.Columns, map.Rows);
        bool covered = MapsOf(content).First(one => one.Id == map.Id).Covered;
        return (cover.Width, cover.Height, cover.Seen(map.Rooms, elsewhere: map.Rooms.Count == 0 && !covered));
    }

    private void Cover(string mapId, Func<MapCover, MapCover> change)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        Update(content, run =>
        {
            MapProgress progress = MapOf(run, mapId);
            string? before = progress.Cover;
            progress.Cover = change(CoverOf(before) ?? MapCover.For(map.Columns, map.Rows)).Write();
            lock (_lock)
            {
                if (_strokesOf != StrokesKey(mapId))
                    _strokes.Clear();
                _strokesOf = StrokesKey(mapId);
                _strokes.Add(before);
                if (_strokes.Count > MaxUndo)
                    _strokes.RemoveAt(0);
            }
        });
        Changed?.Invoke();
    }

    private string StrokesKey(string mapId) => $"{TeamId} {mapId}";

    private bool HasStrokes(string mapId)
    {
        lock (_lock)
            return _strokes.Count > 0 && _strokesOf == StrokesKey(mapId);
    }

    private void ForgetStrokes()
    {
        lock (_lock)
            _strokes.Clear();
    }

    /// <summary>Unpacked once: every change of the map reads it.</summary>
    private MapCover? CoverOf(string? text)
    {
        lock (_lock)
        {
            if (text != _coverText)
                (_coverText, _cover) = (text, MapCover.Read(text));
            return _cover;
        }
    }
}
