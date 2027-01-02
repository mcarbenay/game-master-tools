using GameMaster.Server.Table;
using GameMaster.Server.Tricks;

namespace GameMaster.Server.Tarot;

public enum TarotPhase
{
    Bidding,

    /// <summary>With five players, the taker calls a king.</summary>
    Calling,

    /// <summary>The taker puts cards aside, or only says whether they try the slam.</summary>
    Discarding,
    Playing,

    /// <summary>Scores are written, or the deal is cancelled.</summary>
    Over,
}

/// <param name="Id">Of the person.</param>
/// <param name="Bid">Null before they speak.</param>
/// <param name="Won">The cards of the tricks won.</param>
/// <param name="Handful">The trumps shown to everyone, or none.</param>
public sealed record TarotSeat(
    string Id, string Name, int Score, IReadOnlyList<string> Cards, TarotBid? Bid, IReadOnlyList<string> Won, int Tricks, IReadOnlyList<string> Handful);

/// <summary>Where the excuse was played. It nearly always goes back to who played it.</summary>
public sealed record PlayedExcuse(int By, int Winner, bool InLastTrick);

/// <param name="Halves">Half points of the taker's side.</param>
/// <param name="Margin">Points over or under what was needed.</param>
/// <param name="Contract">What the contract is worth to each defender, before the rest. Negative when it is lost, like the others.</param>
/// <param name="Petit">For the 1 of trumps in the last trick, or 0.</param>
/// <param name="Value">All of it together.</param>
/// <param name="PartnerId">Null when the taker was alone.</param>
/// <param name="Gained">By each seat.</param>
public sealed record TarotResult(
    bool Made, int Halves, int Ends, int Needed, int Margin, int Contract, int Petit, int Handful, int Slam, int Value, string? PartnerId,
    IReadOnlyList<int> Gained);

