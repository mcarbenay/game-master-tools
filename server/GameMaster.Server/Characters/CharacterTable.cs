using System.Collections.Concurrent;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using GameMaster.Server.Teams;
using Viginti.Rules;

namespace GameMaster.Server.Characters;

/// <summary>The characters of the campaign being played, and the rolls made for them.</summary>
public sealed class CharacterTable
{
    public const string SystemAddress = "/room/system";
    private const int MaxJournal = 50;
    private const int MaxEntries = 100;
    private const int MaxEntryText = 500;
    private const int MaxTeamPoints = 999;
    private const int MaxPoints = 10_000;

    /// <summary>One for each player of a large table, when the game master asks everyone.</summary>
    private const int MaxLastRolls = 8;

    private readonly SettingsStore _settings;
    private readonly TableService _table;
    private readonly TeamStore _teams;
    private readonly Journal _journal;
    private readonly Voices _voices;
    private readonly ConcurrentDictionary<string, (string RollId, int? Difficulty, bool Hidden)> _asked = [];

    /// <summary>The last roll of each character, for those that can throw their dice again.</summary>
    private readonly ConcurrentDictionary<string, LastRoll> _last = [];
    private ActiveGame? _game;

    public CharacterTable(SettingsStore settings, TableService table, TeamStore teams, Journal journal, Voices voices)
    {
        _settings = settings;
        _table = table;
        _teams = teams;
        _journal = journal;
        _voices = voices;
        _game = settings.Read(s => s.Active);
        table.Changed += OnTableChanged;
        teams.Changed += () => Changed?.Invoke();
        journal.Changed += () => Changed?.Invoke();
        voices.Changed += () => Changed?.Invoke();
    }

    public event Action? Changed;

    /// <summary>The states that they carry also change on the maps.</summary>
    public void TellStates() => Changed?.Invoke();

    /// <summary>A player has rolled: the character, the roll and the result.</summary>
    public event Action<string, string, Reading>? Rolled;

    public SystemPack? System => _table.Playing?.System;

    private string? TeamId => _settings.Read(s => s.Active)?.TeamId;

    private string? Address => _table.Playing is { System: { } system } content
        ? $"{SystemAddress}?v={system.Id}-{system.Version}-{content.ExportedAt.ToUnixTimeSeconds()}"
        : null;

    public CharactersState State => new(
        Address,
        System is { } system && TeamId is { } id
            ? _teams.Read(all => all.GetValueOrDefault(id) is { } team ? _teams.InPlay(team).Select(character => SheetOf(system, team, character)).ToArray() : [])
            : [],
        _journal.Rolls(MaxJournal, withSecrets: true),
        TeamId,
        _journal.PlayedScenes(),
        _journal.Version,
        TeamId is { } own ? _teams.Read(all => all.GetValueOrDefault(own) is { } team ? ShownMedia.Of(team) : []) : [],
        _voices.State,
        TeamId is { } sharing ? _teams.Read(all => all.GetValueOrDefault(sharing) is { } team ? SharedBy(team) : []) : []);

    public IReadOnlyList<PublicRoll> LastRolls => [.. _journal.Rolls(MaxLastRolls, withSecrets: false).Select(entry => new PublicRoll(
        entry.Id, entry.Who, entry.Roll, entry.Reading.Total, entry.Reading.Verdict, entry.Reading.Tone, entry.Reading.Dice, entry.Reading.ForPlayers().Expected, entry.Age, entry.Reading.Thrown))];

