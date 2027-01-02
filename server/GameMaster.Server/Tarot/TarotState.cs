using GameMaster.Server.Tricks;

namespace GameMaster.Server.Tarot;

/// <param name="Cards">How many are left.</param>
/// <param name="Handful">The trumps shown to everyone, or none.</param>
public sealed record TarotSeatState(string Id, string Name, int Score, int Cards, TarotBid? Bid, int Tricks, IReadOnlyList<string> Handful);

/// <summary>The match, as any screen of the house may know it: no hidden card, and no partner before the cards tell.</summary>
/// <param name="Deals">How many of them make a match, or 0 to go on for ever.</param>
/// <param name="Dog">Empty unless everyone may see it now.</param>
/// <param name="DogSize">How many cards the taker puts aside.</param>
/// <param name="AsideTrumps">The trumps that the taker had to put aside, which are shown.</param>
/// <param name="LonePetit">The deal is cancelled: someone had the 1 as only trump.</param>
/// <param name="Result">Null until the deal is over, or when it is cancelled.</param>
public sealed record TarotState(
    IReadOnlyList<TarotSeatState> Seats, int Deals, int Scored, int Deal, string DealerId, TarotPhase Phase, string? TurnId, string? TakerId,
    TarotBid Bid, string? Called, string? PartnerId, IReadOnlyList<string> Dog, int DogSize, IReadOnlyList<string> AsideTrumps, bool Slam,
    IReadOnlyList<PlayedCard> Trick, IReadOnlyList<PlayedCard> LastTrick, string? LastWinnerId, bool LonePetit, TarotResult? Result, bool Finished,
    int Step)
{
    public static TarotState Of(TarotMatch match) => new(
        [.. match.Seats.Select(seat => new TarotSeatState(seat.Id, seat.Name, seat.Score, seat.Cards.Count, seat.Bid, seat.Tricks, seat.Handful))],
        match.Deals, match.Scored, match.Deal, match.Seats[match.Dealer].Id, match.Phase, match.Current?.Id,
        match.Taker is { } taker ? match.Seats[taker].Id : null, match.Bid, match.Called, PartnerOf(match),
        match.Phase == TarotPhase.Over || (match.Phase == TarotPhase.Discarding && match.DogShown) ? match.Dog : [], match.DogSize,
        [.. match.Aside.Where(TarotRules.IsTrump)], match.Slam,
        match.Trick, match.LastTrick, match.LastWinnerId, match.LonePetit, match.Result, match.Finished, match.Step);

    private static string? PartnerOf(TarotMatch match) =>
        match.Partner is { } partner && (match.Phase == TarotPhase.Over || !match.Seats[partner].Cards.Contains(match.Called!))
            ? match.Seats[partner].Id
            : null;
}
