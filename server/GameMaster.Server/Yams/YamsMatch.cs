using GameMaster.Server.Table;

namespace GameMaster.Server.Yams;

/// <summary>The lines of the score sheet, in the order of the sheet.</summary>
public enum YamsBox
{
    Ones,
    Twos,
    Threes,
    Fours,
    Fives,
    Sixes,
    ThreeOfAKind,
    FourOfAKind,
    FullHouse,
    SmallStraight,
    LargeStraight,
    Yams,
    Chance,
}

/// <param name="Id">Of the person.</param>
/// <param name="Scores">Of the boxes already filled.</param>
public sealed record YamsPlayer(string Id, string Name, IReadOnlyDictionary<YamsBox, int> Scores);

/// <summary>The box filled last, for the screens to point at.</summary>
public sealed record YamsEntry(string PlayerId, YamsBox Box, int Points);

/// <summary>A match, as it is kept on the disk. Nothing in it is secret.</summary>
/// <param name="First">Rank of the player who began.</param>
/// <param name="Turn">Rank of the player whose turn it is.</param>
/// <param name="Throws">How many of the three are spent.</param>
/// <param name="Step">Changes with each throw and each box: a command given about an older step comes too late.</param>
/// <param name="Dice">Five faces, or none before the first throw.</param>
/// <param name="Held">Ranks of the dice that the next throw leaves on the table.</param>
public sealed record YamsMatch(
    IReadOnlyList<YamsPlayer> Players, int First, int Turn, int Throws, int Step,
    IReadOnlyList<int> Dice, IReadOnlyList<int> Held, YamsEntry? Last)
{
    public const int MaxPlayers = 8;
    public const int MaxThrows = 3;
    public const int DiceCount = 5;
    public const int BonusFrom = 63;
    public const int Bonus = 35;

    private static readonly YamsBox[] Boxes = Enum.GetValues<YamsBox>();

    /// <summary>Once every box of everyone is filled.</summary>
    public bool Finished => Players.All(player => player.Scores.Count == Boxes.Length);

    public YamsPlayer Current => Players[Turn];

    public static YamsMatch Start(IReadOnlyList<(string Id, string Name)> players, int first) => new(
        [.. players.Select(player => new YamsPlayer(player.Id, player.Name, new Dictionary<YamsBox, int>()))],
        first, first, 0, 0, [], [], null);

    /// <summary>The same players again. Whoever followed the first one begins.</summary>
    public YamsMatch Again() =>
        Start([.. Players.Select(player => (player.Id, player.Name))], (First + 1) % Players.Count) with { Step = Step + 1 };

    /// <param name="face">Throws one die.</param>
    public YamsMatch Throw(Func<int> face)
    {
        RequireTurn();
        if (Throws >= MaxThrows)
            throw new CampaignException(Texts.Say($"Les trois lancers sont faits. Choisis une case."));
        if (Held.Count == DiceCount)
            throw new CampaignException(Texts.Say($"Tous les dés sont gardés. Libères-en un, ou choisis une case."));
        return this with
        {
            Dice = [.. Enumerable.Range(0, DiceCount).Select(rank => Held.Contains(rank) ? Dice[rank] : face())],
            Throws = Throws + 1,
            Step = Step + 1,
        };
    }

    /// <summary>The player has thrown real dice, and tells where they ended.</summary>
    public YamsMatch Type(IReadOnlyList<int> dice)
    {
        RequireTurn();
        if (Throws > 0)
            throw new CampaignException(Texts.Say($"Ce tour a commencé avec les dés de l'application."));
        if (dice.Count != DiceCount || dice.Any(face => face is < 1 or > 6))
            throw new CampaignException(Texts.Say($"Il faut cinq dés, de 1 à 6."));
        return this with { Dice = [.. dice], Held = [], Throws = MaxThrows, Step = Step + 1 };
    }

    public YamsMatch Hold(int rank, bool held)
    {
        if (Throws is 0 or MaxThrows || rank is < 0 or >= DiceCount)
            return this;
        int[] others = [.. Held.Where(one => one != rank)];
        return this with { Held = held ? [.. others, rank] : others };
    }

    /// <summary>Fills a box, maybe with nothing, and the next player has the dice.</summary>
    public YamsMatch Score(YamsBox box)
    {
        RequireTurn();
        if (Throws == 0)
            throw new CampaignException(Texts.Say($"Lance d'abord les dés."));
        if (!Enum.IsDefined(box) || Current.Scores.ContainsKey(box))
            throw new CampaignException(Texts.Say($"Cette case est déjà remplie."));
        int points = PointsOf(box, Dice);
        YamsPlayer filled = Current with { Scores = new Dictionary<YamsBox, int>(Current.Scores) { [box] = points } };
        return this with
        {
            Players = [.. Players.Select(player => player.Id == filled.Id ? filled : player)],
            Turn = (Turn + 1) % Players.Count,
            Throws = 0,
            Step = Step + 1,
            Dice = [],
            Held = [],
            Last = new YamsEntry(filled.Id, box, points),
        };
    }

    public static int PointsOf(YamsBox box, IReadOnlyList<int> dice)
    {
        int[] counts = [.. Enumerable.Range(1, 6).Select(face => dice.Count(die => die == face))];
        int longest = 0;
        for (int face = 0, run = 0; face < counts.Length; face++)
        {
            run = counts[face] > 0 ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }
        return box switch
        {
            <= YamsBox.Sixes => counts[(int)box] * ((int)box + 1),
            YamsBox.ThreeOfAKind => counts.Max() >= 3 ? dice.Sum() : 0,
            YamsBox.FourOfAKind => counts.Max() >= 4 ? dice.Sum() : 0,
            YamsBox.FullHouse => counts.Contains(3) && counts.Contains(2) ? 25 : 0,
            YamsBox.SmallStraight => longest >= 4 ? 30 : 0,
            YamsBox.LargeStraight => longest >= 5 ? 40 : 0,
            YamsBox.Yams => counts.Max() == DiceCount ? 50 : 0,
            _ => dice.Sum(),
        };
    }

    private void RequireTurn()
    {
        if (Finished)
            throw new CampaignException(Texts.Say($"La partie est finie."));
    }
}