    public SheetState SheetFor(Person? person)
    {
        SystemPack? system = System;
        SheetState none = new(Address, null, [], null, _journal.Version, [], new PlayerVoices(false, 0),
            person is null or { GameMaster: true } ? [] : _teams.Read(all => OwnOf(all.Values, person)), new Dictionary<string, int>());
        if (person is null or { GameMaster: true } || TeamId is not { } id)
            return none;
        return _teams.Read(all =>
        {
            if (all.GetValueOrDefault(id) is not { } team)
                return none;
            Character? playing = _teams.PlayedBy(team, TeamStore.RefOf(person));
            return new SheetState(
                Address,
                system is null || playing is null ? null : SheetOf(system, team, playing),
                [.. team.Characters.Where(one => _teams.Plays(person, one)).OrderBy(one => one.Everyone).Select(one => new OwnCharacter(one.Id, one.Name, AskOf(system, one.Id)))],
                team.Name,
                _journal.Version,
                ShownMedia.Of(team),
                _voices.For(person),
                none.Mine,
                SharedBy(team));
        });
    }

    /// <summary>The character that this player is playing.</summary>
    public string CharacterOf(Person person) =>
        TeamId is { } id && _teams.Read(all => all.GetValueOrDefault(id) is { } team ? _teams.PlayedBy(team, TeamStore.RefOf(person))?.Id : null) is { } found
            ? found
            : throw new CampaignException(Texts.Say($"Tu n'as pas de personnage dans cette équipe."));

    /// <summary>Someone new in the team, for this player.</summary>
    /// <returns>Its id.</returns>
    public string Create(Person person, string name)
    {
        string teamId = RequireTeam();
        string id = _teams.AddCharacter(teamId, name, [person.Id]);
        _teams.SetPlaying(teamId, person.Id, id, during: true);
        return id;
    }

    /// <summary>A player who has several characters takes another one.</summary>
    public void Play(Person person, string characterId) => SetPlaying(RequireTeam(), person.Id, characterId);

    public void SetPlaying(string teamId, string personId, string characterId) =>
        _teams.SetPlaying(teamId, personId, characterId, during: teamId == TeamId);

    /// <summary>Brings someone of the team in the game of this evening, or takes them out of it.</summary>
    public void SetInPlay(string characterId, bool inPlay)
    {
        _teams.Update(RequireTeam(), team =>
        {
            if (inPlay)
                _teams.Enter(team, characterId);
            else
                _teams.Leave(team, characterId);
        });
        if (!inPlay)
            _asked.TryRemove(characterId, out _);
        Changed?.Invoke();
    }

    /// <summary>A sheet to fill in, whether its team is playing or not.</summary>
    /// <param name="systemAddress">Where the pack of a team can be read.</param>
    public OpenSheet Open(string characterId, Func<string, string> systemAddress)
    {
        (string teamId, SystemPack system) = SystemOf(characterId);
        return _teams.Read(all => all.GetValueOrDefault(teamId) is { } team && team.Characters.Find(one => one.Id == characterId) is { } character
            ? new OpenSheet($"{systemAddress(teamId)}?v={system.Id}-{system.Version}", SheetOf(system, team, character), [.. TokenStates.For(team)])
            : throw TeamStore.NoCharacter());
    }

    /// <summary>Null when there is no such trait or character.</summary>
    public int? TraitOf(string characterId, string traitId) => System is { } system && TeamId is { } id
        ? _teams.Read(all => all.GetValueOrDefault(id) is { } team && team.Characters.Find(one => one.Id == characterId) is { } character
            ? SheetOf(system, team, character).Traits.TryGetValue(traitId, out int value) ? value : (int?)null
            : null)
        : null;

    public void SetTrait(string characterId, string traitId, int value) => Change(characterId, (character, system) =>
    {
        TraitGroup group = system.Traits.FirstOrDefault(group => group.Traits.Any(trait => trait.Id == traitId)) ?? throw Unknown();
        SheetValues sheet = ValuesOf(system, null, character);
        int wanted = Math.Clamp(value, group.Min, sheet.MaxOf(group, traitId));
        // What follows a formula keeps following it: only the difference is the player's.
        if (group.Traits.Find(trait => trait.Id == traitId) is { IsComputed: true } computed)
            Adjust(character, traitId, wanted - sheet.ComputedTrait(computed));
        else
            character.Traits[traitId] = wanted;
    });

