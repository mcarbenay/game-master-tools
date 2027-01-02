using System.Security.Cryptography;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.People;
using GameMaster.Server.Table;

namespace GameMaster.Server.Tricks;

/// <summary>A match of a game of tricks.</summary>
public abstract class TrickTable<TMatch>(SettingsStore settings, TableService table, PeopleStore people) : MatchTable<TMatch>(settings, table)
    where TMatch : class, ITrickMatch<TMatch>
{
    /// <summary>Null for someone who has no cards.</summary>
    public OwnHand? HandOf(Person? person) => person is null ? null : Match?.HandOf(person.Id);

    /// <summary>For a phone that does not answer, without showing any card to the game master.</summary>
    public void Skip(Person person, int step) => Change(step, match => person.GameMaster ? match.PlayAlone() : throw NotYou(match));

    public void Next(Person person, int step) => Change(step, match => person.GameMaster || match.Players.Any(player => player.Id == person.Id)
        ? match.Next(Shuffled())
        : throw new CampaignException(Texts.Say($"Tu ne joues pas cette partie.")));

    /// <param name="personIds">In the order of the seats.</param>
    protected void Start(string game, IReadOnlyList<string> personIds, int min, int max, Func<IReadOnlyList<(string, string)>, int, IReadOnlyList<string>, TMatch> start)
    {
        Person[] players = [.. people.Among(personIds)];
        if (players.Length < min || players.Length > max)
        {
            throw new CampaignException(min == max
                ? Texts.Say($"Il faut {min} joueurs.")
                : Texts.Say($"Il faut de {min} à {max} joueurs."));
        }
        TMatch match = start([.. players.Select(person => (person.Id, person.Name))], RandomNumberGenerator.GetInt32(players.Length), Shuffled());
        Launch(game, match);
    }

    protected void Play(Person person, int step, Func<TMatch, TMatch> play) =>
        Change(step, match => match.Current?.Id == person.Id ? play(match) : throw NotYou(match));

    private static string[] Shuffled()
    {
        string[] deck = TMatch.Pack;
        RandomNumberGenerator.Shuffle<string>(deck);
        return deck;
    }

    private static CampaignException NotYou(TMatch match) => new(match.Current is { } current
        ? Texts.Say($"C'est à {current.Name} de jouer.")
        : Texts.Say($"La donne est finie."));
}
