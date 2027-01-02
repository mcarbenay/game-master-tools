using GameMaster.Server.Tricks;

namespace GameMaster.Server.Tarot;

/// <summary>From the weakest. Each one must go over the one before.</summary>
public enum TarotBid
{
    Pass,

    /// <summary>"Prise", or "petite".</summary>
    Small,
    Guard,

    /// <summary>The dog counts for the taker, who does not see it.</summary>
    GuardWithout,

    /// <summary>The dog counts for the others.</summary>
    GuardAgainst,
}

/// <summary>What the cards are worth, and which ones may be played. Points are counted in halves: 182 in all.</summary>
public static class TarotRules
{
    public const string Trump = "t";
    public const string Excuse = "0t";
    public const string Petit = "1t";
    public const int HighestTrump = 21;

    /// <summary>From the weakest. C is the knight.</summary>
    private static readonly string[] Values = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "C", "Q", "K"];

    public static string[] Pack => [.. Cards.Deck(Values), .. Enumerable.Range(0, HighestTrump + 1).Select(number => number + Trump)];

    public static bool IsTrump(string card) => Cards.SuitOf(card) == Trump;

    /// <summary>The 21, the 1 and the excuse: "bouts".</summary>
    public static bool IsEnd(string card) => card is Excuse or Petit or "21t";

    public static int HalvesOf(string card) => IsEnd(card) ? 9 : Cards.ValueOf(card) switch
    {
        "K" => 9,
        "Q" => 7,
        "C" => 5,
        "J" => 3,
        _ => 1,
    };

    /// <summary>Points that the taker needs, by number of ends won.</summary>
    public static int NeededWith(int ends) => ends switch { 0 => 56, 1 => 51, 2 => 41, _ => 36 };

    public static int TimesOf(TarotBid bid) => bid switch { TarotBid.Small => 1, TarotBid.Guard => 2, TarotBid.GuardWithout => 4, _ => 6 };

    /// <summary>The one that the others must follow. Null as long as there is only the excuse.</summary>
    private static string? LedIn(IReadOnlyList<PlayedCard> trick) =>
        trick.FirstOrDefault(played => played.Card != Excuse) is { } first ? Cards.SuitOf(first.Card) : null;

    /// <summary>Over the others of the trick. The excuse wins nothing.</summary>
    public static int StrengthOf(string card, string? led) =>
        card == Excuse ? -1
        : IsTrump(card) ? 100 + int.Parse(Cards.ValueOf(card))
        : Cards.SuitOf(card) == led ? Array.IndexOf(Values, Cards.ValueOf(card))
        : -1;

    public static PlayedCard WinnerOf(IReadOnlyList<PlayedCard> trick)
    {
        string? led = LedIn(trick);
        return trick.MaxBy(played => StrengthOf(played.Card, led))!;
    }

    /// <param name="closed">A suit that cannot be led now, except with this card: that of the king called, in the first trick.</param>
    public static string[] Playable(IReadOnlyList<string> hand, IReadOnlyList<PlayedCard> trick, string? closed)
    {
        if (LedIn(trick) is not { } led)
        {
            string[] open = [.. hand.Where(card => closed is null || card == closed || Cards.SuitOf(card) != Cards.SuitOf(closed))];
            return trick.Count > 0 || open.Length == 0 ? [.. hand] : open;
        }
        string[] excuse = [.. hand.Where(card => card == Excuse)];
        string[] following = [.. hand.Where(card => Cards.SuitOf(card) == led && card != Excuse)];
        if (led != Trump && following.Length > 0)
            return [.. following, .. excuse];
        string[] trumps = [.. hand.Where(card => IsTrump(card) && card != Excuse)];
        if (trumps.Length == 0)
            return [.. hand];
        int best = trick.Max(played => StrengthOf(played.Card, led));
        string[] higher = [.. trumps.Where(card => StrengthOf(card, led) > best)];
        return [.. higher.Length > 0 ? higher : trumps, .. excuse];
    }

    /// <summary>What may be put aside: no king, no end, and a trump only when nothing else is left.</summary>
    public static string[] Discardable(IReadOnlyList<string> hand, int count)
    {
        string[] plain = [.. hand.Where(card => !IsTrump(card) && Cards.ValueOf(card) != "K")];
        return plain.Length >= count ? plain : [.. plain, .. hand.Where(card => IsTrump(card) && !IsEnd(card))];
    }

    /// <summary>A king. Only who holds the four of them may call a queen, and so on.</summary>
    public static string[] Callable(IReadOnlyList<string> hand) => Values.Reverse()
        .Select(value => Cards.Suits.Select(suit => value + suit).ToArray())
        .First(four => four.Except(hand).Any());

    /// <summary>The handful that this hand may announce: how many trumps, and for how many points.</summary>
    public static (int Count, int Points)? HandfulOf(IReadOnlyList<string> hand, int players)
    {
        int trumps = hand.Count(IsTrump);
        int[] counts = players == 5 ? [8, 10, 13] : [10, 13, 15];
        int size = counts.Count(count => trumps >= count);
        return size == 0 ? null : (counts[size - 1], 10 + size * 10);
    }
}