    private static void Adjust(Character character, string id, int change)
    {
        if (change == 0)
            character.Adjustments.Remove(id);
        else
            character.Adjustments[id] = change;
    }

    public void SetKind(string characterId, string kindId) => Change(characterId, (character, system) =>
        character.Kind = system.Kinds?.Options.Find(kind => kind.Id == kindId)?.Id ?? throw Unknown());

    public void SetGauge(string characterId, string gaugeId, GaugeState state)
    {
        Action? told = null;
        Change(characterId, (character, system) =>
        {
            Gauge gauge = system.Gauges.FirstOrDefault(gauge => gauge.Id == gaugeId) ?? throw Unknown();
            SheetValues sheet = ValuesOf(system, null, character);
            GaugeState old = sheet.StateOf(gauge);
            string before = Tell(gauge, old);
            if (gauge.IsComputed && state.Max is { } max && max != old.Max)
            {
                Adjust(character, gaugeId, Math.Clamp(max, 1, gauge.Limit ?? MaxPoints) - sheet.ComputedMax(gauge));
                sheet = ValuesOf(system, null, character);
            }
            // The value is the one asked for, even when it was the former maximum.
            state = state with { Max = gauge.IsComputed ? null : state.Max, Fresh = state.Fresh || state.Value > old.Value };
            character.Gauges[gaugeId] = sheet.Complete(gauge, state);
            string after = Tell(gauge, character.Gauges[gaugeId]);
            if (before != after && _teams.Read(all => all.GetValueOrDefault(TeamId ?? "")?.Characters.Contains(character)) == true)
                told = () => _journal.Gauge(character, gauge, before, after);
        });
        told?.Invoke();
    }

    /// <summary>A blow: ticks the box of the wound that it causes, if it causes any, or takes points away.</summary>
    public void TakeDamage(string characterId, string damageId, int value)
    {
        (string teamId, SystemPack system) = SystemOf(characterId);
        DamageType damage = system.Damage?.Find(one => one.Id == damageId) ?? throw Unknown();
        value = Math.Clamp(value, 0, MaxPoints);
        Dictionary<string, int> gives = _teams.Read(all =>
        {
            Team team = all[teamId];
            SheetValues sheet = ValuesOf(system, team, team.Characters.Find(one => one.Id == characterId) ?? throw TeamStore.NoCharacter());
            int resists = damage.Resists?.Read(sheet) ?? 0;
            if (damage.Wounds is { } wounds)
                return wounds.FindLast(wound => value > resists + wound.Over) is { } wound ? new Dictionary<string, int> { [wound.Gauge] = 1 } : [];
            ScopeWith scope = new(sheet, new Dictionary<string, int> { [Names.Blow] = value, [Names.Resists] = resists });
            return damage.Gives!.ToDictionary(gift => gift.Key, gift => gift.Value.Read(scope));
        });
        foreach ((string gauge, int count) in gives)
            Give(characterId, system, gauge, count);
    }

    /// <summary>Adds points or ticks boxes, or takes them away. What no longer fits goes to the next gauge, when there is one.</summary>
    private void Give(string characterId, SystemPack system, string gaugeId, int count)
    {
        HashSet<string> full = [];
        for (string? id = gaugeId; id is not null && count != 0 && full.Add(id);)
        {
            Gauge gauge = system.Gauges.Find(one => one.Id == id)!;
            GaugeState now = _teams.Read(all =>
            {
                Character character = all.Values.SelectMany(team => team.Characters).FirstOrDefault(one => one.Id == characterId) ?? throw TeamStore.NoCharacter();
                return ValuesOf(system, null, character).StateOf(gauge);
            });
            int next = (int)Math.Clamp((long)now.Value + count, 0, now.Max ?? MaxPoints);
            if (next != now.Value)
                SetGauge(characterId, id, now with { Value = next });
            count = count > 0 ? count - (next - now.Value) : 0;
            id = gauge.Overflow;
        }
    }

