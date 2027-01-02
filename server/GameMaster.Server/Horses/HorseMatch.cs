using GameMaster.Server.Table;

namespace GameMaster.Server.Horses;

/// <param name="Id">Of the person.</param>
/// <param name="Corner">Of the board, from 0 to 3 in the order of the turns.</param>
/// <param name="Horses">
/// Where each one is, counted from the first square of this player: -1 in the stable, up to 55 around the board,
/// from 56 to 61 on the ladder, and 62 once home.
/// </param>
public sealed record HorseSeat(string Id, string Name, int Corner, IReadOnlyList<int> Horses);

/// <param name="HitId">The player whose horse goes back to its stable, or null.</param>
public sealed record HorseMove(int Horse, int From, int To, string? HitId, int? HitHorse);

/// <param name="Move">Null when no horse could move, or before the player has chosen one.</param>
public sealed record HorseThrow(string PlayerId, int Face, HorseMove? Move);

/// <summary>A match of "petits chevaux". Nothing in it is secret.</summary>
/// <param name="Quick">The ladder is climbed like the rest, without a given number for each step.</param>
/// <param name="Die">The face thrown, while the player chooses a horse. Null before the throw.</param>
/// <param name="Throws">How many since the start, so that the screens see a new one.</param>
/// <param name="Last">The last throw.</param>
public sealed record HorseMatch(
    IReadOnlyList<HorseSeat> Seats, bool Quick, int Turn, int? Die, int Throws, HorseThrow? Last, string? WinnerId, int Step) : IMatch
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 4;
    public const int MaxHorses = 4;

    private const int Stable = -1;
    private const int Around = 56;
    private const int Foot = Around - 1;
    private const int LadderSteps = 6;
    private const int Home = Around + LadderSteps;
    private const int Corners = 4;

    public HorseSeat Current => Seats[Turn];

    public static HorseMatch Start(IReadOnlyList<(string Id, string Name)> players, int horses, bool quick, int first, int step = 0) => new(
        [.. players.Select((player, rank) => new HorseSeat(
            // Two players face each other.
            player.Id, player.Name, players.Count == 2 ? rank * 2 : rank, [.. Enumerable.Repeat(Stable, horses)]))],
        quick, first, null, 0, null, null, step);

    public HorseMatch Again(int first) => WinnerId is null
        ? throw new CampaignException(Texts.Say($"La partie n'est pas finie."))
        : Start([.. Seats.Select(seat => (seat.Id, seat.Name))], Current.Horses.Count, Quick, first, Step + 1);

    /// <summary>A single possible move is done at once.</summary>
    public HorseMatch Throw(int face)
    {
        if (WinnerId is not null)
            throw new CampaignException(Texts.Say($"La partie est finie."));
        if (face is < 1 or > 6)
            throw new CampaignException(Texts.Say($"Il faut un dé, de 1 à 6."));
        if (Die is not null)
            throw new CampaignException(Texts.Say($"Choisis un cheval."));
        HorseMatch thrown = this with { Die = face, Throws = Throws + 1, Last = new HorseThrow(Current.Id, face, null), Step = Step + 1 };
        HorseMove[] moves = [.. thrown.Moves()];
        return moves.Length switch
        {
            0 => thrown.EndTurn(),
            1 => thrown.Apply(moves[0]),
            _ => thrown,
        };
    }

    public HorseMatch Move(int horse) =>
        Apply(Moves().FirstOrDefault(move => move.Horse == horse) ?? throw new CampaignException(Texts.Say($"Ce cheval ne peut pas avancer.")))
            with { Step = Step + 1 };

    /// <summary>What the player may do with this throw. The horses of a stable are all the same.</summary>
    public IEnumerable<HorseMove> Moves() => Die is not { } die ? [] : Current.Horses
        .Select((from, horse) => (horse, from, to: Target(from, die)))
        .Where(move => move.to is { } to && IsFree(move.from, to))
        .DistinctBy(move => move.from)
        .Select(move =>
        {
            (HorseSeat Seat, int Horse)? hit = At(SquareOf(Current, move.to!.Value));
            return new HorseMove(move.horse, move.from, move.to.Value, hit?.Seat.Id, hit?.Horse);
        });

    private int? Target(int from, int die)
    {
        if (from == Stable)
            return die == 6 ? 0 : null;
        if (from == Home)
            return null;
        if (Quick)
            return from + die <= Home ? from + die : null;
        // One stops at the foot of the ladder, then needs 1, 2, 3… and a 6 again at the top.
        return from < Foot ? from + die <= Foot ? from + die : null
            : die == Math.Min(from - Foot + 1, LadderSteps) ? from + 1
            : null;
    }

    /// <summary>A horse does not jump over another one, and does not stop on one of its own colour.</summary>
    private bool IsFree(int from, int to)
    {
        for (int place = from + 1; place < to; place++)
        {
            if (Current.Horses.Contains(place) || At(SquareOf(Current, place)) is not null)
                return false;
        }
        return to == Home || !Current.Horses.Contains(to);
    }

    /// <summary>The same for everyone, or null out of the way around.</summary>
    private static int? SquareOf(HorseSeat seat, int place) =>
        place is >= 0 and < Around ? (place + seat.Corner * Around / Corners) % Around : null;

    private (HorseSeat Seat, int Horse)? At(int? square) => square is null ? null : Seats
        .Where(seat => seat.Id != Current.Id)
        .SelectMany(seat => seat.Horses.Select((place, horse) => (Seat: seat, Horse: horse, Square: SquareOf(seat, place))))
        .Where(one => one.Square == square)
        .Select(one => ((HorseSeat, int)?)(one.Seat, one.Horse))
        .FirstOrDefault();

    private HorseMatch Apply(HorseMove move)
    {
        HorseMatch moved = this with
        {
            Seats = [.. Seats.Select(seat =>
                seat.Id == Current.Id ? Place(seat, move.Horse, move.To)
                : seat.Id == move.HitId ? Place(seat, move.HitHorse!.Value, Stable)
                : seat)],
            Last = Last! with { Move = move },
        };
        return moved.Current.Horses.All(place => place == Home)
            ? moved with { Die = null, WinnerId = Current.Id }
            : moved.EndTurn();
    }

    /// <summary>A six plays again.</summary>
    private HorseMatch EndTurn() => this with { Turn = Die == 6 ? Turn : (Turn + 1) % Seats.Count, Die = null };

    private static HorseSeat Place(HorseSeat seat, int horse, int place) =>
        seat with { Horses = [.. seat.Horses.Select((one, rank) => rank == horse ? place : one)] };
}
