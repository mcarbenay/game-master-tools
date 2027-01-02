using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Characters;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using Viginti.Rules;

namespace GameMaster.Server.Teams;

/// <summary>Writes what happens to the team that is playing.</summary>
public sealed class Journal(SettingsStore settings, TeamStore teams, TimeProvider clock)
{
    private const int MaxNoteLength = 5000;

    /// <summary>Coming back after a pause, or after a mistake, is not another game.</summary>
    private static readonly TimeSpan SameGame = TimeSpan.FromHours(6);

    /// <summary>Three presses on "+" tell one thing.</summary>
    private static readonly TimeSpan SameChange = TimeSpan.FromMinutes(1);

    private int _version;

    public event Action? Changed;

    /// <summary>Changes with the journal, so that the screens read it again.</summary>
    public int Version => _version;

    private string? TeamId => settings.Read(s => s.Active)?.TeamId;

    public void Begin(CampaignContent content, string? sessionId) => Write((team, now) =>
    {
        JournalLine? last = team.Journal.FindLast(line => line.Kind == LineKind.Game);
        if (last?.CampaignId == content.Campaign.Id && last.SessionId == sessionId && now - team.Journal[^1].At < SameGame)
            return;
        team.Journal.Add(New(now, LineKind.Game, content.Campaign.Name) with
        {
            CampaignId = content.Campaign.Id,
            SessionId = sessionId,
            Session = content.Sessions.FirstOrDefault(session => session.Id == sessionId)?.Name,
            Present = [],
        });
    });

    /// <summary>Adds these players to those of the game.</summary>
    public void Arrive(IReadOnlyCollection<string> names)
    {
        if (TeamId is not { } id || teams.Read(all => all.GetValueOrDefault(id)?.Journal.FindLast(line => line.Kind == LineKind.Game)) is not { } game
            || names.All(name => game.Present?.Contains(name) == true))
            return;
        Write((team, _) =>
        {
            int at = team.Journal.FindLastIndex(line => line.Kind == LineKind.Game);
            team.Journal[at] = team.Journal[at] with { Present = [.. (team.Journal[at].Present ?? []).Union(names)] };
        });
    }

    public void Scene(string sceneId, string title) => Write((team, now) =>
    {
        if (ThisGame(team).LastOrDefault(line => line.Kind == LineKind.Scene)?.SceneId != sceneId)
            team.Journal.Add(New(now, LineKind.Scene, title) with { SceneId = sceneId });
    });

    public JournalEntry Roll(string who, string roll, Reading reading, bool secret)
    {
        JournalLine line = New(clock.GetUtcNow(), LineKind.Roll, roll) with { Who = who, Reading = reading, Secret = secret };
        Write((team, _) => team.Journal.Add(line));
        return EntryOf(line);
    }

    public void Gauge(Character character, Gauge gauge, string before, string after) => Write((team, now) =>
    {
        string target = $"{character.Id} {gauge.Id}";
        int at = team.Journal.FindLastIndex(line => line.Target == target);
        if (at >= 0 && now - team.Journal[at].At < SameChange)
        {
            before = team.Journal[at].Before!;
            team.Journal.RemoveAt(at);
        }
        if (before != after)
            team.Journal.Add(New(now, LineKind.Gauge, $"{gauge.Name}") with { Who = character.Name, Target = target, Before = before, After = after });
    });

    public void Note(Person author, string text, bool secret) => Write((team, now) =>
        team.Journal.Add(New(now, LineKind.Note, Clean(text)) with { Who = author.Name, AuthorId = author.Id, Secret = secret }), required: true);

    /// <summary>Everyone corrects their own notes only.</summary>
    public void ChangeNote(Person author, string lineId, string text) => Write((team, _) =>
    {
        string clean = Clean(text);
        int at = Find(team, lineId, line => line.AuthorId == author.Id);
        team.Journal[at] = team.Journal[at] with { Text = clean };
    }, required: true);

    /// <summary>The game master also removes those of the players.</summary>
    public void RemoveNote(Person person, string lineId) => Write((team, _) =>
        team.Journal.RemoveAt(Find(team, lineId, line => person.GameMaster || line.AuthorId == person.Id)), required: true);

    /// <summary>The rolls since the game began, the latest first.</summary>
    public IReadOnlyList<JournalEntry> Rolls(int count, bool withSecrets) => TeamId is { } id
        ? teams.Read(all => all.GetValueOrDefault(id) is { } team
            ? ThisGame(team).Where(line => line.Kind == LineKind.Roll && (withSecrets || !line.Secret)).TakeLast(count).Reverse().Select(EntryOf).ToArray()
            : [])
        : [];

    /// <summary>The scenes that this team has played in this campaign.</summary>
    public IReadOnlyList<string> PlayedScenes() => TeamId is { } id
        ? teams.Read(all => all.GetValueOrDefault(id)?.Journal.Select(line => line.SceneId).OfType<string>().Distinct().ToArray() ?? [])
        : [];

    /// <summary>What the players may read, of the team that is playing.</summary>
    public JournalPage ForPlayers(int count) => TeamId is { } id ? Page(id, count, withSecrets: false) : new JournalPage([], false);

    public JournalPage Page(string teamId, int count, bool withSecrets) => teams.Read(all =>
    {
        count = Math.Clamp(count, 1, 1_000_000);
        List<JournalLine> lines = (all.GetValueOrDefault(teamId) ?? throw TeamStore.Gone()).Journal;
        JournalLine[] found = [.. lines.Where(line => withSecrets || !line.Secret).Reverse().Take(count + 1)];
        return new JournalPage([.. found.Take(count).Select(line => withSecrets ? line : line with { Reading = line.Reading?.ForPlayers() })], found.Length > count);
    });

    private static JournalLine New(DateTimeOffset now, LineKind kind, string text) => new(Guid.NewGuid().ToString("N"), now, kind, text);

    private JournalEntry EntryOf(JournalLine line) => new(
        line.Id, line.Who ?? "", line.Text, line.Reading!, line.Secret, Math.Max(0, (clock.GetUtcNow() - line.At).TotalSeconds));

    private static IEnumerable<JournalLine> ThisGame(Team team) =>
        team.Journal.Skip(team.Journal.FindLastIndex(line => line.Kind == LineKind.Game) + 1);

    private static int Find(Team team, string lineId, Func<JournalLine, bool> allowed)
    {
        int at = team.Journal.FindIndex(line => line.Id == lineId && line.Kind == LineKind.Note && allowed(line));
        return at >= 0 ? at : throw new CampaignException(Texts.Say($"Cette note n'existe plus, ou elle est à quelqu'un d'autre."));
    }

    private static string Clean(string text) => text.Trim() switch
    {
        "" => throw new CampaignException(Texts.Say($"Écris d'abord la note.")),
        { Length: > MaxNoteLength } => throw new CampaignException(Texts.Say($"Cette note est trop longue ({MaxNoteLength} lettres au plus).")),
        { } clean => clean,
    };

    /// <param name="required">Whether to refuse when no team is playing, rather than to write nothing.</param>
    private void Write(Action<Team, DateTimeOffset> write, bool required = false)
    {
        if (TeamId is { } id)
            teams.Update(id, team => write(team, clock.GetUtcNow()));
        else if (required)
            throw new CampaignException(Texts.Say($"Aucune équipe ne joue en ce moment."));
        else
            return;
        Interlocked.Increment(ref _version);
        Changed?.Invoke();
    }
}