    /// <summary>Points of the team being played, which anyone at the table may take or give.</summary>
    public void ChangeTeamGauge(string gaugeId, int change)
    {
        if (Require().TeamGauges?.Exists(gauge => gauge.Id == gaugeId) != true)
            throw Unknown();
        _teams.Update(RequireTeam(), team =>
            team.Gauges[gaugeId] = (int)Math.Clamp((long)team.Gauges.GetValueOrDefault(gaugeId) + change, 0, MaxTeamPoints));
        Changed?.Invoke();
    }

    private static Dictionary<string, int> SharedBy(Team team) => new(team.Gauges);

    /// <summary>Writes a line of a list, or adds it when it has no id.</summary>
    public void SetEntry(string characterId, string listId, SheetEntry entry) => Change(characterId, (character, system) =>
    {
        EntryList list = system.Lists?.Find(one => one.Id == listId) ?? throw Unknown();
        string name = Short(entry.Name);
        if (name.Length == 0)
            throw new CampaignException(Texts.Say($"Donne un nom à cette ligne."));
        Dictionary<string, string> values = [];
        foreach (EntryField field in list.Fields ?? [])
        {
            string value = Short(entry.Values.GetValueOrDefault(field.Id) ?? "");
            if (field.Type is EntryFieldType.Number or EntryFieldType.Boxes)
                value = int.TryParse(value, out int number) && number > 0 ? $"{Math.Min(number, field.Max ?? 10_000)}" : "";
            else if (field.Type == EntryFieldType.Trait && !system.Traits.Any(group => field.From!.Contains(group.Id) && group.Traits.Any(trait => trait.Id == value)))
                value = "";
            if (value.Length > 0)
                values[field.Id] = value;
        }

        if (!character.Lists.TryGetValue(listId, out List<SheetEntry>? entries))
            character.Lists[listId] = entries = [];
        if (entry.Id.Length == 0)
        {
            if (entries.Count >= MaxEntries)
                throw new CampaignException(Texts.Say($"Cette liste est pleine."));
            entries.Add(new SheetEntry(Guid.NewGuid().ToString("N"), name, values));
            return;
        }
        int index = entries.FindIndex(one => one.Id == entry.Id);
        if (index < 0)
            throw Unknown();
        entries[index] = new SheetEntry(entry.Id, name, values);
    });

    public void RemoveEntry(string characterId, string listId, string entryId) =>
        Change(characterId, (character, _) => character.Lists.GetValueOrDefault(listId)?.RemoveAll(one => one.Id == entryId));

    private static string Short(string text) => text.Trim() is { Length: > MaxEntryText } tooLong ? tooLong[..MaxEntryText] : text.Trim();

    /// <summary>The roll appears on the phone of those who play them.</summary>
    /// <param name="difficulty">In the terms of the dice: a total to reach, a degree of success, or a number of hits. Null when any result will do.</param>
    /// <param name="hidden">Whether the players never learn the difficulty.</param>
    public void Ask(IReadOnlyList<string> characterIds, string rollId, int? difficulty, bool hidden)
    {
        _ = RollOf(Require(), rollId);
        foreach (string id in characterIds)
            _asked[id] = (rollId, difficulty, hidden);
        Changed?.Invoke();
    }

    public void CancelAsk(string characterId)
    {
        _asked.TryRemove(characterId, out _);
        Changed?.Invoke();
    }

    /// <summary>Only when that roll is the one they wait for.</summary>
    public void CancelAsk(string characterId, string rollId)
    {
        if (_asked.TryGetValue(characterId, out (string RollId, int?, bool) asked) && asked.RollId == rollId)
            CancelAsk(characterId);
    }

