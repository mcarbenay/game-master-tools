using System.Security.Cryptography;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.People;
using GameMaster.Server.Table;

namespace GameMaster.Server.Yams;

/// <summary>The match being played. It is kept with the settings: a table that restarts finds it again.</summary>
public sealed class YamsTable(SettingsStore settings, TableService table, PeopleStore people)
{
    public event Action? Changed;

    /// <summary>Null unless the table plays this game.</summary>
    public YamsState? State => settings.Read(s => s.Yams) is { } match ? YamsState.Of(match) : null;

    /// <param name="personIds">In the order of their turns.</param>
    public void Start(IReadOnlyList<string> personIds)
    {
        Person[] players = [.. people.Among(personIds)];
        if (players.Length is 0 or > YamsMatch.MaxPlayers)
            throw new CampaignException(Texts.Say($"Il faut de 1 à {YamsMatch.MaxPlayers} joueurs."));
        YamsMatch match = YamsMatch.Start(
            [.. players.Select(person => (person.Id, person.Name))], RandomNumberGenerator.GetInt32(players.Length));
        table.LaunchBoardGame(ActiveGame.Yams, s => s.Yams = match);
    }

    public void Throw(Person person, int step) =>
        Play(person, step, match => match.Throw(() => RandomNumberGenerator.GetInt32(1, 7)));

    public void Type(Person person, int step, IReadOnlyList<int> dice) => Play(person, step, match => match.Type(dice));
    public void Hold(Person person, int step, int rank, bool held) => Play(person, step, match => match.Hold(rank, held));
    public void Score(Person person, int step, YamsBox box) => Play(person, step, match => match.Score(box));

    /// <summary>Any of the players may want another one.</summary>
    public void PlayAgain(Person person, int step) => Change(step, match =>
    {
        if (!match.Finished)
            throw new CampaignException(Texts.Say($"La partie n'est pas finie."));
        if (!person.GameMaster && match.Players.All(player => player.Id != person.Id))
            throw new CampaignException(Texts.Say($"Tu ne joues pas cette partie."));
        return match.Again();
    });

    /// <summary>The game master plays for someone whose phone is missing.</summary>
    private void Play(Person person, int step, Func<YamsMatch, YamsMatch> play) => Change(step, match =>
        person.GameMaster || match.Current.Id == person.Id
            ? play(match)
            : throw new CampaignException(Texts.Say($"C'est à {match.Current.Name} de jouer.")));

    private void Change(int step, Func<YamsMatch, YamsMatch> change)
    {
        bool changed = false;
        settings.Update(s =>
        {
            YamsMatch match = s.Yams ?? throw new CampaignException(Texts.Say($"La partie est finie."));
            // Pressed twice, or on two devices at once: the first one has done it.
            if (match.Step != step)
                return;
            s.Yams = change(match);
            changed = true;
        });
        if (changed)
            Changed?.Invoke();
    }
}
