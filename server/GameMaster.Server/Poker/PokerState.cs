namespace GameMaster.Server.Poker;

/// <param name="Cards">Null unless everyone may see them.</param>
/// <param name="Playing">Was dealt cards in this hand, and has not folded.</param>
public sealed record PokerSeatState(
    string Id, string Name, int Stack, int Bet, bool Playing, bool Folded, bool AllIn, IReadOnlyList<string>? Cards);

/// <summary>The match, as any screen of the house may know it: no hidden card, and no card still to come.</summary>
/// <param name="Pot">Bets of this round included.</param>
/// <param name="ToCall">The rest is about the player whose turn it is.</param>
/// <param name="WinnerId">Of the whole match, once it is finished.</param>
public sealed record PokerState(
    IReadOnlyList<PokerSeatState> Seats, string DealerId, string? TurnId, int Hand, int BigBlind, int DoubleEvery, int Pot,
    int ToCall, bool CanRaise, int MinRaiseTo, int MaxRaiseTo,
    IReadOnlyList<string> Board, IReadOnlyList<PokerWin> Wins, string? WinnerId, int Step)
{
    public static PokerState Of(PokerMatch match) => new(
        [.. match.Seats.Select(seat => new PokerSeatState(
            seat.Id, seat.Name, seat.Stack, seat.Bet, seat.Alive, seat.Folded, seat.Alive && seat.Stack == 0, seat.Shown ? seat.Cards : null))],
        match.Seats[match.Dealer].Id, match.Current?.Id, match.Hand, match.BigBlind, match.DoubleEvery, match.Pot,
        match.ToCall, match.CanRaise, match.MinRaiseTo, match.MaxRaiseTo,
        match.Board, match.Wins, match.Finished ? match.Seats.Single(seat => seat.Stack > 0).Id : null, match.Step);
}

/// <summary>For the player who holds them, and nobody else.</summary>
/// <param name="Hand">Number of the hand, so that a screen never mixes two of them.</param>
/// <param name="Rank">What they make with the board, from the flop on.</param>
public sealed record OwnCards(int Hand, IReadOnlyList<string> Cards, PokerRank? Rank);
