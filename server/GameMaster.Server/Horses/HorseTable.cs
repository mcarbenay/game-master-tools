using System.Security.Cryptography;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.People;
using GameMaster.Server.Table;

namespace GameMaster.Server.Horses;

public sealed class HorseTable(SettingsStore settings, TableService table, PeopleStore people) : MatchTable<HorseMatch>(settings, table)
{
    public HorseState? State => Match is { } match ? HorseState.Of(match) : null;

    /// <param name="personIds">In the order of their turns.</param>
    public void Start(IReadOnlyList<string> personIds, int horses, bool quick)
    {
        Person[] players = [.. people.Among(personIds)];
        if (players.Length is < HorseMatch.MinPlayers or > HorseMatch.MaxPlayers)
            throw new CampaignException(Texts.Say($"Il faut de {HorseMatch.MinPlayers} à {HorseMatch.MaxPlayers} joueurs."));
        if (horses is < 1 or > HorseMatch.MaxHorses)
            throw new CampaignException(Texts.Say($"Ce réglage n'est pas possible."));
        Launch(ActiveGame.Horses, HorseMatch.Start(
            [.. players.Select(person => (person.Id, person.Name))], horses, quick, RandomNumberGenerator.GetInt32(players.Length)));
    }

    /// <param name="face">Of a real die, or null to throw the one of the table.</param>
    public void Throw(Person person, int step, int? face) =>
        Play(person, step, match => match.Throw(face ?? RandomNumberGenerator.GetInt32(1, 7)));

    public void Move(Person person, int step, int horse) => Play(person, step, match => match.Move(horse));

    /// <summary>Any of the players may want another one.</summary>
    public void PlayAgain(Person person, int step) => Change(step, match => person.GameMaster || match.Seats.Any(seat => seat.Id == person.Id)
        ? match.Again(RandomNumberGenerator.GetInt32(match.Seats.Count))
        : throw new CampaignException(Texts.Say($"Tu ne joues pas cette partie.")));

    protected override HorseMatch? Find(AppSettings settings) => settings.Horses;
    protected override void Keep(AppSettings settings, HorseMatch match) => settings.Horses = match;

    /// <summary>The game master plays for someone whose phone is missing.</summary>
    private void Play(Person person, int step, Func<HorseMatch, HorseMatch> play) => Change(step, match =>
        person.GameMaster || match.Current.Id == person.Id
            ? play(match)
            : throw new CampaignException(Texts.Say($"C'est à {match.Current.Name} de jouer.")));
}
