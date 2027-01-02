namespace GameMaster.Server.Yams;

/// <param name="Upper">Sum of the six numbers, without the bonus.</param>
public sealed record YamsSheet(
    string Id, string Name, IReadOnlyDictionary<YamsBox, int> Scores, int Upper, int Bonus, int Total);

/// <summary>The match, as every screen shows it: the screens do not know the rules.</summary>
/// <param name="Options">What the dice are worth in each box still empty. Empty before the first throw.</param>
/// <param name="WinnerIds">Once it is finished. Several when they are equal.</param>
public sealed record YamsState(
    IReadOnlyList<YamsSheet> Players, string TurnId, int Throws, int MaxThrows, int Step,
    IReadOnlyList<int> Dice, IReadOnlyList<int> Held, IReadOnlyDictionary<YamsBox, int> Options,
    YamsEntry? Last, IReadOnlyList<string> WinnerIds)
{
    public static YamsState Of(YamsMatch match)
    {
        YamsSheet[] sheets = [.. match.Players.Select(SheetOf)];
        int best = sheets.Max(sheet => sheet.Total);
        return new YamsState(
            sheets, match.Current.Id, match.Throws, YamsMatch.MaxThrows, match.Step, match.Dice, match.Held,
            match.Throws == 0 ? new Dictionary<YamsBox, int>() : Enum.GetValues<YamsBox>()
                .Where(box => !match.Current.Scores.ContainsKey(box))
                .ToDictionary(box => box, box => YamsMatch.PointsOf(box, match.Dice)),
            match.Last,
            match.Finished ? [.. sheets.Where(sheet => sheet.Total == best).Select(sheet => sheet.Id)] : []);
    }

    private static YamsSheet SheetOf(YamsPlayer player)
    {
        int upper = player.Scores.Where(one => one.Key <= YamsBox.Sixes).Sum(one => one.Value);
        int bonus = upper >= YamsMatch.BonusFrom ? YamsMatch.Bonus : 0;
        return new YamsSheet(player.Id, player.Name, player.Scores, upper, bonus, player.Scores.Values.Sum() + bonus);
    }
}