    /// <summary>What the player sees before the throw, with the values that go together.</summary>
    public Prepared Prepare(Person person, RollRequest request)
    {
        SystemPack system = Require();
        (Team team, Character character) = PlayedBy(person);
        AskedRoll? asked = AskOf(system, character.Id);
        return _teams.Read(_ => new DiceRoll(
            system, ValuesOf(system, team, character), InputOf(system, team, character, request, asked?.RollId == request.RollId ? asked.Difficulty : null)).Prepare());
    }

    /// <summary>The same for the game master, who throws without any sheet.</summary>
    /// <param name="score">The bonus, the score or the number of dice.</param>
    public Prepared PrepareInSecret(string diceId, int score, Chosen chosen)
    {
        SystemPack system = Require();
        return new DiceRoll(system, new SheetValues(system, Written.Empty), SecretOf(system, diceId, score, chosen)).Prepare();
    }

    public RollAnswer Roll(Person person, RollRequest request)
    {
        SystemPack system = Require();
        (Team team, Character character) = PlayedBy(person);
        LastRoll? last = null;
        if (request.Again)
        {
            last = _last.GetValueOrDefault(character.Id) ?? throw Unknown();
            request = last.Request with { Typed = request.Typed, Price = request.Price };
        }
        Roll roll = RollOf(system, request.RollId);
        DiceMethod dice = system.Dice[roll.Dice];
        Rethrow? rethrow = last is null ? null : dice.Rethrow ?? throw Unknown();
        string? price = rethrow is null ? null : request.Price ?? rethrow.With;
        TeamGauge? shared = price == rethrow?.With ? null
            : system.TeamGauges?.Find(gauge => gauge.Id == price && gauge.StandsFor == rethrow!.With) ?? throw Unknown();

        bool wasAsked = _asked.TryGetValue(character.Id, out (string RollId, int? Difficulty, bool Hidden) asked) && asked.RollId == roll.Id && last is null;
        int? difficulty = wasAsked ? asked.Difficulty : last?.Difficulty;
        bool hidden = wasAsked ? asked.Hidden : last?.Hidden ?? false;
        (RollResult? result, NeededDie? next) = _teams.Read(_ =>
        {
            SheetValues sheet = ValuesOf(system, team, character);
            if (price is not null && sheet.Value(price) < rethrow!.Cost)
                throw new CampaignException(Texts.Say($"Il ne reste plus de points pour relancer."));
            return new DiceRoll(system, sheet, InputOf(system, team, character, request, difficulty), last?.Result).Throw(request.Typed);
        });
        if (result is null)
            return new RollAnswer(null, next);

        if (wasAsked)
            _asked.TryRemove(character.Id, out _);
        if (shared is not null)
            ChangeTeamGauge(shared.Id, -rethrow!.Cost);
        else if (price is not null)
            Give(character.Id, system, price, -rethrow!.Cost);
        if (dice.Rethrow is not null)
            _last[character.Id] = new LastRoll(request, difficulty, hidden, result);
        // A generic roll is better told by what was picked.
        string[] picked = [.. request.Picks.Where((_, index) => IsChoice(system, roll.Add[index])).Select(id => NameOf(system, id))];
        string name = picked.Length > 0 ? string.Join(", ", picked) : $"{roll.Name}";
        JournalEntry entry = _journal.Roll(character.Name, name, result.Reading with { ExpectedHidden = hidden }, secret: false);
        foreach ((string gauge, int count) in result.Since(last?.Result))
        {
            if (system.TeamGauges?.Exists(one => one.Id == gauge) == true)
                ChangeTeamGauge(gauge, count);
            else
                Give(character.Id, system, gauge, count);
        }
        Rolled?.Invoke(character.Id, roll.Id, result.Reading);
        return new RollAnswer(entry with { Reading = entry.Reading.ForPlayers() }, null);
    }

