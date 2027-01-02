namespace GameMaster.Server.Maps;

/// <summary>The cells that an item takes, row by row. Same writing as in the workshop.</summary>
public static class ItemShape
{
    private const char Taken = '#';
    private const int MaxSide = 50;

    public static bool IsValid(IReadOnlyList<string> shape) =>
        shape.Count is > 0 and <= MaxSide && shape[0].Length is > 0 and <= MaxSide && shape.All(row => row.Length == shape[0].Length);

    /// <param name="turns">Quarters of a turn, clockwise.</param>
    public static IReadOnlyList<string> Turn(IReadOnlyList<string> shape, int turns)
    {
        for (int turn = 0; turn < (turns % 4 + 4) % 4; turn++)
        {
            IReadOnlyList<string> before = shape;
            shape = [.. Enumerable.Range(0, before[0].Length).Select(column => string.Concat(before.Reverse().Select(row => row[column])))];
        }
        return shape;
    }

    /// <summary>The cells taken on the map, for a shape whose corner is in that cell.</summary>
    public static IEnumerable<(int Column, int Row)> Cells(IReadOnlyList<string> shape, int column, int row) =>
        from y in Enumerable.Range(0, shape.Count)
        from x in Enumerable.Range(0, shape[0].Length)
        where shape[y][x] == Taken
        select (column + x, row + y);
}
