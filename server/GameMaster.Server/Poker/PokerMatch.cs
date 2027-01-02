using GameMaster.Server.Table;

namespace GameMaster.Server.Poker;

/// <param name="Id">Of the person.</param>
/// <param name="Stack">Chips not bet yet.</param>
/// <param name="Bet">Chips of this round of bets.</param>
/// <param name="Paid">Chips of the whole hand, those of this round included.</param>
/// <param name="Cards">Two, or none for someone who has lost everything. Secret until shown.</param>
/// <param name="Acted">Has spoken since the last full raise.</param>
/// <param name="Shown">Whether everyone sees the cards.</param>
public sealed record PokerSeat(
    string Id, string Name, int Stack, int Bet, int Paid, IReadOnlyList<string> Cards, bool Folded, bool Acted, bool Shown)
{
    /// <summary>May still win this hand.</summary>
    public bool Alive => Cards.Count > 0 && !Folded;

    /// <summary>May still bet.</summary>
    public bool Active => Alive && Stack > 0;
}

/// <summary>What a player gets when the hand ends.</summary>
/// <param name="Rank">Null when everyone else folded.</param>
/// <param name="Best">The five cards that win.</param>
public sealed record PokerWin(string PlayerId, int Chips, PokerRank? Rank, IReadOnlyList<string> Best);

