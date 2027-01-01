using System.Collections.Concurrent;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Table;

namespace GameMaster.Server.Characters;

/// <summary>The characters of the campaign being played, and the rolls made for them.</summary>
public sealed class CharacterTable
{
    public const string SystemAddress = "/room/system";
    private const int MaxNameLength = 60;
    private const int MaxJournal = 50;

    private readonly SettingsStore _settings;
    private readonly TableService _table;
    private readonly PeopleStore _people;
    private readonly Lock _lock = new();
    private readonly List<JournalEntry> _journal = [];
    private readonly ConcurrentDictionary<string, (string RollId, int Difficulty)> _asked = [];
    private ActiveGame? _game;

    public CharacterTable(SettingsStore settings, TableService table, PeopleStore people)
    {
        _settings = settings;
        _table = table;
        _people = people;
        _game = settings.Read(s => s.Active);
        table.Changed += OnTableChanged;
    }

    public event Action? Changed;

    public SystemPack? System => _table.Playing?.System;

    private string? Address => _table.Playing is { System: { } system } content
        ? $"{SystemAddress}?v={system.Id}-{system.Version}-{content.ExportedAt.ToUnixTimeSeconds()}"
        : null;

    public CharactersState State
    {
        get
        {
            lock (_lock)
                return new CharactersState(Address, [.. Players.Select(SheetOf).OfType<CharacterSheet>()], [.. _journal]);
        }
    }

    public IReadOnlyList<PublicRoll> LastRolls
    {
        get
        {
            lock (_lock)
            {
                return [.. _journal.Where(entry => !entry.Secret).Take(5).Select(entry => new PublicRoll(
                    entry.Id, entry.Who, entry.Roll, entry.Reading.Total, entry.Reading.Verdict, entry.Reading.Tone))];
            }
        }
    }

    public SheetState SheetFor(Person? person) => new(Address, person is { GameMaster: false } ? SheetOf(person) : null);

    public void Rename(string personId, string name)
    {
        string clean = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (clean.Length > MaxNameLength)
            throw new CampaignException(Texts.Say($"Ce nom est trop long ({MaxNameLength} lettres au plus)."));
        Change(personId, (character, _) => character.Name = clean);
    }

    public void SetTrait(string personId, string traitId, int value) => Change(personId, (character, system) =>
    {
        TraitGroup group = system.Traits.FirstOrDefault(group => group.Traits.Any(trait => trait.Id == traitId)) ?? throw Unknown();
        character.Traits[traitId] = Math.Clamp(value, group.Min, group.Max);
    });

    public void SetGauge(string personId, string gaugeId, GaugeState state) => Change(personId, (character, system) =>
    {
        Gauge gauge = system.Gauges.FirstOrDefault(gauge => gauge.Id == gaugeId) ?? throw Unknown();
        character.Gauges[gaugeId] = Complete(gauge, state);
    });

    /// <summary>The roll appears on the phone of each of them.</summary>
    /// <param name="difficulty">In the terms of the dice: a total to reach, a degree of success, or a number of hits.</param>
    public void Ask(IReadOnlyList<string> personIds, string rollId, int difficulty)
    {
        _ = RollOf(Require(), rollId);
        foreach (Person person in Players.Where(person => personIds.Contains(person.Id)))
            _asked[person.Id] = (rollId, difficulty);
        Changed?.Invoke();
    }

    public void CancelAsk(string personId)
    {
        _asked.TryRemove(personId, out _);
        Changed?.Invoke();
    }

    public RollAnswer Roll(Person person, RollRequest request)
    {
        SystemPack system = Require();
        Roll roll = RollOf(system, request.RollId);
        CharacterSheet sheet = SheetOf(person) ?? throw Unknown();
        if (request.Picks.Count != roll.Add.Count || request.Picks.Where((id, index) => !roll.Add[index].From.Any(from => Offers(system, from, id))).Any())
            throw Unknown();
        int? limit = null;
        if (roll.Limit is { } from && request.Limit is { } chosen)
            limit = Offers(system, from, chosen) ? sheet.Traits[chosen] : throw Unknown();

        DiceMethod dice = system.Dice[roll.Dice];
        int score = request.Picks.Sum(id => sheet.Traits.TryGetValue(id, out int value) ? value : sheet.Gauges[id].Value);
        if (dice.Method != ReadingMethod.Under)
            score += sheet.Penalty;
        bool wasAsked = _asked.TryGetValue(person.Id, out (string RollId, int Difficulty) asked) && asked.RollId == roll.Id;
        (Reading? reading, NeededDie? next) = Dice.Throw(
            dice, score, roll.Divide, limit, wasAsked ? asked.Difficulty : null, request.Options, request.Typed);
        if (reading is null)
            return new RollAnswer(null, next);

        if (wasAsked)
            _asked.TryRemove(person.Id, out _);
        // A generic roll is better told by what was picked.
        string[] picked = [.. request.Picks.Where((_, index) => IsChoice(system, roll.Add[index])).Select(id => NameOf(system, id))];
        string name = picked.Length > 0 ? string.Join(", ", picked) : $"{roll.Name}";
        return new RollAnswer(Write(sheet.Name.Length > 0 ? sheet.Name : person.Name, name, reading, secret: false), null);
    }

