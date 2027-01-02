namespace GameMaster.Server.Horses;

/// <summary>The match, for every screen.</summary>
/// <param name="Moves">What the player may choose, or none.</param>
public sealed record HorseState(
    IReadOnlyList<HorseSeat> Seats, string TurnId, int? Die, IReadOnlyList<HorseMove> Moves, int Throws, HorseThrow? Last, string? WinnerId, int Step)
{
    public static HorseState Of(HorseMatch match) => new(
        match.Seats, match.Current.Id, match.Die, [.. match.Moves()], match.Throws, match.Last, match.WinnerId, match.Step);
}
