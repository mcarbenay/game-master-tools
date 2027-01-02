using GameMaster.Server.Characters;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using GameMaster.Server.Teams;

namespace GameMaster.Server.Maps;

/// <summary>The fight on a map.</summary>
public sealed partial class MapTable
{
    private const int MaxRounds = 100;
    private const int MaxInitiative = 10_000;

    /// <summary>Everyone gets ready. The initiative comes next, in the manner of the game.</summary>
    public void StartFight(string mapId, IReadOnlyList<string> tokenIds)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        if (OpenMapNow is { Fight: not null } open && open.Id == mapId)
            return;
        string[] ids = [.. tokenIds.Distinct()];
        foreach (string id in ids)
            RequireToken(map, id);
        Fighter[] fighters = [.. ids.Select(NewFighter)];
        Update(content, run => MapOf(run, mapId).Fight = new Fight { Fighters = [.. fighters] });
        Changed?.Invoke();
    }

    public void AddFighter(string mapId, string tokenId)
    {
        RequireToken(Require(mapId).Map, tokenId);
        Fighter added = NewFighter(tokenId);
        ChangeFight(mapId, (fight, _) =>
        {
            if (fight.Fighters.All(fighter => fighter.Id != tokenId))
                fight.Fighters.Add(added);
        });
    }

    public void RemoveFighter(string mapId, string tokenId) => ChangeFight(mapId, (fight, order) =>
    {
        int place = Fight.IndexOf(order, tokenId);
        if (place < 0)
            return;
        // What ended at their turn now ends at the next one.
        string? heir = order.Count == 1 ? null : order[(place + 1) % order.Count];
        int later = place + 1 == order.Count ? 1 : 0;
        if (fight.ActiveId == tokenId)
        {
            fight.ActiveId = heir;
            fight.Round += later;
        }
        fight.Timed = heir is null ? [] : [.. fight.Timed.Select(timed =>
            timed.FighterId == tokenId ? timed with { FighterId = heir, Round = timed.Round + later } : timed)];
        fight.Fighters.RemoveAll(fighter => fighter.Id == tokenId);
        if (fight.Fighters.Count == 0)
            fight.Round = 0;
    });

    /// <param name="value">Null when it is no longer known.</param>
    public void SetInitiative(string mapId, string tokenId, int? value)
    {
        ChangeFighter(mapId, tokenId, fighter =>
            fighter with { Initiative = value is { } given ? Math.Clamp(given, -MaxInitiative, MaxInitiative) : null });
        // Their phone stops asking for what the game master has typed.
        if (value is not null && characters.System?.InitiativeRoll is { } roll && TeamId is { } teamId
            && teams.Read(all => all.GetValueOrDefault(teamId) is { } team ? CharacterOf(team, tokenId)?.Id : null) is { } characterId)
            characters.CancelAsk(characterId, roll.Id);
    }

    public void SetInitiativeBonus(string mapId, string tokenId, int bonus) => ChangeFighter(mapId, tokenId, fighter =>
        fighter with { Bonus = Math.Clamp(bonus, -MaxInitiative, MaxInitiative) });

    /// <summary>The players who have no initiative yet find the roll on their phone.</summary>
    public void AskInitiative(string mapId)
    {
        Require(mapId);
        if (characters.System?.InitiativeRoll is not { } roll || OpenMapNow?.Fight is not { } fight || TeamId is not { } teamId)
            return;
        string[] waited = [.. fight.Fighters.Where(fighter => fighter.Initiative is null).Select(fighter => fighter.Id)];
        string[] asked = teams.Read(all => all.GetValueOrDefault(teamId) is { } team
            ? waited.Select(id => CharacterOf(team, id)?.Id).OfType<string>().Distinct().ToArray()
            : []);
        if (asked.Length == 0)
            throw new CampaignException(Texts.Say($"Aucun joueur n'a d'initiative à lancer."));
        characters.Ask(asked, roll.Id, null, hidden: false);
    }

    /// <summary>For those that nobody plays, when they have no initiative yet.</summary>
    public void RollInitiative(string mapId)
    {
        if (characters.System is not { InitiativeRoll: { } roll } system)
            return;
        ChangeFight(mapId, (fight, _) => fight.Fighters = [.. fight.Fighters.Select(fighter =>
            fighter.Initiative is not null || IsPlayer(fighter.Id)
                ? fighter
                : fighter with { Initiative = ValueOf(Dice.Throw(system.Dice[roll.Dice], fighter.Bonus, roll.Divide, null, null, new RollOptions(), null).Result!) })]);
    }

    /// <summary>The next one acts. At first, whoever has the best initiative.</summary>
    public void NextTurn(string mapId) => ChangeFight(mapId, (fight, order) =>
    {
        if (order.Count == 0)
            throw new CampaignException(Texts.Say($"Personne ne combat encore."));
        fight.Next(order);
    });

    public void PreviousTurn(string mapId) => ChangeFight(mapId, (fight, order) =>
    {
        if (order.Count > 0)
            fight.Previous(order);
    });

    /// <summary>The states counted in rounds go with it.</summary>
    public void EndFight(string mapId)
    {
        (CampaignContent content, _) = Require(mapId);
        UpdateTeam(team =>
        {
            MapProgress progress = MapOf(team.RunOf(content), mapId);
            foreach (TimedState timed in progress.Fight?.Timed ?? [])
                StatesOf(team, progress, timed.TokenId).Remove(timed.StateId);
            progress.Fight = null;
        });
        Changed?.Invoke();
    }

    /// <summary>How long a token keeps a state that it has.</summary>
    /// <param name="rounds">Null for as long as the game master wants.</param>
    public void LimitState(string mapId, string tokenId, string stateId, int? rounds) => ChangeFight(mapId, (fight, _) =>
    {
        Forget(fight, tokenId, stateId);
        if (rounds is > 0 && fight is { Round: > 0, ActiveId: { } active })
            fight.Timed.Add(new TimedState(tokenId, stateId, fight.Round + Math.Min(rounds.Value, MaxRounds), active));
    });

    private static void Forget(Fight? fight, string tokenId, string stateId) =>
        fight?.Timed.RemoveAll(timed => timed.TokenId == tokenId && timed.StateId == stateId);

    /// <summary>A player has rolled: if it was the initiative that the fight waits for, it goes there.</summary>
    public void TakeRoll(string characterId, string rollId, Reading reading)
    {
        if (rollId != characters.System?.InitiativeRoll?.Id || OpenMapNow is not { Fight: { } fight } map || TeamId is not { } teamId)
            return;
        string[] theirs = teams.Read(all => all.GetValueOrDefault(teamId) is { } team
            ? fight.Fighters.Where(fighter => CharacterOf(team, fighter.Id)?.Id == characterId).Select(fighter => fighter.Id).ToArray()
            : []);
        foreach (string id in theirs)
            SetInitiative(map.Id, id, ValueOf(reading));
    }

    /// <summary>A disaster has no number.</summary>
    private static int ValueOf(Reading reading) => int.TryParse(reading.Total, out int total) ? total : 0;

    private bool IsPlayer(string tokenId) => Players.Any(person => person.Id == tokenId);

    /// <summary>In some games, the initiative is simply on the sheet.</summary>
    private Fighter NewFighter(string tokenId) => new(
        tokenId,
        characters.System?.InitiativeTrait is { } trait && TeamId is { } teamId
            && teams.Read(all => all.GetValueOrDefault(teamId) is { } team ? CharacterOf(team, tokenId)?.Id : null) is { } characterId
                ? characters.TraitOf(characterId, trait)
                : null);

    /// <summary>Those who are still on the map. Equal ones keep their places, the players first.</summary>
    private IEnumerable<Fighter> InOrder(CampaignContent.Map map, Fight fight) => fight.Fighters
        .Where(fighter => IsToken(map, fighter.Id))
        .OrderByDescending(fighter => fighter.Initiative ?? int.MinValue)
        .ThenByDescending(fighter => IsPlayer(fighter.Id));

    private void ChangeFighter(string mapId, string tokenId, Func<Fighter, Fighter> change) => ChangeFight(mapId, (fight, _) =>
        fight.Fighters = [.. fight.Fighters.Select(fighter => fighter.Id == tokenId ? change(fighter) : fighter)]);

    private void ChangeFight(string mapId, Action<Fight, IReadOnlyList<string>> change)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        UpdateTeam(team =>
        {
            MapProgress progress = MapOf(team.RunOf(content), mapId);
            Fight fight = progress.Fight ?? throw new CampaignException(Texts.Say($"Ce combat est fini."));
            change(fight, [.. InOrder(map, fight).Select(fighter => fighter.Id)]);
            Settle(team, progress, fight, [.. InOrder(map, fight).Select(fighter => fighter.Id)]);
        });
        Changed?.Invoke();
    }

    /// <summary>Takes away the states whose time is over, and gives them back when the game master went back.</summary>
    private void Settle(Team team, MapProgress progress, Fight fight, IReadOnlyList<string> order)
    {
        fight.Timed = [.. fight.Timed.Select(timed =>
        {
            bool ended = fight.Left(timed, order) <= 0;
            if (ended == timed.Ended)
                return timed;
            List<string> states = StatesOf(team, progress, timed.TokenId);
            states.Remove(timed.StateId);
            if (!ended)
                states.Add(timed.StateId);
            return timed with { Ended = ended };
        }).Where(timed => !timed.Ended || timed.Round >= fight.Round - 1)];
    }

    /// <param name="tokens">Those of the map, with what the players see of them.</param>
    private ShownFight? ShownTo(Fight? fight, IReadOnlyList<Fighter> fighters, IReadOnlyList<OpenToken> tokens)
    {
        if (fight is not { Round: > 0 })
            return null;
        HashSet<string> visible = [.. tokens.Where(token => token.Visible).Select(token => token.Id)];
        string[] order = [.. fighters.Select(fighter => fighter.Id)];
        string[] shown = [.. order.Where(visible.Contains)];
        if (shown.Length == 0)
            return null;
        // While someone hidden acts, nothing moves on the screen: the players do not learn that there is someone.
        string? active = order.Take(Fight.IndexOf(order, fight.ActiveId) + 1).LastOrDefault(visible.Contains);
        return active is not null || fight.Round == 1
            ? new ShownFight(fight.Round, active, shown)
            : new ShownFight(fight.Round - 1, shown[^1], shown);
    }
}
