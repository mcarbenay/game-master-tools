using GameMaster.Server.Tricks;

namespace GameMaster.Server.Belote;

/// <param name="Cards">How many are left.</param>
public sealed record BeloteSeatState(string Id, string Name, int Cards);

/// <summary>The match, as any screen of the house may know it: no hidden card.</summary>
/// <param name="Seats">In the order of the turns. The first and the third are the first team.</param>
/// <param name="Round">1 for the suit of the card turned up, then 2.</param>
/// <param name="TurnUp">Null once someone has taken.</param>
/// <param name="Tricks">Won by each team.</param>
/// <param name="RoyalId">Who has played the king or the queen of trumps, holding both. Null before.</param>
/// <param name="RoyalSaid">1 for "belote", 2 for "rebelote".</param>
/// <param name="Declarations">Empty before the end of the first trick.</param>
/// <param name="Result">Null until the deal is over, or when everyone has passed.</param>
/// <param name="Winners">The team that has won the match, or null.</param>
public sealed record BeloteState(
    IReadOnlyList<BeloteSeatState> Seats, int Target, int Deal, string DealerId, BelotePhase Phase, string? TurnId, int Round, string? TurnUp,
    string? TakerId, string? Trump, IReadOnlyList<PlayedCard> Trick, IReadOnlyList<PlayedCard> LastTrick, string? LastWinnerId,
    IReadOnlyList<int> Tricks, string? RoyalId, int RoyalSaid, IReadOnlyList<Declaration> Declarations, int Held, IReadOnlyList<int> Scores,
    BeloteResult? Result, int? Winners, int Step)
{
    public static BeloteState Of(BeloteMatch match) => new(
        [.. match.Seats.Select(seat => new BeloteSeatState(seat.Id, seat.Name, seat.Cards.Count))],
        match.Target, match.Deal, match.Seats[match.Dealer].Id, match.Phase, match.Current?.Id,
        match.Passes < BeloteMatch.PlayerCount ? 1 : 2, match.Taker is null ? match.TurnUp : null,
        match.Taker is { } taker ? match.Seats[taker].Id : null, match.Trump, match.Trick, match.LastTrick, match.LastWinnerId, match.Tricks,
        match is { RoyalSaid: > 0, Royal: { } royal } ? match.Seats[royal].Id : null, match.RoyalSaid,
        match.Tricks.Sum() > 0 ? match.Declarations : [], match.Held, match.Scores, match.Result, match.Winners, match.Step);
}