    /// <summary>The character that someone plays now, in the team being played.</summary>
    private (Team Team, Character Character) PlayedBy(Person person)
    {
        string id = CharacterOf(person);
        string teamId = RequireTeam();
        return _teams.Read(all => all.GetValueOrDefault(teamId) is { } team && team.Characters.Find(one => one.Id == id) is { } character
            ? (team, character)
            : throw TeamStore.NoCharacter());
    }

    private static RollInput InputOf(SystemPack system, Team team, Character character, RollRequest request, int? difficulty)
    {
        Roll roll = RollOf(system, request.RollId);
        if (request.Picks.Count != roll.Add.Count || request.Picks.Where((id, index) => !roll.Add[index].From.Any(from => Offers(system, from, id))).Any())
            throw Unknown();
        SheetValues sheet = ValuesOf(system, team, character);
        int? limit = roll.Limit is not { } limited || request.Limit is not { } chosen ? null
            : Offers(system, limited, chosen) ? sheet.TraitOf(chosen) : throw Unknown();
        return new RollInput(
            system.Dice[roll.Dice], roll, request.Picks.Sum(id => (int)sheet.Value(id)), request.Picks, limit, difficulty, request.Chosen, ListsOf(system, character));
    }

    private static RollInput SecretOf(SystemPack system, string diceId, int score, Chosen chosen) => new(
        system.Dice.GetValueOrDefault(diceId) ?? throw Unknown(), null, Math.Clamp(score, -1000, 1000), [], null, null, chosen,
        new Dictionary<string, IReadOnlyList<SheetEntry>>());

    /// <summary>A roll of the game master, that nobody else hears about.</summary>
    /// <param name="score">The bonus, the score or the number of dice.</param>
    public JournalEntry RollInSecret(string diceId, int score, Chosen? chosen = null) =>
        _journal.Roll(Texts.Say($"MJ"), Texts.Say($"Jet secret"), ThrowAlone(Require(), diceId, score, chosen), secret: true);

    /// <summary>Dice thrown for someone who has no sheet.</summary>
    public static Reading ThrowAlone(SystemPack system, string diceId, int score, Chosen? chosen = null) =>
        new DiceRoll(system, new SheetValues(system, Written.Empty), SecretOf(system, diceId, score, chosen ?? new Chosen())).Throw(null).Result!.Reading;

    private sealed record LastRoll(RollRequest Request, int? Difficulty, bool Hidden, RollResult Result);

    private IReadOnlyList<OwnMedias> OwnOf(IEnumerable<Team> teams, Person person) =>
        [.. teams.OrderBy(team => team.Name, StringComparer.OrdinalIgnoreCase).SelectMany(team => team.Characters
            .Where(one => _teams.Owns(TeamStore.RefOf(person), one))
            .Select(one => new OwnMedias(one.Id, one.Name, team.Name, ShownMedia.Of(team, one))))];

    private string RequireTeam() => TeamId ?? throw new CampaignException(Texts.Say($"Aucune équipe ne joue en ce moment."));

    private static CampaignException Unknown() => new(Texts.Say($"La fiche a changé. Réessaie."));

    private SystemPack Require() => System ?? throw new CampaignException(
        Texts.Say($"Cette campagne n'a pas de système de jeu. Choisis-en un dans l'atelier, puis installe-la de nouveau."));

    private static Roll RollOf(SystemPack system, string id) => system.Rolls.FirstOrDefault(roll => roll.Id == id) ?? throw Unknown();

    private static bool Offers(SystemPack system, string from, string id) =>
        from == id ? system.Traits.All(group => group.Id != id)
            : system.Traits.Any(group => group.Id == from && group.Traits.Any(trait => trait.Id == id));

    private static bool IsChoice(SystemPack system, RollPart part) => part.From.Any(from => system.Traits.Any(group => group.Id == from));

    private static string NameOf(SystemPack system, string id) =>
        $"{system.AllTraits.FirstOrDefault(trait => trait.Id == id)?.Name ?? system.Gauges.First(gauge => gauge.Id == id).Name}";

