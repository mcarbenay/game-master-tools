namespace GameMaster.Server.Poker;

/// <summary>From the weakest to the strongest. A royal flush is the best of the straight flushes.</summary>
public enum PokerRank
{
    HighCard,
    Pair,
    TwoPairs,
    ThreeOfAKind,
    Straight,
    Flush,
    FullHouse,
    FourOfAKind,
    StraightFlush,
}

/// <summary>The best five cards out of those that a player may use.</summary>
/// <param name="Strength">Equal for two hands that share the pot.</param>
public sealed record PokerHand(PokerRank Rank, IReadOnlyList<string> Cards, int Strength)
{
    /// <summary>From 2 to the ace. A card is its value, then its suit: "Ts" is the ten of spades.</summary>
    private const string Values = "23456789TJQKA";

    private const string Suits = "shdc";

    public static string[] Deck => [.. Suits.SelectMany(suit => Values.Select(value => $"{value}{suit}"))];

    /// <param name="cards">Five to seven of them.</param>
    public static PokerHand Best(IReadOnlyList<string> cards) => Fives(cards).Select(Read).MaxBy(hand => hand.Strength)!;

    private static IEnumerable<string[]> Fives(IReadOnlyList<string> cards) =>
        from set in Enumerable.Range(0, 1 << cards.Count)
        where int.PopCount(set) == 5
        select cards.Where((_, rank) => (set & (1 << rank)) != 0).ToArray();

    private static PokerHand Read(string[] cards)
    {
        // Those that go together first, then the highest.
        (int Value, int Count)[] groups = [.. cards
            .GroupBy(card => Values.IndexOf(card[0]))
            .Select(group => (group.Key, group.Count()))
            .OrderByDescending(group => group.Item2)
            .ThenByDescending(group => group.Key)];
        int[] values = [.. groups.Select(group => group.Value)];
        bool flush = cards.All(card => card[1] == cards[0][1]);
        bool wheel = values is [12, 3, 2, 1, 0]; // The ace may come before the two.
        bool straight = wheel || (groups.Length == 5 && values[0] - values[4] == 4);
        if (wheel)
            values = [3, 2, 1, 0, -1];

        PokerRank rank = (groups[0].Count, groups.Length) switch
        {
            _ when straight && flush => PokerRank.StraightFlush,
            (4, _) => PokerRank.FourOfAKind,
            (3, 2) => PokerRank.FullHouse,
            _ when flush => PokerRank.Flush,
            _ when straight => PokerRank.Straight,
            (3, _) => PokerRank.ThreeOfAKind,
            (2, 3) => PokerRank.TwoPairs,
            (2, _) => PokerRank.Pair,
            _ => PokerRank.HighCard,
        };
        int strength = (int)rank;
        for (int place = 0; place < 5; place++)
            strength = strength * 14 + (place < values.Length ? values[place] + 1 : 0);
        return new PokerHand(rank, cards, strength);
    }
}
