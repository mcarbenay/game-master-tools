using GameMaster.Server.Characters;
using GameMaster.Server.Table;
using GameMaster.Server.Teams;

namespace GameMaster.Server.Maps;

/// <summary>
/// What helps or hinders someone. Those of a character follow them everywhere, from one evening to the next,
/// and can be changed without any map. The others stay with their map.
/// </summary>
public sealed partial class MapTable
{
    public void SetState(string mapId, string tokenId, string stateId, bool on)
    {
        (CampaignContent content, CampaignContent.Map map) = Require(mapId);
        RequireToken(map, tokenId);
        UpdateTeam(team =>
        {
            if (CharacterOf(team, tokenId) is { } character)
            {
                Give(team, character, stateId, on);
                return;
            }
            MapProgress progress = MapOf(team.RunOf(content), mapId);
            Give(team, StatesOf(team, progress, tokenId), stateId, on);
            Forget(progress.Fight, tokenId, stateId);
        });
        TellStates();
    }

    /// <summary>Makes up a state, and gives it to a token.</summary>
    public void AddState(string mapId, string tokenId, string name, bool good)
    {
        (_, CampaignContent.Map map) = Require(mapId);
        RequireToken(map, tokenId);
        if (TeamId is { } teamId)
            SetState(mapId, tokenId, teams.Update(teamId, team => MakeState(team, name, good)), on: true);
    }

    /// <summary>During a game or not. It lasts until it is taken away.</summary>
    public void SetCharacterState(string characterId, string stateId, bool on)
    {
        ChangeCharacter(characterId, (team, character) => Give(team, character, stateId, on));
        TellStates();
    }

    /// <summary>Makes up a state, and gives it to a character.</summary>
    public void AddCharacterState(string characterId, string name, bool good)
    {
        ChangeCharacter(characterId, (team, character) => Give(team, character, MakeState(team, name, good), on: true));
        TellStates();
    }

    /// <summary>Counts something with a state that the character has.</summary>
    /// <param name="count">Null without a counter.</param>
    public void CountState(string characterId, string stateId, int? count)
    {
        ChangeCharacter(characterId, (_, character) =>
        {
            if (!character.States.Contains(stateId))
                throw NoState();
            if (count is { } given)
                character.StateCounts[stateId] = Math.Clamp(given, 0, TokenStates.MaxCount);
            else
                character.StateCounts.Remove(stateId);
        });
        TellStates();
    }

    /// <summary>Forgets a state made up here, and takes it away from everyone.</summary>
    public void RemoveState(string stateId)
    {
        if (teams.Read(all => all.Values.FirstOrDefault(team => team.States.Exists(state => state.Id == stateId))?.Id) is not { } teamId)
            return;
        teams.Update(teamId, team =>
        {
            team.States.RemoveAll(state => state.Id == stateId);
            foreach (Character character in team.Characters)
            {
                character.States.Remove(stateId);
                character.StateCounts.Remove(stateId);
            }
            foreach (MapProgress map in team.Campaigns.Values.SelectMany(run => run.Maps.Values))
            {
                foreach (List<string> states in map.States.Values)
                    states.Remove(stateId);
                map.Fight?.Timed.RemoveAll(timed => timed.StateId == stateId);
            }
        });
        TellStates();
    }

    /// <summary>On the maps, on the sheets and on the phones.</summary>
    private void TellStates()
    {
        Changed?.Invoke();
        characters.TellStates();
    }

    private void Give(Team team, Character character, string stateId, bool on)
    {
        // A counter starts afresh with its state.
        bool had = character.States.Contains(stateId);
        Give(team, character.States, stateId, on);
        if (!had || !on)
            character.StateCounts.Remove(stateId);
        // Nothing ends it any more: a fight may have counted its rounds.
        foreach (MapProgress map in team.Campaigns.Values.SelectMany(run => run.Maps.Values))
            map.Fight?.Timed.RemoveAll(timed => timed.StateId == stateId && CharacterOf(team, timed.TokenId) == character);
    }

    private static void Give(Team team, List<string> states, string stateId, bool on)
    {
        if (on && TokenStates.For(team).All(state => state.Id != stateId))
            throw NoState();
        if (on && !states.Contains(stateId) && states.Count >= TokenStates.MaxPerToken)
            throw new CampaignException(Texts.Say($"Un personnage porte {TokenStates.MaxPerToken} états au plus. Retires-en un d'abord."));
        states.Remove(stateId);
        if (on)
            states.Add(stateId);
    }

    /// <returns>Its id, or that of the one which already has this name.</returns>
    private static string MakeState(Team team, string name, bool good)
    {
        string given = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (given.Length is 0 or > MaxNameLength)
            throw new CampaignException(Texts.Say($"Donne un nom de {MaxNameLength} lettres au plus à cet état."));
        if (TokenStates.For(team).FirstOrDefault(state => string.Equals(state.Name, given, StringComparison.CurrentCultureIgnoreCase)) is { } known)
            return known.Id;
        if (team.States.Count >= MaxStates)
            throw new CampaignException(Texts.Say($"Il y a déjà {MaxStates} états à toi. Retires-en un d'abord."));
        TokenState made = new(Guid.NewGuid().ToString("N"), given, good, Own: true);
        team.States.Add(made);
        return made.Id;
    }

    private void ChangeCharacter(string characterId, Action<Team, Character> change)
    {
        string teamId = teams.Read(all => all.Values.FirstOrDefault(team => team.Characters.Exists(one => one.Id == characterId))?.Id)
            ?? throw TeamStore.NoCharacter();
        teams.Update(teamId, team => change(team, team.Characters.Find(one => one.Id == characterId) ?? throw TeamStore.NoCharacter()));
    }

    private static CampaignException NoState() => new(Texts.Say($"Cet état n'existe plus."));
}