/// <summary>
/// A tournament of no-limit Texas hold'em, as it is kept on the disk. It holds the cards of everyone:
/// what the screens receive is <see cref="PokerState"/>.
/// </summary>
/// <param name="Dealer">Rank of the seat that has the button.</param>
/// <param name="Turn">Rank of the seat that must speak. Null once the hand is over.</param>
/// <param name="BigBlind">The small one is half of it.</param>
/// <param name="DoubleEvery">Hands after which the blinds double, or 0 for never.</param>
/// <param name="HighBet">The bet to match in this round.</param>
/// <param name="MinRaise">How much more a raise must put.</param>
/// <param name="Deck">The cards still to come.</param>
/// <param name="Wins">Empty until the hand is over.</param>
/// <param name="Step">Changes with each action: a command given about an older step comes too late.</param>
public sealed record PokerMatch(
    IReadOnlyList<PokerSeat> Seats, int StartStack, int DoubleEvery, int Hand, int BigBlind, int Dealer, int? Turn,
    int HighBet, int MinRaise, IReadOnlyList<string> Deck, IReadOnlyList<string> Board, IReadOnlyList<PokerWin> Wins, int Step)
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 10;
    public static readonly int[] Stacks = [500, 1000, 2000, 5000];

    /// <summary>A stack is worth fifty big blinds at the start.</summary>
    private const int BlindsInStack = 50;

    public int Pot => Seats.Sum(seat => seat.Paid);

    public bool HandOver => Turn is null;

    /// <summary>One player has all the chips.</summary>
    public bool Finished => HandOver && Seats.Count(seat => seat.Stack > 0) == 1;

    public PokerSeat? Current => Turn is { } turn ? Seats[turn] : null;

    /// <param name="deck">Already shuffled. The first cards come first.</param>
    public static PokerMatch Start(
        IReadOnlyList<(string Id, string Name)> players, int stack, int doubleEvery, int dealer, IReadOnlyList<string> deck, int step = 0) =>
        new PokerMatch(
            [.. players.Select(player => new PokerSeat(player.Id, player.Name, stack, 0, 0, [], false, false, false))],
            stack, doubleEvery, 0, stack / BlindsInStack, dealer, null, 0, 0, [], [], [], step).Deal(dealer, deck);

    /// <summary>The button goes to the next one who still has chips.</summary>
    public PokerMatch NextHand(IReadOnlyList<string> deck)
    {
        if (!HandOver)
            throw new CampaignException(Texts.Say($"La main n'est pas finie."));
        if (Finished)
            throw new CampaignException(Texts.Say($"La partie est finie."));
        return Deal(After(Dealer, seat => seat.Stack > 0), deck);
    }

    /// <summary>The same players, with new chips.</summary>
    public PokerMatch Again(IReadOnlyList<string> deck)
    {
        if (!Finished)
            throw new CampaignException(Texts.Say($"La partie n'est pas finie."));
        return Start([.. Seats.Select(seat => (seat.Id, seat.Name))], StartStack, DoubleEvery, (Dealer + 1) % Seats.Count, deck, Step + 1);
    }

    public PokerMatch Fold() => Speak(seat => seat with { Folded = true });

    /// <summary>Matches the bet, with everything left when it takes more. Without a bet to match, this is a check.</summary>
    public PokerMatch Call()
    {
        int missing = ToCall;
        return Speak(seat => Pay(seat, missing));
    }

    /// <param name="to">The whole bet of this round, not what is added.</param>
    public PokerMatch Raise(int to)
    {
        PokerSeat seat = RequireTurn();
        if (!CanRaise || to < MinRaiseTo || to > MaxRaiseTo)
            throw new CampaignException(Texts.Say($"Cette mise n'est pas possible."));
        bool full = to - HighBet >= MinRaise;
        PokerMatch raised = this with
        {
            HighBet = to,
            MinRaise = full ? to - HighBet : MinRaise,
            // An all-in under the minimum does not let those who have spoken raise again.
            Seats = full ? [.. Seats.Select(one => one with { Acted = false })] : Seats,
        };
        return raised.Speak(one => Pay(one, to - seat.Bet));
    }

    /// <summary>The winner of a hand that nobody called may show it.</summary>
    public PokerMatch Show(string playerId) => HandOver
        ? this with { Seats = [.. Seats.Select(seat => seat.Id == playerId && seat.Alive ? seat with { Shown = true } : seat)] }
        : throw new CampaignException(Texts.Say($"La main n'est pas finie."));

    /// <summary>What the current player needs to match the bet, limited by their chips.</summary>
    public int ToCall => Current is { } seat ? Math.Min(seat.Stack, Math.Max(0, LevelFor(seat) - seat.Bet)) : 0;

    public bool CanRaise => Current is { } seat
        && seat.Stack > ToCall
        && Seats.Any(other => other.Active && other.Id != seat.Id)
        && (!seat.Acted || HighBet - seat.Bet >= MinRaise);

    public int MaxRaiseTo => Current is { } seat ? seat.Bet + seat.Stack : 0;

    /// <summary>Less than the rule only to bet everything.</summary>
    public int MinRaiseTo => Math.Min(HighBet + MinRaise, MaxRaiseTo);

    private PokerMatch Deal(int dealer, IReadOnlyList<string> deck)
    {
        int hand = Hand + 1;
        int blind = DoubleEvery > 0 && hand > 1 && (hand - 1) % DoubleEvery == 0 ? BigBlind * 2 : BigBlind;
        PokerMatch dealt = this with
        {
            Hand = hand, BigBlind = blind, Dealer = dealer, HighBet = blind, MinRaise = blind, Board = [], Wins = [], Step = Step + 1,
        };
        int[] playing = [.. Enumerable.Range(1, Seats.Count).Select(place => (dealer + place) % Seats.Count).Where(rank => Seats[rank].Stack > 0)];
        int count = playing.Length;
        // With two players, the button pays the small blind and speaks first.
        int small = count == 2 ? dealer : playing[0];
        int big = count == 2 ? playing[0] : playing[1];
        dealt = dealt with
        {
            Deck = [.. deck.Skip(count * 2)],
            Seats = [.. Seats.Select((seat, rank) =>
            {
                int place = Array.IndexOf(playing, rank);
                PokerSeat fresh = seat with
                {
                    Bet = 0, Paid = 0, Folded = false, Acted = false, Shown = false,
                    Cards = place < 0 ? [] : [deck[place], deck[count + place]],
                };
                return rank == small ? Pay(fresh, blind / 2) : rank == big ? Pay(fresh, blind) : fresh;
            })],
        };
        return dealt.Advance(big);
    }

    private PokerMatch Speak(Func<PokerSeat, PokerSeat> act)
    {
        PokerSeat seat = RequireTurn();
        return (this with
        {
            Seats = [.. Seats.Select(one => one.Id == seat.Id ? act(one) with { Acted = true } : one)],
            Step = Step + 1,
        }).Advance(Turn!.Value);
    }

    /// <summary>Finds who speaks next, turns the cards when nobody has to, and shares the chips at the end.</summary>
    private PokerMatch Advance(int from)
    {
        if (Seats.Count(seat => seat.Alive) == 1)
            return Share(showdown: false);
        PokerMatch match = this;
        while (true)
        {
            int next = match.After(from, match.MustSpeak);
            if (next >= 0)
                return match with { Turn = next };
            if (match.Board.Count == 5)
                return match.Share(showdown: true);
            int turned = match.Board.Count == 0 ? 3 : 1;
            match = match with
            {
                Board = [.. match.Board, .. match.Deck.Take(turned)],
                Deck = [.. match.Deck.Skip(turned)],
                HighBet = 0,
                MinRaise = match.BigBlind,
                Seats = [.. match.Seats.Select(seat => seat with { Bet = 0, Acted = false })],
            };
            from = match.Dealer;
        }
    }

    private bool MustSpeak(PokerSeat seat)
    {
        if (!seat.Active)
            return false;
        bool missing = seat.Bet < LevelFor(seat);
        // Alone with chips, there is nobody left to bet against.
        return missing || (!seat.Acted && Seats.Any(other => other.Active && other.Id != seat.Id));
    }

    /// <summary>The bet to match. Against players who are all in, never more than what they could put.</summary>
    private int LevelFor(PokerSeat seat)
    {
        PokerSeat[] others = [.. Seats.Where(other => other.Alive && other.Id != seat.Id)];
        return others.Any(other => other.Active) ? HighBet : others.Max(other => other.Bet);
    }

    private PokerMatch Share(bool showdown)
    {
        // What nobody matched comes back, and is not won.
        int[] paid = [.. Seats.Select(seat => seat.Paid).OrderDescending()];
        int matched = paid[1];
        PokerSeat[] seats = [.. Seats.Select(seat => seat.Paid > matched
            ? seat with { Stack = seat.Stack + seat.Paid - matched, Paid = matched }
            : seat)];
        Dictionary<string, PokerHand> hands = showdown
            ? seats.Where(seat => seat.Alive).ToDictionary(seat => seat.Id, seat => PokerHand.Best([.. seat.Cards, .. Board]))
            : [];

        Dictionary<string, int> won = [];
        int below = 0;
        // One pot for each amount at which someone is all in: nobody wins more from another than they put.
        foreach (int level in seats.Where(seat => seat.Alive).Select(seat => seat.Paid).Distinct().Order())
        {
            int pot = seats.Sum(seat => Math.Min(seat.Paid, level) - Math.Min(seat.Paid, below));
            below = level;
            PokerSeat[] claiming = [.. InOrder(seats).Where(seat => seat.Alive && seat.Paid >= level)];
            int best = showdown ? claiming.Max(seat => hands[seat.Id].Strength) : 0;
            PokerSeat[] winners = [.. claiming.Where(seat => !showdown || hands[seat.Id].Strength == best)];
            // The chips that cannot be shared go to the first ones after the button.
            for (int place = 0; place < winners.Length; place++)
                won[winners[place].Id] = won.GetValueOrDefault(winners[place].Id) + pot / winners.Length + (place < pot % winners.Length ? 1 : 0);
        }
        return this with
        {
            Turn = null,
            Seats = [.. seats.Select(seat => seat with { Stack = seat.Stack + won.GetValueOrDefault(seat.Id), Bet = 0, Shown = showdown && seat.Alive })],
            Wins = [.. won.Where(one => one.Value > 0).OrderByDescending(one => one.Value).Select(one =>
                new PokerWin(one.Key, one.Value, hands.GetValueOrDefault(one.Key)?.Rank, hands.GetValueOrDefault(one.Key)?.Cards ?? []))],
        };
    }

    private IEnumerable<PokerSeat> InOrder(PokerSeat[] seats) =>
        Enumerable.Range(1, seats.Length).Select(place => seats[(Dealer + place) % seats.Length]);

    /// <returns>Rank of the first seat after this one, itself last, or -1.</returns>
    private int After(int from, Func<PokerSeat, bool> wanted) => Enumerable.Range(1, Seats.Count)
        .Select(place => (from + place) % Seats.Count)
        .Where(rank => wanted(Seats[rank]))
        .DefaultIfEmpty(-1)
        .First();

    private static PokerSeat Pay(PokerSeat seat, int chips)
    {
        int paid = Math.Min(chips, seat.Stack);
        return seat with { Stack = seat.Stack - paid, Bet = seat.Bet + paid, Paid = seat.Paid + paid };
    }

    private PokerSeat RequireTurn() => Current ?? throw new CampaignException(Texts.Say($"La main est finie."));
}