    private AskedRoll? AskOf(SystemPack? system, string characterId) =>
        _asked.TryGetValue(characterId, out (string RollId, int? Difficulty, bool Hidden) asked)
            && system?.Rolls.FirstOrDefault(roll => roll.Id == asked.RollId) is { } waiting
                ? new AskedRoll(waiting.Id, $"{waiting.Name}", asked.Hidden || system.Dice[waiting.Dice].Difficulty?.Told != true ? null : asked.Difficulty)
                : null;

    private CharacterSheet SheetOf(SystemPack system, Team team, Character character)
    {
        SheetValues values = ValuesOf(system, team, character);
        return new CharacterSheet(
            character.Id, character.Name, character.Role, _teams.PlayersOf(character), values.Traits, values.Gauges, values.Penalty,
            AskOf(system, character.Id), ShownMedia.Of(team, character), ListsOf(system, character), TokenStates.Of(team, character), values.Kind?.Id,
            (system.Damage ?? []).ToDictionary(damage => damage.Id, damage => damage.Resists?.Read(values) ?? 0),
            [.. (system.Rules ?? []).Where(rule => rule.For is null && rule.When?.Holds(values) != false).Select(rule => rule.Name.Fill(formula => formula.Read(values)))]);
    }

    private static Dictionary<string, IReadOnlyList<SheetEntry>> ListsOf(SystemPack system, Character character) =>
        (system.Lists ?? []).ToDictionary(list => list.Id, list => (IReadOnlyList<SheetEntry>)[.. character.Lists.GetValueOrDefault(list.Id) ?? []]);

    /// <param name="team">Null when its points do not matter.</param>
    private static SheetValues ValuesOf(SystemPack system, Team? team, Character character) => new(
        system, new Written(character.Kind, character.Traits, character.Gauges, character.Adjustments, team?.Gauges ?? []));

    /// <summary>A state in words, for the journal.</summary>
    private static string Tell(Gauge gauge, GaugeState state) => gauge.Type switch
    {
        GaugeType.Levels => $"{gauge.Levels![state.Value].Name}",
        GaugeType.Wounds => string.Join(", ", gauge.Levels!.Select((level, i) => (level.Name, Count: state.Counts![i]))
            .Where(wound => wound.Count > 0).Select(wound => $"{wound.Count} {wound.Name}")) is { Length: > 0 } wounds ? wounds : "0",
        _ when state.Max is null => $"{state.Value}",
        _ => $"{state.Value} / {state.Max}",
    };

    private void Change(string characterId, Action<Character, SystemPack> change)
    {
        (string teamId, SystemPack system) = SystemOf(characterId);
        _teams.Update(teamId, team =>
            change(team.Characters.Find(one => one.Id == characterId) ?? throw TeamStore.NoCharacter(), system));
        Changed?.Invoke();
    }

    /// <summary>The rules of the game being played, or else those that the table knows for this team.</summary>
    private (string TeamId, SystemPack System) SystemOf(string characterId)
    {
        (string Id, string Game) team = _teams.Read(all => all.Values
            .Where(team => team.Characters.Exists(one => one.Id == characterId)).Select(team => (team.Id, team.Game)).FirstOrDefault());
        if (team.Id is null)
            throw TeamStore.NoCharacter();
        return (team.Id, team.Id == TeamId ? Require() : _table.SystemOf(team.Game) ?? throw new CampaignException(
            Texts.Say($"Installe une campagne de ce jeu pour ouvrir les fiches.")));
    }

    /// <summary>What was asked in one game does not follow into the next.</summary>
    private void OnTableChanged()
    {
        ActiveGame? game = _settings.Read(s => s.Active);
        if (game != _game)
        {
            _game = game;
            _asked.Clear();
            _last.Clear();
            _voices.Reset();
        }
        Changed?.Invoke();
    }
}