/// <summary>A match of French tarot, as it is kept on the disk: what the screens receive is <see cref="TarotState"/>.</summary>
/// <param name="Deals">How many of them make a match, or 0 to go on for ever.</param>
/// <param name="Scored">How many have been played to their end.</param>
/// <param name="Dog">The cards set apart by the dealer.</param>
/// <param name="Called">The card called by the taker, with five players.</param>
/// <param name="Partner">Rank of the seat that was dealt it. Secret until the card is played.</param>
/// <param name="Aside">What the taker has put aside.</param>
/// <param name="Slam">Announced by the taker.</param>
/// <param name="LastPetit">Rank of the seat that won the 1 of trumps at the end.</param>
/// <param name="LonePetit">The deal is cancelled: someone had the 1 as only trump.</param>
public sealed record TarotMatch(
    IReadOnlyList<TarotSeat> Seats, int Deals, int Scored, int Deal, int Dealer, TarotPhase Phase, int? Turn, IReadOnlyList<string> Dog,
    int? Taker, string? Called, int? Partner, IReadOnlyList<string> Aside, bool Slam, IReadOnlyList<PlayedCard> Trick,
    IReadOnlyList<PlayedCard> LastTrick, string? LastWinnerId, PlayedExcuse? Excuse, int? LastPetit, bool LonePetit, TarotResult? Result, int Step)
    : ITrickMatch<TarotMatch>
{
    public const int MinPlayers = 4;
    public const int MaxPlayers = 5;
    public const int MaxRounds = 5;

    private const int ContractPoints = 25;
    private const int PetitPoints = 10;
    private const int SlamPoints = 200;

    public static string[] Pack => TarotRules.Pack;

    public IReadOnlyList<(string Id, string Name)> Players => [.. Seats.Select(seat => (seat.Id, seat.Name))];

    public (string Id, string Name)? Current => Turn is { } turn ? (Seats[turn].Id, Seats[turn].Name) : null;

    public bool Finished => Phase == TarotPhase.Over && Deals > 0 && Scored >= Deals;

    public TarotBid Bid => Taker is { } taker ? Seats[taker].Bid!.Value : TarotBid.Pass;

    public int DogSize => Seats.Count == 5 ? 3 : 6;

    /// <summary>Everyone sees the dog before the taker picks it up.</summary>
    public bool DogShown => Bid is TarotBid.Small or TarotBid.Guard;

    private int HandSize => (TarotRules.HighestTrump + 1 + 56 - DogSize) / Seats.Count;

    /// <param name="rounds">How many times each one deals, or 0 to go on for ever.</param>
    /// <param name="deck">Already shuffled.</param>
    public static TarotMatch Start(IReadOnlyList<(string Id, string Name)> players, int rounds, int dealer, IReadOnlyList<string> deck, int step = 0) =>
        new TarotMatch(
            [.. players.Select(player => new TarotSeat(player.Id, player.Name, 0, [], null, [], 0, []))], rounds * players.Count, 0, 0, dealer,
            TarotPhase.Over, null, [], null, null, null, [], false, [], [], null, null, null, false, null, step).DealCards(dealer, deck);

    public TarotMatch Next(IReadOnlyList<string> deck)
    {
        if (Phase != TarotPhase.Over)
            throw new CampaignException(Texts.Say($"La donne n'est pas finie."));
        int dealer = (Dealer + 1) % Seats.Count;
        return Finished ? Start(Players, Deals / Seats.Count, dealer, deck, Step + 1) : DealCards(dealer, deck);
    }

    public TarotMatch Speak(TarotBid bid)
    {
        int turn = RequireTurn(TarotPhase.Bidding);
        if (!Enum.IsDefined(bid) || (bid != TarotBid.Pass && bid <= Bid))
            throw new CampaignException(Texts.Say($"Cette enchère n'est pas possible."));
        TarotMatch spoken = this with
        {
            Seats = [.. Seats.Select((seat, rank) => rank == turn ? seat with { Bid = bid } : seat)],
            Taker = bid == TarotBid.Pass ? Taker : turn,
            Turn = (turn + 1) % Seats.Count,
            Step = Step + 1,
        };
        if (spoken.Seats.Any(seat => seat.Bid is null))
            return spoken;
        if (spoken.Taker is not { } taker)
            return spoken with { Phase = TarotPhase.Over, Turn = null };
        return Seats.Count == 5 ? spoken with { Phase = TarotPhase.Calling, Turn = taker } : spoken.OpenDog();
    }

    public TarotMatch Call(string card)
    {
        int taker = RequireTurn(TarotPhase.Calling);
        if (!TarotRules.Callable(Seats[taker].Cards).Contains(card))
            throw new CampaignException(Texts.Say($"Cette carte n'est pas possible."));
        int partner = Enumerable.Range(0, Seats.Count).FirstOrDefault(rank => rank != taker && Seats[rank].Cards.Contains(card), -1);
        // In the dog, or in the taker's own hand: alone against all.
        return (this with { Called = card, Partner = partner < 0 ? null : partner, Step = Step + 1 }).OpenDog();
    }

    /// <param name="cards">None when the dog stays closed.</param>
    public TarotMatch PutAside(IReadOnlyList<string> cards, bool slam)
    {
        int taker = RequireTurn(TarotPhase.Discarding);
        string[] hand = [.. Seats[taker].Cards];
        string[] allowed = DogShown ? TarotRules.Discardable(hand, DogSize) : [];
        int plain = allowed.Count(card => !TarotRules.IsTrump(card));
        if (cards.Distinct().Count() != cards.Count || cards.Count != (DogShown ? DogSize : 0) || cards.Except(allowed).Any()
            || cards.Count(TarotRules.IsTrump) > Math.Max(0, DogSize - plain))
            throw new CampaignException(Texts.Say($"Cet écart n'est pas possible."));
        return this with
        {
            Seats = [.. Seats.Select((seat, rank) => rank == taker ? seat with { Cards = [.. hand.Except(cards)] } : seat)],
            Aside = cards, Slam = slam, Phase = TarotPhase.Playing,
            // Who tries the slam leads.
            Turn = slam ? taker : (Dealer + 1) % Seats.Count,
            Step = Step + 1,
        };
    }

    /// <param name="handful">Announces the largest one possible, with the first card.</param>
    public TarotMatch Play(string card, bool handful = false)
    {
        int turn = RequireTurn(TarotPhase.Playing);
        TarotSeat player = Seats[turn];
        if (!Playable().Contains(card))
            throw new CampaignException(Texts.Say($"Cette carte n'est pas possible."));
        string[] shown = handful && HandfulNow(turn) is { } size ? Shown(player.Cards, size.Count) : [];
        TarotMatch played = this with
        {
            Seats = [.. Seats.Select((seat, rank) => rank == turn
                ? seat with { Cards = [.. seat.Cards.Where(one => one != card)], Handful = shown.Length > 0 ? shown : seat.Handful }
                : seat)],
            Trick = [.. Trick, new PlayedCard(player.Id, card)],
            Turn = (turn + 1) % Seats.Count,
            Step = Step + 1,
        };
        return played.Trick.Count < Seats.Count ? played : played.Gather();
    }

    public TarotMatch PlayAlone() => Phase switch
    {
        TarotPhase.Bidding => Speak(TarotBid.Pass),
        TarotPhase.Calling => Call(TarotRules.Callable(Seats[Turn!.Value].Cards)[0]),
        TarotPhase.Discarding => PutAside(
            DogShown ? [.. Weakest(TarotRules.Discardable(Seats[Turn!.Value].Cards, DogSize)).Take(DogSize)] : [], slam: false),
        TarotPhase.Playing => Play(Weakest(Playable()).First()),
        _ => throw new CampaignException(Texts.Say($"La donne est finie.")),
    };

    public OwnHand? HandOf(string playerId)
    {
        int rank = Enumerable.Range(0, Seats.Count).FirstOrDefault(one => Seats[one].Id == playerId, -1);
        if (rank < 0 || Seats[rank].Cards.Count == 0)
            return null;
        IReadOnlyList<string> cards = Seats[rank].Cards;
        return new OwnHand(Step, cards, rank != Turn ? [] : Phase switch
        {
            TarotPhase.Calling => TarotRules.Callable(cards),
            TarotPhase.Discarding when DogShown => TarotRules.Discardable(cards, DogSize),
            TarotPhase.Playing => Playable(),
            _ => [],
        }, rank == Turn ? HandfulNow(rank)?.Points ?? 0 : 0);
    }

    private (int Count, int Points)? HandfulNow(int rank) => Phase == TarotPhase.Playing && Seats[rank].Cards.Count == HandSize
        ? TarotRules.HandfulOf(Seats[rank].Cards, Seats.Count)
        : null;

    /// <summary>The highest ones stay hidden. Showing the excuse says that there is no other trump.</summary>
    private static string[] Shown(IReadOnlyList<string> hand, int count) =>
        [.. hand.Where(TarotRules.IsTrump).OrderBy(card => card == TarotRules.Excuse).ThenBy(card => TarotRules.StrengthOf(card, null)).Take(count)];

    private static IEnumerable<string> Weakest(IEnumerable<string> cards) =>
        cards.OrderBy(TarotRules.IsTrump).ThenBy(TarotRules.HalvesOf).ThenBy(card => TarotRules.StrengthOf(card, Cards.SuitOf(card)));

    private string[] Playable() => Turn is { } turn
        ? TarotRules.Playable(Seats[turn].Cards, Trick, LastWinnerId is null ? Called : null)
        : [];

    private TarotMatch OpenDog() => this with
    {
        Phase = TarotPhase.Discarding, Turn = Taker,
        Seats = [.. Seats.Select((seat, rank) => rank == Taker && DogShown ? seat with { Cards = [.. seat.Cards, .. Dog] } : seat)],
    };

    private TarotMatch DealCards(int dealer, IReadOnlyList<string> deck)
    {
        TarotSeat[] seats = [.. Seats.Select((seat, rank) => seat with
        {
            Cards = [.. deck.Skip(rank * HandSize).Take(HandSize)], Bid = null, Won = [], Tricks = 0, Handful = [],
        })];
        bool lone = seats.Any(seat => seat.Cards.Where(TarotRules.IsTrump).SequenceEqual([TarotRules.Petit]));
        return this with
        {
            Seats = seats, Dog = [.. deck.Skip(Seats.Count * HandSize)], Deal = Deal + 1, Dealer = dealer,
            Phase = lone ? TarotPhase.Over : TarotPhase.Bidding, Turn = lone ? null : (dealer + 1) % Seats.Count,
            Taker = null, Called = null, Partner = null, Aside = [], Slam = false, Trick = [], LastTrick = [], LastWinnerId = null,
            Excuse = null, LastPetit = null, LonePetit = lone, Result = null, Step = Step + 1,
        };
    }

    private TarotMatch Gather()
    {
        bool last = Seats.All(seat => seat.Cards.Count == 0);
        int leader = RankOf(Trick[0].PlayerId);
        // The side that has won everything may end with the excuse.
        bool excuseWins = last && Trick[0].Card == TarotRules.Excuse && SideTricks(OnTakerSide(leader)) == HandSize - 1;
        int winner = excuseWins ? leader : RankOf(TarotRules.WinnerOf(Trick).PlayerId);
        PlayedCard? excuse = excuseWins ? null : Trick.FirstOrDefault(played => played.Card == TarotRules.Excuse);
        bool petit = last && (Holds(Trick) || (excuseWins && Holds(LastTrick)));
        TarotMatch gathered = this with
        {
            Seats = [.. Seats.Select((seat, rank) => rank == winner
                ? seat with { Won = [.. seat.Won, .. Trick.Select(played => played.Card)], Tricks = seat.Tricks + 1 }
                : seat)],
            LastTrick = Trick, Trick = [], LastWinnerId = Seats[winner].Id, Turn = winner,
            Excuse = excuse is null ? Excuse : new PlayedExcuse(RankOf(excuse.PlayerId), winner, last),
            LastPetit = petit ? winner : null,
        };
        return last ? gathered.Count() : gathered;

        static bool Holds(IReadOnlyList<PlayedCard> trick) => trick.Any(played => played.Card == TarotRules.Petit);
    }

    private TarotMatch Count()
    {
        int taker = Taker!.Value;
        List<string> own = [.. Seats.Where((_, rank) => OnTakerSide(rank)).SelectMany(seat => seat.Won), .. Aside];
        if (Bid == TarotBid.GuardWithout)
            own.AddRange(Dog);
        int halves = own.Sum(TarotRules.HalvesOf);
        int ends = own.Count(TarotRules.IsEnd);
        // The excuse, when it does not stay with the trick it was played in.
        if (Excuse is { } excuse && OwnsExcuse(excuse, own.Count) != OnTakerSide(excuse.Winner))
        {
            int sign = OnTakerSide(excuse.Winner) ? -1 : 1;
            // Against a card of half a point.
            halves += sign * (TarotRules.HalvesOf(TarotRules.Excuse) - 1);
            ends += sign;
        }

        int needed = TarotRules.NeededWith(ends);
        bool made = halves >= needed * 2;
        // With five players, the odd half goes to the side that wins.
        int margin = (Math.Abs(halves - needed * 2) + 1) / 2 * (made ? 1 : -1);
        int won = made ? 1 : -1;
        int contract = (won * ContractPoints + margin) * TarotRules.TimesOf(Bid);
        int petit = LastPetit is { } seat ? (OnTakerSide(seat) ? 1 : -1) * PetitPoints * TarotRules.TimesOf(Bid) : 0;
        int handful = won * Seats.Where(one => one.Handful.Count > 0).Sum(one => TarotRules.HandfulOf(one.Handful, Seats.Count)!.Value.Points);
        int slam = SideTricks(true) == HandSize ? (Slam ? 2 : 1) * SlamPoints
            : SideTricks(false) == HandSize ? -SlamPoints - (Slam ? SlamPoints : 0)
            : Slam ? -SlamPoints
            : 0;
        int value = contract + petit + handful + slam;
        int[] gained = [.. Seats.Select((_, rank) => !OnTakerSide(rank) ? -value
            : rank != taker ? value
            : value * (Seats.Count - (Partner is null ? 1 : 3)))];
        return this with
        {
            Phase = TarotPhase.Over, Turn = null, Scored = Scored + 1,
            Seats = [.. Seats.Select((one, rank) => one with { Score = one.Score + gained[rank] })],
            Result = new TarotResult(
                made, halves, ends, needed, margin, contract, petit, handful, slam, value, Partner is { } partner ? Seats[partner].Id : null, gained),
        };
    }

    /// <returns>Whether the excuse ends with the taker's side.</returns>
    private bool OwnsExcuse(PlayedExcuse excuse, int takerCards)
    {
        bool takers = OnTakerSide(excuse.By);
        if (excuse.InLastTrick)
            return !takers;
        // A side without any other card has nothing to give in exchange.
        int others = Seats.Where((_, rank) => !OnTakerSide(rank)).Sum(seat => seat.Won.Count) + (Bid == TarotBid.GuardAgainst ? DogSize : 0);
        return (takers ? takerCards : others) > 0 ? takers : !takers;
    }

    private bool OnTakerSide(int rank) => rank == Taker || rank == Partner;

    private int SideTricks(bool takers) => Seats.Where((_, rank) => OnTakerSide(rank) == takers).Sum(seat => seat.Tricks);

    private int RankOf(string playerId) => Enumerable.Range(0, Seats.Count).First(rank => Seats[rank].Id == playerId);

    private int RequireTurn(TarotPhase phase) => Phase == phase && Turn is { } turn
        ? turn
        : throw new CampaignException(Texts.Say($"Ce n'est pas le moment."));
}
