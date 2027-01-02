using GameMaster.Server.Table;

namespace GameMaster.Server.Tricks;

/// <summary>
/// The cards of the trick-taking games: a value, then a suit among s, h, d and c. "10s" is the ten of spades.
/// The trumps of the tarot end with t, from "1t" to "21t", and its excuse is "0t".
/// </summary>
public static class Cards
{
    public static readonly string[] Suits = ["s", "h", "d", "c"];

    public static string SuitOf(string card) => card[^1..];

    public static string ValueOf(string card) => card[..^1];

    public static string[] Deck(IReadOnlyList<string> values) => [.. Suits.SelectMany(suit => values.Select(value => value + suit))];
}

public sealed record PlayedCard(string PlayerId, string Card);

/// <summary>For the player who holds it, and nobody else.</summary>
/// <param name="Step">Of the match, so that a screen never mixes two moments of it.</param>
/// <param name="Playable">What the rules allow now, or what may be put aside at the tarot. Empty when it is someone else's turn.</param>
/// <param name="Handful">At the tarot, the points of the handful that may be announced with this card, or 0.</param>
public sealed record OwnHand(int Step, IReadOnlyList<string> Cards, IReadOnlyList<string> Playable, int Handful = 0);

/// <summary>What the games of tricks have in common, as they are kept on the disk. It holds the cards of everyone.</summary>
public interface ITrickMatch<TSelf> : IMatch
{
    /// <summary>In the order of the turns.</summary>
    IReadOnlyList<(string Id, string Name)> Players { get; }

    /// <summary>Null between two deals.</summary>
    (string Id, string Name)? Current { get; }

    /// <summary>A whole pack, not shuffled.</summary>
    static abstract string[] Pack { get; }

    OwnHand? HandOf(string playerId);

    /// <summary>The next deal, or a new match when this one is finished.</summary>
    TSelf Next(IReadOnlyList<string> deck);

    /// <summary>The most modest thing that the player may do.</summary>
    TSelf PlayAlone();
}
