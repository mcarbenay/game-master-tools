namespace ExtraGames;

/// <summary>Everyone plays a card in secret. The highest wins the round, unless someone played the same one.</summary>
/// <param name="Chosen">The card of this round, for those who have played.</param>
/// <param name="Last">The round before, or null.</param>
public sealed record HighestAlone(
    int Cards, int Round, Dictionary<string, int[]> Hands, Dictionary<string, int> Chosen, Dictionary<string, int> Scores, PlayedRound? Last)
{
    public static HighestAlone Start(IReadOnlyList<Player> players, int cards) => new(
        cards,
        1,
        players.ToDictionary(player => player.Id, _ => Enumerable.Range(1, cards).ToArray()),
        [],
        players.ToDictionary(player => player.Id, _ => 0),
        null);

    private bool Finished => Round > Cards;

    /// <param name="move">It names its round: a page that is late must not play the next one.</param>
    public HighestAlone Play(string playerId, Move move, IReadOnlyList<Player> players)
    {
        if (move.Again)
            return Finished ? Start(players, Cards) : throw new Refusal("La partie n'est pas finie.", "The game is not over.");
        if (move.Round != Round || Finished)
            throw new Refusal("Cette manche est finie.", "This round is over.");
        if (!Hands.TryGetValue(playerId, out int[]? hand))
            throw new Refusal("Tu ne joues pas cette partie.", "You are not playing this game.");
        if (!hand.Contains(move.Card))
            throw new Refusal("Tu n'as plus cette carte.", "You no longer have this card.");

        // A player may change their mind until the last one has played.
        Dictionary<string, int> chosen = new(Chosen) { [playerId] = move.Card };
        return chosen.Count < Hands.Count ? this with { Chosen = chosen } : End(chosen);
    }

    public Turn ToTurn() => new(
        this,
        new { Cards, Round = Math.Min(Round, Cards), Scores, Played = Chosen.Keys, Last },
        Hands.ToDictionary(hand => hand.Key, hand => (object)new
        {
            Hand = hand.Value,
            Chosen = Chosen.TryGetValue(hand.Key, out int card) ? card : (int?)null,
        }),
        Finished);

    private HighestAlone End(Dictionary<string, int> chosen)
    {
        string? winner = chosen
            .GroupBy(one => one.Value)
            .Where(same => same.Count() == 1)
            .OrderByDescending(same => same.Key)
            .Select(same => same.Single().Key)
            .FirstOrDefault();
        return this with
        {
            Round = Round + 1,
            Hands = Hands.ToDictionary(hand => hand.Key, hand => hand.Value.Where(card => card != chosen[hand.Key]).ToArray()),
            Chosen = [],
            Scores = Scores.ToDictionary(score => score.Key, score => score.Value + (score.Key == winner ? 1 : 0)),
            Last = new PlayedRound(chosen, winner),
        };
    }
}

/// <param name="Winner">Null when every card was played twice.</param>
public sealed record PlayedRound(Dictionary<string, int> Cards, string? Winner);

public sealed record Move(int Round = 0, int Card = 0, bool Again = false);
