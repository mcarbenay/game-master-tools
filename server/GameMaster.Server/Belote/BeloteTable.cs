using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using GameMaster.Server.Tricks;

namespace GameMaster.Server.Belote;

public sealed class BeloteTable(SettingsStore settings, TableService table, PeopleStore people) : TrickTable<BeloteMatch>(settings, table, people)
{
    public BeloteState? State => Match is { } match ? BeloteState.Of(match) : null;

    /// <param name="personIds">In the order of the seats: the first and the third play together.</param>
    public void Start(IReadOnlyList<string> personIds, bool announces, int target)
    {
        if (!BeloteMatch.Targets.Contains(target))
            throw new CampaignException(Texts.Say($"Ce réglage n'est pas possible."));
        Start(ActiveGame.Belote, personIds, BeloteMatch.PlayerCount, BeloteMatch.PlayerCount,
            (players, dealer, deck) => BeloteMatch.Start(players, announces, target, dealer, deck));
    }

    public void Pass(Person person, int step) => Play(person, step, match => match.Pass());
    public void Take(Person person, int step, string trump) => Play(person, step, match => match.Take(trump));
    public void Play(Person person, int step, string card) => Play(person, step, match => match.Play(card));

    protected override BeloteMatch? Find(AppSettings settings) => settings.Belote;
    protected override void Keep(AppSettings settings, BeloteMatch match) => settings.Belote = match;
}
