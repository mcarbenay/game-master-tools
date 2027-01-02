using GameMaster.Server.Table;
using GameMaster.Server.Tricks;

namespace GameMaster.Server.Belote;

public enum BelotePhase
{
    Bidding,
    Playing,

    /// <summary>Scores are written, or everyone has passed.</summary>
    Over,
}

public enum BeloteOutcome
{
    Made,

    /// <summary>The takers did not get more than the others, who win everything.</summary>
    Inside,

    /// <summary>As many points on each side: those of the takers wait for the next deal.</summary>
    Tied,
}

/// <param name="Id">Of the person.</param>
public sealed record BeloteSeat(string Id, string Name, IReadOnlyList<string> Cards);

/// <param name="Points">What each team has made, its announcements included.</param>
/// <param name="Gained">What each team writes.</param>
/// <param name="Capot">The team that won every trick, or null.</param>
public sealed record BeloteResult(BeloteOutcome Outcome, IReadOnlyList<int> Points, IReadOnlyList<int> Gained, int? Capot);

/// <summary>
/// A match of belote, as it is kept on the disk: what the screens receive is <see cref="BeloteState"/>.
/// The seats of even rank are a team, the others are the other one.
/// </summary>
/// <param name="Announces">Whether the sequences and the squares count.</param>
/// <param name="Passes">In this deal. From the fourth on, this is the second round.</param>
/// <param name="TurnUp">The card shown to everyone.</param>
/// <param name="Rest">The cards dealt once someone takes.</param>
/// <param name="Taker">Rank of the seat.</param>
/// <param name="LastTrick">The one before this one, whole.</param>
/// <param name="Points">Of the cards alone, for each team.</param>
/// <param name="Royal">Rank of the seat that was dealt the king and the queen of trumps.</param>
/// <param name="RoyalSaid">How many of these two are on the table.</param>
/// <param name="Declarations">Those that count: the best one, and the others of its team.</param>
/// <param name="Held">Points waiting since a tied deal.</param>
/// <param name="Result">Null until the deal is over, or when everyone has passed.</param>
public sealed record BeloteMatch(
    IReadOnlyList<BeloteSeat> Seats, bool Announces, int Target, int Deal, int Dealer, BelotePhase Phase, int? Turn, int Passes,
    string TurnUp, IReadOnlyList<string> Rest, int? Taker, string? Trump, IReadOnlyList<PlayedCard> Trick, IReadOnlyList<PlayedCard> LastTrick,
    string? LastWinnerId, IReadOnlyList<int> Points, IReadOnlyList<int> Tricks, int? Royal, int RoyalSaid,
    IReadOnlyList<Declaration> Declarations, int Held, IReadOnlyList<int> Scores, BeloteResult? Result, int Step) : ITrickMatch<BeloteMatch>
{
    public const int PlayerCount = 4;
    public static readonly int[] Targets = [500, 1000, 1500, 2000];

    private const int TrickCount = 8;
    private const int LastTrickPoints = 10;
    private const int CapotPoints = 100;
    private const int RoyalPoints = 20;
    private const int AllPoints = 162;

    public static string[] Pack => BeloteRules.Pack;

    public IReadOnlyList<(string Id, string Name)> Players => [.. Seats.Select(seat => (seat.Id, seat.Name))];

    public (string Id, string Name)? Current => Turn is { } turn ? (Seats[turn].Id, Seats[turn].Name) : null;

    /// <summary>The team that has won the match.</summary>
    public int? Winners => Phase == BelotePhase.Over && Scores.Max() >= Target && Scores[0] != Scores[1]
        ? Scores[0] > Scores[1] ? 0 : 1
        : null;

    public static int TeamOf(int seat) => seat % 2;

    /// <param name="deck">Already shuffled. The first cards come first.</param>
    public static BeloteMatch Start(
        IReadOnlyList<(string Id, string Name)> players, bool announces, int target, int dealer, IReadOnlyList<string> deck, int step = 0) =>
        new BeloteMatch(
            [.. players.Select(player => new BeloteSeat(player.Id, player.Name, []))], announces, target, 0, dealer, BelotePhase.Over, null, 0,
            "", [], null, null, [], [], null, [0, 0], [0, 0], null, 0, [], 0, [0, 0], null, step).DealCards(dealer, deck);

    public BeloteMatch Next(IReadOnlyList<string> deck)
    {
        if (Phase != BelotePhase.Over)
            throw new CampaignException(Texts.Say($"La donne n'est pas finie."));
        int dealer = (Dealer + 1) % PlayerCount;
        return Winners is null ? DealCards(dealer, deck) : Start(Players, Announces, Target, dealer, deck, Step + 1);
    }

    public BeloteMatch Pass()
    {
        int turn = RequireTurn(BelotePhase.Bidding);
        BeloteMatch passed = this with { Passes = Passes + 1, Turn = (turn + 1) % PlayerCount, Step = Step + 1 };
        return passed.Passes < 2 * PlayerCount ? passed : passed with { Phase = BelotePhase.Over, Turn = null };
    }

    /// <param name="trump">In the first round, only the suit of the card turned up. In the second one, only another.</param>
    public BeloteMatch Take(string trump)
    {
        int taker = RequireTurn(BelotePhase.Bidding);
        if (!Cards.Suits.Contains(trump) || Passes < PlayerCount != (trump == Cards.SuitOf(TurnUp)))
            throw new CampaignException(Texts.Say($"Cette couleur n'est pas possible."));
        List<string> rest = [.. Rest];
        BeloteSeat[] seats = [.. Seats];
        foreach (int rank in AfterDealer())
        {
            int count = rank == taker ? 2 : 3;
            seats[rank] = seats[rank] with { Cards = [.. seats[rank].Cards, .. rest.Take(count), .. rank == taker ? new[] { TurnUp } : []] };
            rest.RemoveRange(0, count);
        }
        int royal = Array.FindIndex(seats, seat => seat.Cards.Contains("K" + trump) && seat.Cards.Contains("Q" + trump));
        return this with
        {
            Phase = BelotePhase.Playing, Taker = taker, Trump = trump, Seats = seats, Rest = [], Royal = royal < 0 ? null : royal,
            Declarations = Announces ? BestDeclarations(seats, trump) : [], Turn = (Dealer + 1) % PlayerCount, Step = Step + 1,
        };
    }

    public BeloteMatch Play(string card)
    {
        int turn = RequireTurn(BelotePhase.Playing);
        if (!Playable().Contains(card))
            throw new CampaignException(Texts.Say($"Cette carte n'est pas possible."));
        BeloteMatch played = this with
        {
            Seats = [.. Seats.Select((seat, rank) => rank == turn ? seat with { Cards = [.. seat.Cards.Where(one => one != card)] } : seat)],
            Trick = [.. Trick, new PlayedCard(Seats[turn].Id, card)],
            RoyalSaid = turn == Royal && (card == "K" + Trump || card == "Q" + Trump) ? RoyalSaid + 1 : RoyalSaid,
            Turn = (turn + 1) % PlayerCount,
            Step = Step + 1,
        };
        return played.Trick.Count < PlayerCount ? played : played.Gather();
    }

    public BeloteMatch PlayAlone() => Phase == BelotePhase.Bidding
        ? Pass()
        : Play(Playable().OrderBy(card => BeloteRules.PointsOf(card, Trump!)).ThenBy(card => BeloteRules.StrengthOf(card, "", Trump!)).FirstOrDefault()
            ?? throw new CampaignException(Texts.Say($"La donne est finie.")));

    public OwnHand? HandOf(string playerId) => Seats.FirstOrDefault(seat => seat.Id == playerId) is { Cards.Count: > 0 } seat
        ? new OwnHand(Step, seat.Cards, Phase == BelotePhase.Playing && Current?.Id == playerId ? Playable() : [])
        : null;

    private string[] Playable() => Turn is not { } turn ? [] : BeloteRules.Playable(
        Seats[turn].Cards, Trick, Trump!,
        Trick.Count > 0 && TeamOf(RankOf(BeloteRules.WinnerOf(Trick, Trump!).PlayerId)) == TeamOf(turn));

    private BeloteMatch DealCards(int dealer, IReadOnlyList<string> deck)
    {
        BeloteMatch dealt = this with { Dealer = dealer };
        int[] order = [.. dealt.AfterDealer()];
        return dealt with
        {
            // Three cards each, then two.
            Seats = [.. Seats.Select((seat, rank) =>
            {
                int place = Array.IndexOf(order, rank);
                return seat with { Cards = [.. deck.Skip(place * 3).Take(3), .. deck.Skip(PlayerCount * 3 + place * 2).Take(2)] };
            })],
            TurnUp = deck[PlayerCount * 5],
            Rest = [.. deck.Skip(PlayerCount * 5 + 1)],
            Deal = Deal + 1, Phase = BelotePhase.Bidding, Turn = order[0], Passes = 0, Taker = null, Trump = null, Trick = [], LastTrick = [],
            LastWinnerId = null, Points = [0, 0], Tricks = [0, 0], Royal = null, RoyalSaid = 0, Declarations = [], Result = null, Step = Step + 1,
        };
    }

    private BeloteMatch Gather()
    {
        string winnerId = BeloteRules.WinnerOf(Trick, Trump!).PlayerId;
        int winner = RankOf(winnerId);
        int points = Trick.Sum(played => BeloteRules.PointsOf(played.Card, Trump!));
        BeloteMatch gathered = this with
        {
            LastTrick = Trick, Trick = [], LastWinnerId = winnerId, Turn = winner,
            Points = Add(Points, TeamOf(winner), points),
            Tricks = Add(Tricks, TeamOf(winner), 1),
        };
        return gathered.Tricks.Sum() < TrickCount ? gathered : gathered.Count(TeamOf(winner));
    }

    private BeloteMatch Count(int lastWinners)
    {
        int? capot = Tricks[0] == TrickCount ? 0 : Tricks[1] == TrickCount ? 1 : null;
        IReadOnlyList<int> cards = Add(Points, lastWinners, capot is null ? LastTrickPoints : CapotPoints);
        int[] royal = [.. Enumerable.Range(0, 2).Select(team => Royal is { } seat && TeamOf(seat) == team ? RoyalPoints : 0)];
        int[] declared = [.. Enumerable.Range(0, 2).Select(team => Declarations.Where(one => TeamOf(RankOf(one.PlayerId)) == team).Sum(one => one.Points))];
        int[] made = [.. Enumerable.Range(0, 2).Select(team => cards[team] + royal[team] + declared[team])];

        int takers = TeamOf(Taker!.Value), others = 1 - takers;
        // Without a single trick, nothing saves the takers, not even their announcements.
        BeloteOutcome outcome = capot == others || made[takers] < made[others] ? BeloteOutcome.Inside
            : made[takers] == made[others] ? BeloteOutcome.Tied
            : BeloteOutcome.Made;
        int[] gained = [.. made];
        int held = 0;
        switch (outcome)
        {
            case BeloteOutcome.Made:
                gained[takers] += Held;
                break;
            case BeloteOutcome.Tied:
                gained[takers] = 0;
                held = Held + made[takers];
                break;
            case BeloteOutcome.Inside:
                // The king and the queen of trumps are never lost.
                gained[takers] = royal[takers];
                gained[others] = (capot is null ? AllPoints : AllPoints - LastTrickPoints + CapotPoints) + declared.Sum() + royal[others] + Held;
                break;
        }
        return this with
        {
            Phase = BelotePhase.Over, Turn = null, Held = held,
            Scores = [Scores[0] + gained[0], Scores[1] + gained[1]],
            Result = new BeloteResult(outcome, made, gained, capot),
        };
    }

    /// <summary>Equal ones go to the first to speak.</summary>
    private Declaration[] BestDeclarations(BeloteSeat[] seats, string trump)
    {
        Declaration[] all = [.. AfterDealer().SelectMany(rank => BeloteRules.DeclarationsOf(seats[rank].Id, seats[rank].Cards))];
        if (all.MaxBy(one => BeloteRules.RankOf(one, trump)) is not { } best)
            return [];
        int team = TeamOf(RankOf(best.PlayerId));
        return [.. all.Where(one => TeamOf(RankOf(one.PlayerId)) == team)];
    }

    private IEnumerable<int> AfterDealer() => Enumerable.Range(1, PlayerCount).Select(place => (Dealer + place) % PlayerCount);

    private int RankOf(string playerId) => Enumerable.Range(0, Seats.Count).First(rank => Seats[rank].Id == playerId);

    private static int[] Add(IReadOnlyList<int> counts, int team, int more) => [.. counts.Select((count, one) => one == team ? count + more : count)];

    private int RequireTurn(BelotePhase phase) => Phase == phase && Turn is { } turn
        ? turn
        : throw new CampaignException(Texts.Say($"Ce n'est pas le moment."));
}
