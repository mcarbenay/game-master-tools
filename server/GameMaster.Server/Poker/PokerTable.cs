using System.Security.Cryptography;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.People;
using GameMaster.Server.Table;

namespace GameMaster.Server.Poker;

/// <summary>The match being played. It is kept with the settings: a table that restarts finds it again.</summary>
public sealed class PokerTable(SettingsStore settings, TableService table, PeopleStore people)
{
    public event Action? Changed;

    /// <summary>Null unless the table plays this game.</summary>
    public PokerState? State => settings.Read(s => s.Poker) is { } match ? PokerState.Of(match) : null;

    /// <summary>Null for someone who has no cards.</summary>
    public OwnCards? CardsOf(Person? person) =>
        settings.Read(s => s.Poker) is { } match && match.Seats.FirstOrDefault(seat => seat.Id == person?.Id) is { Cards.Count: > 0 } seat
            ? new OwnCards(match.Hand, seat.Cards, match.Board.Count >= 3 ? PokerHand.Best([.. seat.Cards, .. match.Board]).Rank : null)
            : null;

    /// <param name="personIds">In the order of the seats.</param>
    /// <param name="doubleEvery">Hands between two rises of the blinds, or 0.</param>
    public void Start(IReadOnlyList<string> personIds, int stack, int doubleEvery)
    {
        Person[] players = [.. people.Among(personIds)];
        if (players.Length is < PokerMatch.MinPlayers or > PokerMatch.MaxPlayers)
            throw new CampaignException(Texts.Say($"Il faut de {PokerMatch.MinPlayers} à {PokerMatch.MaxPlayers} joueurs."));
        if (!PokerMatch.Stacks.Contains(stack) || doubleEvery is < 0 or > 100)
            throw new CampaignException(Texts.Say($"Cette mise n'est pas possible."));
        PokerMatch match = PokerMatch.Start(
            [.. players.Select(person => (person.Id, person.Name))], stack, doubleEvery, RandomNumberGenerator.GetInt32(players.Length), Shuffled());
        table.LaunchBoardGame(ActiveGame.Poker, s => s.Poker = match);
        Changed?.Invoke();
    }

    public void Fold(Person person, int step) => Play(person, step, match => match.Fold());
    public void Call(Person person, int step) => Play(person, step, match => match.Call());
    public void Raise(Person person, int step, int to) => Play(person, step, match => match.Raise(to));

    /// <summary>For a phone that does not answer: the game master checks, or else folds, without seeing any card.</summary>
    public void Skip(Person person, int step) => Change(step, match => person.GameMaster
        ? match.ToCall == 0 ? match.Call() : match.Fold()
        : throw NotYou(match));

    public void Show(Person person, int step) => Change(step, match => match.Show(person.Id));
    public void NextHand(Person person, int step) => Change(step, match => Seated(match, person).NextHand(Shuffled()));
    public void PlayAgain(Person person, int step) => Change(step, match => Seated(match, person).Again(Shuffled()));

    private static string[] Shuffled()
    {
        string[] deck = PokerHand.Deck;
        RandomNumberGenerator.Shuffle<string>(deck);
        return deck;
    }

    private static PokerMatch Seated(PokerMatch match, Person person) =>
        person.GameMaster || match.Seats.Any(seat => seat.Id == person.Id)
            ? match
            : throw new CampaignException(Texts.Say($"Tu ne joues pas cette partie."));

    private static CampaignException NotYou(PokerMatch match) => new(match.Current is { } current
        ? Texts.Say($"C'est à {current.Name} de jouer.")
        : Texts.Say($"La main est finie."));

    private void Play(Person person, int step, Func<PokerMatch, PokerMatch> play) =>
        Change(step, match => match.Current?.Id == person.Id ? play(match) : throw NotYou(match));

    private void Change(int step, Func<PokerMatch, PokerMatch> change)
    {
        bool changed = false;
        settings.Update(s =>
        {
            PokerMatch match = s.Poker ?? throw new CampaignException(Texts.Say($"La partie est finie."));
            // Pressed twice, or too late.
            if (match.Step != step)
                return;
            s.Poker = change(match);
            changed = true;
        });
        if (changed)
            Changed?.Invoke();
    }
}
