using GameMaster.Server.Tricks;

namespace GameMaster.Server.Belote;

public enum DeclarationKind
{
    Three,
    Four,
    Five,
    Square,
}

/// <param name="Card">The highest one, or any of a square.</param>
public sealed record Declaration(string PlayerId, DeclarationKind Kind, string Card, int Points);

/// <summary>What the cards are worth, and which ones may be played.</summary>
public static class BeloteRules
{
    /// <summary>From the weakest. Sequences follow this order too.</summary>
    private static readonly string[] Values = ["7", "8", "9", "J", "Q", "K", "10", "A"];
    private static readonly string[] TrumpValues = ["7", "8", "Q", "K", "10", "A", "9", "J"];
    private static readonly string[] InSequence = ["7", "8", "9", "10", "J", "Q", "K", "A"];

    public static string[] Pack => Cards.Deck(Values);

    public static int PointsOf(string card, string trump) => (Cards.ValueOf(card), Cards.SuitOf(card) == trump) switch
    {
        ("J", true) => 20,
        ("9", true) => 14,
        ("A", _) => 11,
        ("10", _) => 10,
        ("K", _) => 4,
        ("Q", _) => 3,
        ("J", false) => 2,
        _ => 0,
    };

    /// <summary>Over the others of the trick. A card of another suit than the one led wins nothing.</summary>
    public static int StrengthOf(string card, string led, string trump)
    {
        string suit = Cards.SuitOf(card);
        return suit == trump ? 100 + Array.IndexOf(TrumpValues, Cards.ValueOf(card))
            : suit == led ? Array.IndexOf(Values, Cards.ValueOf(card))
            : -1;
    }

    public static PlayedCard WinnerOf(IReadOnlyList<PlayedCard> trick, string trump) =>
        trick.MaxBy(played => StrengthOf(played.Card, Cards.SuitOf(trick[0].Card), trump))!;

    /// <param name="partnerWins">Whether the trick belongs to the team of this player so far.</param>
    public static string[] Playable(IReadOnlyList<string> hand, IReadOnlyList<PlayedCard> trick, string trump, bool partnerWins)
    {
        if (trick.Count == 0)
            return [.. hand];
        string led = Cards.SuitOf(trick[0].Card);
        string[] following = [.. hand.Where(card => Cards.SuitOf(card) == led)];
        if (led != trump && following.Length > 0)
            return following;
        string[] trumps = [.. hand.Where(card => Cards.SuitOf(card) == trump)];
        if (trumps.Length == 0 || (led != trump && partnerWins))
            return [.. hand];
        int best = trick.Max(played => StrengthOf(played.Card, led, trump));
        string[] higher = [.. trumps.Where(card => StrengthOf(card, led, trump) > best)];
        return higher.Length > 0 ? higher : trumps;
    }

    /// <summary>The squares and the sequences of a hand. A card counts once.</summary>
    public static Declaration[] DeclarationsOf(string playerId, IReadOnlyList<string> hand)
    {
        List<Declaration> found = [];
        HashSet<string> left = [.. hand];
        foreach ((string value, int points) in new[] { ("J", 200), ("9", 150), ("A", 100), ("10", 100), ("K", 100), ("Q", 100) })
        {
            if (!Cards.Suits.All(suit => left.Contains(value + suit)))
                continue;
            found.Add(new Declaration(playerId, DeclarationKind.Square, value + "s", points));
            left.RemoveWhere(card => Cards.ValueOf(card) == value);
        }
        foreach (string suit in Cards.Suits)
        {
            int length = 0;
            for (int rank = 0; rank <= InSequence.Length; rank++)
            {
                if (rank < InSequence.Length && left.Contains(InSequence[rank] + suit))
                {
                    length++;
                    continue;
                }
                if (length >= 3)
                {
                    (DeclarationKind kind, int points) = length switch
                    {
                        3 => (DeclarationKind.Three, 20),
                        4 => (DeclarationKind.Four, 50),
                        _ => (DeclarationKind.Five, 100),
                    };
                    found.Add(new Declaration(playerId, kind, InSequence[rank - 1] + suit, points));
                }
                length = 0;
            }
        }
        return [.. found];
    }

    /// <summary>A square beats a sequence, then the longest and the highest wins, then the one at trump.</summary>
    public static int RankOf(Declaration declaration, string trump) => declaration.Kind == DeclarationKind.Square
        ? 10_000 + declaration.Points * 10 + Array.IndexOf(Values, Cards.ValueOf(declaration.Card))
        : (int)declaration.Kind * 1000
            + Array.IndexOf(InSequence, Cards.ValueOf(declaration.Card)) * 10
            + (Cards.SuitOf(declaration.Card) == trump ? 1 : 0);
}
