using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Characters;
using GameMaster.Server.Maps;
using GameMaster.Server.Table;

namespace GameMaster.Server.Teams;

/// <summary>Gives a team to what was played before there were teams.</summary>
public static class TeamMigration
{
    /// <param name="campaigns">Those installed, by id. What belongs to another one cannot be used.</param>
    public static void Run(SettingsStore settings, TeamStore teams, IReadOnlyDictionary<string, CampaignContent> campaigns)
    {
        (ActiveGame? active, Dictionary<string, CampaignProgress> progress, Dictionary<string, string> sessions) =
            settings.Read(s => (s.Active, new Dictionary<string, CampaignProgress>(s.Progress), new Dictionary<string, string>(s.LastSessions)));
        bool adrift = active is { CampaignId: not null }
            && (active.TeamId is null || !teams.Read(all => all.ContainsKey(active.TeamId)));
        IEnumerable<string> played = progress.Keys.Concat(sessions.Keys);
        if (adrift)
            played = played.Append(active!.CampaignId!);
        List<Person> people = [.. settings.Read(s => s.People.Select(person => new Person(person.Id, person.Name)))];

        foreach (IGrouping<string, CampaignContent> game in played.Distinct()
            .Select(id => campaigns.GetValueOrDefault(id)).OfType<CampaignContent>().GroupBy(TableService.GameOf).ToArray())
        {
            Team team = new() { Id = Guid.NewGuid().ToString("N"), Name = Texts.Say($"Première équipe"), Game = game.Key };
            foreach (CampaignContent content in game)
            {
                CampaignProgress? old = progress.GetValueOrDefault(content.Campaign.Id);
                CampaignRun run = team.RunOf(content);
                run.SessionId = sessions.GetValueOrDefault(content.Campaign.Id);
                run.MapId = old?.MapId;
                run.Maps = old?.Maps ?? [];
                foreach ((string personId, Character character) in old?.Characters ?? [])
                {
                    Person? person = people.Find(one => one.Id == personId);
                    character.Id = Guid.NewGuid().ToString("N");
                    character.Players = person is null ? [] : [new PlayerRef(person.Id, person.Name)];
                    if (character.Name.Length == 0)
                        character.Name = person?.Name ?? Texts.Say($"Personnage");
                    team.Characters.Add(character);
                }
            }
            teams.Add(team);
            if (adrift && game.Any(content => content.Campaign.Id == active!.CampaignId))
                settings.Update(s => s.Active = s.Active! with { TeamId = team.Id });
        }
        if (progress.Count + sessions.Count > 0)
        {
            teams.SaveNow(); // Before the only other copy goes.
            settings.Update(s =>
            {
                s.Progress.Clear();
                s.LastSessions.Clear();
            });
        }
    }

    private sealed record Person(string Id, string Name);
}