    /// <summary>A roll of the game master, that nobody else hears about.</summary>
    /// <param name="score">The bonus, the score or the number of dice.</param>
    public JournalEntry RollInSecret(string diceId, int score)
    {
        DiceMethod dice = Require().Dice.GetValueOrDefault(diceId) ?? throw Unknown();
        (Reading? reading, _) = Dice.Throw(dice, Math.Clamp(score, -1000, 1000), 1, null, null, new RollOptions(), null);
        return Write(Texts.Say($"MJ"), Texts.Say($"Jet secret"), reading!, secret: true);
    }

    private IEnumerable<Person> Players => _people.All.Where(person => !person.GameMaster);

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

    private JournalEntry Write(string who, string roll, Reading reading, bool secret)
    {
        JournalEntry entry = new(Guid.NewGuid().ToString("N"), who, roll, reading, secret);
        lock (_lock)
        {
            _journal.Insert(0, entry);
            if (_journal.Count > MaxJournal)
                _journal.RemoveAt(MaxJournal);
        }
        Changed?.Invoke();
        return entry;
    }

    private CharacterSheet? SheetOf(Person person)
    {
        if (_table.Playing is not { System: { } system } content)
            return null;
        (string name, Dictionary<string, int> traits, Dictionary<string, GaugeState> gauges) = _settings.Read(s =>
        {
            Character? character = s.Progress.GetValueOrDefault(content.Campaign.Id)?.Characters.GetValueOrDefault(person.Id);
            return (character?.Name ?? "", new Dictionary<string, int>(character?.Traits ?? []), new Dictionary<string, GaugeState>(character?.Gauges ?? []));
        });
        Dictionary<string, int> allTraits = [];
        foreach (TraitGroup group in system.Traits)
        {
            foreach (Trait trait in group.Traits)
                allTraits[trait.Id] = Math.Clamp(traits.GetValueOrDefault(trait.Id, trait.Start ?? group.Start), group.Min, group.Max);
        }
        Dictionary<string, GaugeState> allGauges = system.Gauges.ToDictionary(
            gauge => gauge.Id, gauge => Complete(gauge, gauges.GetValueOrDefault(gauge.Id) ?? new GaugeState(gauge.Start)));
        AskedRoll? ask = _asked.TryGetValue(person.Id, out (string RollId, int Difficulty) asked)
            && system.Rolls.FirstOrDefault(roll => roll.Id == asked.RollId) is { } waiting
                ? new AskedRoll(waiting.Id, $"{waiting.Name}")
                : null;
        return new CharacterSheet(
            person.Id, person.Name, name, allTraits, allGauges, system.Gauges.Sum(gauge => PenaltyOf(gauge, allGauges[gauge.Id])), ask);
    }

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

    private void Change(string personId, Action<Character, SystemPack> change)
    {
        SystemPack system = Require();
        string campaignId = _table.Playing!.Campaign.Id;
        if (Players.All(person => person.Id != personId))
            throw Unknown();
        _settings.Update(s =>
        {
            if (!s.Progress.TryGetValue(campaignId, out CampaignProgress? progress))
                s.Progress[campaignId] = progress = new CampaignProgress();
            if (!progress.Characters.TryGetValue(personId, out Character? character))
                progress.Characters[personId] = character = new Character();
            change(character, system);
        });
        Changed?.Invoke();
    }

    /// <summary>The rolls of one game do not follow into the next.</summary>
    private void OnTableChanged()
    {
        ActiveGame? game = _settings.Read(s => s.Active);
        if (game != _game)
        {
            _game = game;
            _asked.Clear();
            lock (_lock)
                _journal.Clear();
        }
        Changed?.Invoke();
    }
}
