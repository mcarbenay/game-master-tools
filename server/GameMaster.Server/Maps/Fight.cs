namespace GameMaster.Server.Maps;

/// <summary>A fight on a map: who acts after whom, and the states that only last a few rounds.</summary>
public sealed class Fight
{
    /// <summary>0 while everyone gets ready.</summary>
    public int Round { get; set; }

    /// <summary>Id of the token whose turn it is. Null while everyone gets ready.</summary>
    public string? ActiveId { get; set; }

    public List<Fighter> Fighters { get; set; } = [];

    public List<TimedState> Timed { get; set; } = [];

    public Fight Copy() => new() { Round = Round, ActiveId = ActiveId, Fighters = [.. Fighters], Timed = [.. Timed] };

    /// <param name="order">Ids of the fighters, the first to act first.</param>
    public void Next(IReadOnlyList<string> order)
    {
        int next = IndexOf(order, ActiveId) + 1;
        if (Round == 0 || next >= order.Count)
        {
            Round++;
            next = 0;
        }
        ActiveId = order[next];
    }

    /// <summary>The first turn of all has nothing before it.</summary>
    public void Previous(IReadOnlyList<string> order)
    {
        int previous = IndexOf(order, ActiveId) - 1;
        if (previous < 0)
        {
            if (Round <= 1)
                return;
            Round--;
            previous = order.Count - 1;
        }
        ActiveId = order[previous];
    }

    /// <summary>
    /// How many rounds a state still has. It ends when the turn comes back to whoever was acting when it was given,
    /// so that it lasts whole rounds whatever the place of its bearer.
    /// </summary>
    public int Left(TimedState timed, IReadOnlyList<string> order) =>
        timed.Round - Round + (IndexOf(order, ActiveId) >= IndexOf(order, timed.FighterId) ? 0 : 1);

    public static int IndexOf(IReadOnlyList<string> order, string? id)
    {
        for (int i = 0; i < order.Count; i++)
        {
            if (order[i] == id)
                return i;
        }
        return -1;
    }
}

/// <param name="Id">That of the token.</param>
/// <param name="Initiative">Null until it is known: last.</param>
/// <param name="Bonus">What someone without a sheet adds to the dice.</param>
public sealed record Fighter(string Id, int? Initiative = null, int Bonus = 0);

/// <param name="Round">When it ends, at the turn of <paramref name="FighterId"/>.</param>
/// <param name="Ended">Kept a little, in case the game master goes back.</param>
public sealed record TimedState(string TokenId, string StateId, int Round, string FighterId, bool Ended = false);

/// <summary>For the game master.</summary>
/// <param name="Fighters">The first to act first.</param>
/// <param name="Rolls">Whether the initiative is a roll in this game, which the table can make or ask for.</param>
public sealed record OpenFight(int Round, string? ActiveId, IReadOnlyList<Fighter> Fighters, bool Rolls);

/// <summary>For the players: only the tokens that they see.</summary>
public sealed record ShownFight(int Round, string? ActiveId, IReadOnlyList<string> Order);
