using System.Collections.Concurrent;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using GameMaster.Server.Teams;

namespace GameMaster.Server.Characters;

/// <summary>The characters of the campaign being played, and the rolls made for them.</summary>
public sealed class CharacterTable
{
    public const string SystemAddress = "/room/system";
    private const int MaxJournal = 50;
    private const int MaxEntries = 100;
    private const int MaxEntryText = 500;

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
        _voices.State);

    public IReadOnlyList<PublicRoll> LastRolls => [.. _journal.Rolls(MaxLastRolls, withSecrets: false).Select(entry => new PublicRoll(
        entry.Id, entry.Who, entry.Roll, entry.Reading.Total, entry.Reading.Verdict, entry.Reading.Tone, entry.Reading.Dice, entry.Reading.ForPlayers().Expected, entry.Age, entry.Reading.Thrown))];

    public SheetState SheetFor(Person? person)
    {
        SystemPack? system = System;
        SheetState none = new(Address, null, [], null, _journal.Version, [], new PlayerVoices(false, 0),
            person is null or { GameMaster: true } ? [] : _teams.Read(all => OwnOf(all.Values, person)));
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
                none.Mine);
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
        character.Traits[traitId] = Math.Clamp(value, group.Min, group.Max);
    });

    public void SetGauge(string characterId, string gaugeId, GaugeState state)
    {
        Action? told = null;
        Change(characterId, (character, system) =>
        {
            Gauge gauge = system.Gauges.FirstOrDefault(gauge => gauge.Id == gaugeId) ?? throw Unknown();
            string before = Tell(gauge, Complete(gauge, character.Gauges.GetValueOrDefault(gaugeId) ?? new GaugeState(gauge.Start)));
            character.Gauges[gaugeId] = Complete(gauge, state);
            string after = Tell(gauge, character.Gauges[gaugeId]);
            if (before != after && _teams.Read(all => all.GetValueOrDefault(TeamId ?? "")?.Characters.Contains(character)) == true)
                told = () => _journal.Gauge(character, gauge, before, after);
        });
        told?.Invoke();
    }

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
            if (field.Type == EntryFieldType.Number)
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

    public RollAnswer Roll(Person person, RollRequest request)
    {
        SystemPack system = Require();
        CharacterSheet sheet = SheetFor(person).Sheet ?? throw Unknown();
        LastRoll? last = null;
        if (request.Again)
        {
            last = _last.GetValueOrDefault(sheet.Id) ?? throw Unknown();
            request = last.Request with { Typed = request.Typed };
        }
        Roll roll = RollOf(system, request.RollId);
        if (request.Picks.Count != roll.Add.Count || request.Picks.Where((id, index) => !roll.Add[index].From.Any(from => Offers(system, from, id))).Any())
            throw Unknown();
        int? limit = null;
        if (roll.Limit is { } from && request.Limit is { } chosen)
            limit = Offers(system, from, chosen) ? sheet.Traits[chosen] : throw Unknown();

        DiceMethod dice = system.Dice[roll.Dice];
        int score = request.Picks.Sum(id => sheet.Traits.TryGetValue(id, out int value) ? value : sheet.Gauges[id].Value);
        if (dice.Method != ReadingMethod.Under)
            score += sheet.Penalty;
        string? price = last is null ? null : dice.RerollWith ?? throw Unknown();
        if (price is not null && sheet.Gauges[price].Value < 1)
            throw new CampaignException(Texts.Say($"Il ne reste plus de points pour relancer."));
        bool wasAsked = _asked.TryGetValue(sheet.Id, out (string RollId, int? Difficulty, bool Hidden) asked) && asked.RollId == roll.Id && last is null;
        int? difficulty = wasAsked ? asked.Difficulty : last?.Difficulty;
        bool hidden = wasAsked ? asked.Hidden : last?.Hidden ?? false;
        (Reading? reading, NeededDie? next) = Dice.Throw(
            dice, score, roll.Divide, limit, difficulty, request.Options, request.Typed, last?.Complications);
        if (reading is null)
            return new RollAnswer(null, next);

        if (wasAsked)
            _asked.TryRemove(sheet.Id, out _);
        if (price is not null)
            SetGauge(sheet.Id, price, sheet.Gauges[price] with { Value = sheet.Gauges[price].Value - 1 });
        if (dice.RerollWith is not null)
            _last[sheet.Id] = new LastRoll(request, difficulty, hidden, reading.Complications);
        // A generic roll is better told by what was picked.
        string[] picked = [.. request.Picks.Where((_, index) => IsChoice(system, roll.Add[index])).Select(id => NameOf(system, id))];
        string name = picked.Length > 0 ? string.Join(", ", picked) : $"{roll.Name}";
        JournalEntry entry = _journal.Roll(sheet.Name, name, reading with { ExpectedHidden = hidden }, secret: false);
        Rolled?.Invoke(sheet.Id, roll.Id, reading);
        return new RollAnswer(entry with { Reading = entry.Reading.ForPlayers() }, null);
    }

    /// <summary>A roll of the game master, that nobody else hears about.</summary>
    /// <param name="score">The bonus, the score or the number of dice.</param>
    public JournalEntry RollInSecret(string diceId, int score, RollOptions? options = null)
    {
        DiceMethod dice = Require().Dice.GetValueOrDefault(diceId) ?? throw Unknown();
        (Reading? reading, _) = Dice.Throw(dice, Math.Clamp(score, -1000, 1000), 1, null, null, options ?? new RollOptions(), null);
        return _journal.Roll(Texts.Say($"MJ"), Texts.Say($"Jet secret"), reading!, secret: true);
    }

    private sealed record LastRoll(RollRequest Request, int? Difficulty, bool Hidden, int Complications);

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
                ? new AskedRoll(waiting.Id, $"{waiting.Name}", asked.Hidden || system.Dice[waiting.Dice].Risk is null ? null : asked.Difficulty)
                : null;

    private CharacterSheet SheetOf(SystemPack system, Team team, Character character)
    {
        Dictionary<string, int> allTraits = [];
        foreach (TraitGroup group in system.Traits)
        {
            foreach (Trait trait in group.Traits)
                allTraits[trait.Id] = Math.Clamp(character.Traits.GetValueOrDefault(trait.Id, trait.Start ?? group.Start), group.Min, group.Max);
        }
        Dictionary<string, GaugeState> allGauges = system.Gauges.ToDictionary(
            gauge => gauge.Id, gauge => Complete(gauge, character.Gauges.GetValueOrDefault(gauge.Id) ?? new GaugeState(gauge.Start)));
        return new CharacterSheet(
            character.Id, character.Name, character.Role, _teams.PlayersOf(character), allTraits, allGauges,
            system.Gauges.Sum(gauge => PenaltyOf(gauge, allGauges[gauge.Id])), AskOf(system, character.Id),
            ShownMedia.Of(team, character),
            (system.Lists ?? []).ToDictionary(list => list.Id, list => (IReadOnlyList<SheetEntry>)[.. character.Lists.GetValueOrDefault(list.Id) ?? []]),
            TokenStates.Of(team, character));
    }

    /// <summary>A state in words, for the journal.</summary>
    private static string Tell(Gauge gauge, GaugeState state) => gauge.Type switch
    {
        GaugeType.Levels => $"{gauge.Levels![state.Value].Name}",
        GaugeType.Wounds => string.Join(", ", gauge.Levels!.Select((level, i) => (level.Name, Count: state.Counts![i]))
            .Where(wound => wound.Count > 0).Select(wound => $"{wound.Count} {wound.Name}")) is { Length: > 0 } wounds ? wounds : "0",
        _ => $"{state.Value} / {state.Max}",
    };

    /// <summary>Also fits what an older version of the pack left there.</summary>
    private static GaugeState Complete(Gauge gauge, GaugeState state)
    {
        int levels = gauge.Levels?.Count ?? 0;
        switch (gauge.Type)
        {
            case GaugeType.Levels:
                return new GaugeState(Math.Clamp(state.Value, 0, levels - 1));
            case GaugeType.Wounds:
                return new GaugeState(0, null, [.. Enumerable.Range(0, levels).Select(i => Math.Clamp(state.Counts?.ElementAtOrDefault(i) ?? 0, 0, 99))]);
            default:
                int max = Math.Clamp(state.Max ?? gauge.Max!.Value, 1, 10_000);
                return new GaugeState(Math.Clamp(state.Value, 0, max), max);
        }
    }

    private static int PenaltyOf(Gauge gauge, GaugeState state) => gauge.Type switch
    {
        GaugeType.Levels => gauge.Levels![state.Value].Penalty,
        GaugeType.Wounds => gauge.Levels!.Select((level, i) => level.Penalty * state.Counts![i]).Sum(),
        GaugeType.Boxes when gauge.PenaltyEvery is { } every => -(state.Value / every),
        _ => 0,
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
