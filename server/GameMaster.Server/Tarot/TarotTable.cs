using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using GameMaster.Server.Tricks;

namespace GameMaster.Server.Tarot;

public sealed class TarotTable(SettingsStore settings, TableService table, PeopleStore people) : TrickTable<TarotMatch>(settings, table, people)
{
    public TarotState? State => Match is { } match ? TarotState.Of(match) : null;

    /// <param name="personIds">In the order of the seats.</param>
    /// <param name="rounds">How many times each one deals, or 0 to go on for ever.</param>
    public void Start(IReadOnlyList<string> personIds, int rounds)
    {
        if (rounds is < 0 or > TarotMatch.MaxRounds)
            throw new CampaignException(Texts.Say($"Ce réglage n'est pas possible."));
        Start(ActiveGame.Tarot, personIds, TarotMatch.MinPlayers, TarotMatch.MaxPlayers,
            (players, dealer, deck) => TarotMatch.Start(players, rounds, dealer, deck));
    }

    public void Speak(Person person, int step, TarotBid bid) => Play(person, step, match => match.Speak(bid));
    public void Call(Person person, int step, string card) => Play(person, step, match => match.Call(card));
    public void PutAside(Person person, int step, string[] cards, bool slam) => Play(person, step, match => match.PutAside(cards, slam));
    public void Play(Person person, int step, string card, bool handful) => Play(person, step, match => match.Play(card, handful));

    protected override TarotMatch? Find(AppSettings settings) => settings.Tarot;
    protected override void Keep(AppSettings settings, TarotMatch match) => settings.Tarot = match;
}
