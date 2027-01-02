using System.Text.Json;
using System.Text.RegularExpressions;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Characters;
using GameMaster.Server.People;
using GameMaster.Server.Table;

namespace GameMaster.Server.Teams;

/// <summary>The teams of this table, each in its file, saved shortly after each change.</summary>
public sealed partial class TeamStore : IDisposable
{
    private const int MaxNameLength = 60;
    private const int MaxCharacters = 100;

    /// <summary>Above that, all of its characters at once would only be in the way.</summary>
    private const int SmallTeam = 8;
    private const long MaxFileLength = 80_000_000;
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(500);

    private readonly Lock _lock = new();
    private readonly string _folder;
    private readonly TimeProvider _clock;
    private readonly PeopleStore _people;
    private readonly ILogger<TeamStore> _logger;
    private readonly Dictionary<string, Team> _teams = [];
    private readonly HashSet<string> _dirty = [];
    private readonly Timer _timer;

    public TeamStore(SettingsStore settings, PeopleStore people, TimeProvider clock, ILogger<TeamStore> logger)
    {
        _clock = clock;
        _people = people;
        _logger = logger;
        _folder = Path.Combine(settings.DataDirectory, "equipes");
        Directory.CreateDirectory(_folder);
        Files = new TeamFiles(_folder);
        foreach (string file in Directory.GetFiles(_folder, "*.json"))
        {
            try
            {
                Team team = Read(System.Text.Encoding.UTF8.GetBytes(File.ReadAllText(file))).Team;
                _teams[team.Id] = team;
            }
            catch (Exception exception) when (exception is CampaignException or IOException or UnauthorizedAccessException)
            {
                // Left as it is, for someone to look at it.
                _logger.LogError("Équipe illisible, ignorée : {File} ({Reason})", file, exception.Message);
            }
        }
        _timer = new Timer(_ => Save());
    }

    public TeamFiles Files { get; }

    /// <summary>The list of the teams, of their characters, of their players or of their medias.</summary>
    public event Action? Changed;

    /// <summary>Anything at all in a team.</summary>
    public event Action<string>? Touched;

    public T Read<T>(Func<IReadOnlyDictionary<string, Team>, T> read)
    {
        lock (_lock)
            return read(_teams);
    }

    /// <summary>Changes a team. An exception thrown before the first change leaves it as it was.</summary>
    public T Update<T>(string teamId, Func<Team, T> update)
    {
        T result;
        lock (_lock)
        {
            Team team = _teams.GetValueOrDefault(teamId) ?? throw Gone();
            result = update(team);
            team.UpdatedAt = _clock.GetUtcNow();
            Plan(teamId);
        }
        Touched?.Invoke(teamId);
        return result;
    }

    public void Update(string teamId, Action<Team> update) => Update(teamId, team =>
    {
        update(team);
        return true;
    });

    public string Create(string name, string game)
    {
        Team team = new()
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = Clean(name) is { Length: > 0 } given ? given : Texts.Say($"Première équipe"),
            Game = game,
        };
        Add(team);
        return team.Id;
    }

    public void Rename(string teamId, string name) => Change(teamId, team =>
        team.Name = Clean(name) is { Length: > 0 } given ? given : throw new CampaignException(Texts.Say($"Donne un nom à l'équipe.")));

    public void Delete(string teamId)
    {
        lock (_lock)
        {
            if (!_teams.Remove(teamId))
                throw Gone();
            _dirty.Remove(teamId);
            File.Delete(FileOf(teamId));
            Files.DeleteAll(teamId);
        }
        Changed?.Invoke();
    }

    /// <param name="group">One of those of the game system, or null.</param>
    public string AddCharacter(string teamId, string name, IReadOnlyList<string> personIds, string role = "", string? group = null)
    {
        string id = Guid.NewGuid().ToString("N");
        Change(teamId, team =>
        {
            if (team.Characters.Count >= MaxCharacters)
                throw new CampaignException(Texts.Say($"Cette équipe a déjà {MaxCharacters} personnages."));
            team.Characters.Add(new Character { Id = id, Name = NameOf(name), Role = Clean(role), Group = group, Players = Players(personIds) });
        });
        return id;
    }

    public void RenameCharacter(string characterId, string name) =>
        OnCharacter(characterId, (_, character) => character.Name = NameOf(name));

    public void SetPlayers(string characterId, IReadOnlyList<string> personIds) =>
        OnCharacter(characterId, (_, character) => character.Players = Players(personIds));

    public void SetRole(string characterId, string role) =>
        OnCharacter(characterId, (_, character) => character.Role = Clean(role));

    public void SetGroup(string characterId, string? group) =>
        OnCharacter(characterId, (_, character) => character.Group = group);

    public void SetEveryone(string characterId, bool everyone) =>
        OnCharacter(characterId, (_, character) => character.Everyone = everyone);

    public void RemoveCharacter(string characterId) => OnCharacter(characterId, (team, character) =>
    {
        team.Characters.Remove(character);
        team.InPlay?.Remove(characterId);
    });

    public void AddPlayer(string teamId, string personId)
    {
        PlayerRef player = Players([personId]).FirstOrDefault() ?? throw NoPlayer();
        Change(teamId, team =>
        {
            if (MembersOf(team).All(member => member.Id != personId))
                team.Players.Add(player);
        });
    }

    /// <summary>Their characters stay in the team, without them.</summary>
    public void RemovePlayer(string teamId, string personId) => Change(teamId, team =>
    {
        foreach (List<PlayerRef> players in team.Characters.Select(character => character.Players).Append(team.Players))
            players.RemoveAll(player => Here(player).Id == personId);
        team.Playing.Remove(personId);
    });

    /// <summary>The character that someone plays from now on. A newcomer who takes one of those that anyone plays joins the team.</summary>
    /// <param name="during">Whether the team is playing: the one they leave stays in the game, until the game master takes it out.</param>
    public void SetPlaying(string teamId, string personId, string characterId, bool during) => Change(teamId, team =>
    {
        PlayerRef? member = MembersOf(team).FirstOrDefault(one => one.Id == personId);
        PlayerRef player = member ?? Players([personId]).FirstOrDefault() ?? throw NoPlayer();
        if (!team.Characters.Exists(one => one.Id == characterId && Plays(player, one)))
            throw NoCharacter();
        if (member is null)
            team.Players.Add(player);
        if (during)
            Enter(team, characterId);
        team.Playing[personId] = characterId;
    });

    /// <summary>Everyone who plays with this team: those added to it, then those who have a character.</summary>
    public IReadOnlyList<PlayerRef> MembersOf(Team team) =>
        [.. team.Players.Concat(team.Characters.SelectMany(character => character.Players)).Select(Here).DistinctBy(player => player.Id)];

    /// <summary>Whether the character is theirs. Someone unknown here is recognised by their name.</summary>
    public bool Owns(PlayerRef player, Character character) => character.Players.Any(one => Here(one).Id == player.Id);

    /// <summary>Whether they may play it: it is theirs, or anybody's.</summary>
    public bool Plays(PlayerRef player, Character character) => character.Everyone || Owns(player, character);

    public bool Plays(Person person, Character character) => Plays(RefOf(person), character);

    public static PlayerRef RefOf(Person person) => new(person.Id, person.Name);

    /// <summary>The character that someone plays: the chosen one, or else the first of theirs.</summary>
    public Character? PlayedBy(Team team, PlayerRef player) =>
        team.Characters.Find(one => one.Id == team.Playing.GetValueOrDefault(player.Id) && Plays(player, one))
            ?? team.Characters.Find(one => Owns(player, one));

    /// <summary>The characters of this evening. Without a player, a small team comes as a whole.</summary>
    public IReadOnlyList<Character> InPlay(Team team)
    {
        if (team.InPlay is { } chosen)
            return [.. team.Characters.Where(one => chosen.Contains(one.Id))];
        HashSet<string?> played = [.. MembersOf(team).Select(player => PlayedBy(team, player)?.Id)];
        Character[] found = [.. team.Characters.Where(one => played.Contains(one.Id))];
        return found.Length > 0 || team.Characters.Count > SmallTeam ? found : team.Characters;
    }

    /// <summary>Someone joins the game, on top of those already there.</summary>
    public void Enter(Team team, string characterId)
    {
        if (!team.Characters.Exists(one => one.Id == characterId))
            throw NoCharacter();
        team.InPlay = [.. InPlay(team).Select(one => one.Id).Append(characterId).Distinct()];
    }

    public void Leave(Team team, string characterId) =>
        team.InPlay = [.. InPlay(team).Select(one => one.Id).Where(id => id != characterId)];

    /// <summary>The content of the file to keep, or to take to another table.</summary>
    /// <param name="withFiles">With its pictures and its sounds.</param>
    public (string Name, byte[] Content) Export(string teamId, bool withFiles) => Read(teams =>
    {
        Team team = teams.GetValueOrDefault(teamId) ?? throw Gone();
        return (team.Name, JsonSerializer.SerializeToUtf8Bytes(new TeamFile(TeamFile.KnownFormat, team) { Files = withFiles ? Files.Read(team) : null }, AppJson.File));
    });

    /// <summary>Adds the team of a file.</summary>
    /// <param name="replace">Whether it may take the place of the copy that is already here.</param>
    /// <returns>The team, and the copy already here when nothing was done.</returns>
    public async Task<(Team Team, Team? Known)> ImportAsync(Stream body, bool replace, CancellationToken cancellation)
    {
        using MemoryStream content = new();
        byte[] buffer = new byte[64 * 1024];
        int count;
        while ((count = await body.ReadAsync(buffer, cancellation)) > 0)
        {
            content.Write(buffer, 0, count);
            if (content.Length > MaxFileLength)
                throw NotATeam();
        }
        TeamFile file = Read(content.GetBuffer().AsMemory(0, (int)content.Length));
        Team team = file.Team;
        lock (_lock)
        {
            if (_teams.GetValueOrDefault(team.Id) is { } known)
            {
                if (!replace)
                    return (team, known);
                Save();
                // One step back, by hand.
                File.Copy(FileOf(team.Id), FileOf(team.Id) + ".avant-import", overwrite: true);
            }
            foreach ((string name, byte[] bytes) in file.Files ?? [])
                Files.Write(team.Id, name, bytes);
            // A copy of the workshop may have left before all of its files had arrived.
            foreach (List<Media> medias in team.Characters.Select(character => character.Medias).Append(team.Medias))
                medias.RemoveAll(media => Files.Find(team.Id, media.File) is null);
        }
        Add(team);
        return (team, null);
    }

    public void Dispose()
    {
        _timer.Dispose();
        Save();
    }

    public void Add(Team team)
    {
        lock (_lock)
        {
            _teams[team.Id] = team;
            if (team.UpdatedAt == default)
                team.UpdatedAt = _clock.GetUtcNow();
            Plan(team.Id);
        }
        Changed?.Invoke();
        Touched?.Invoke(team.Id);
    }

    public static CampaignException Gone() => new(Texts.Say($"Cette équipe n'est plus sur la table."));

    /// <summary>The players of a character who are still at this table, and the names of the others.</summary>
    public IReadOnlyList<PlayerRef> PlayersOf(Character character) => [.. character.Players.Select(Here)];

    /// <summary>The same player at this table: by their id, or else by their name.</summary>
    private PlayerRef Here(PlayerRef player) => _people.Recognise(player.Id, player.Name) is { } here ? RefOf(here) : player;

    /// <summary>Like <see cref="Update(string, Action{Team})"/>, for what the lists show.</summary>
    public void Change(string teamId, Action<Team> update)
    {
        Update(teamId, update);
        Changed?.Invoke();
    }

    private void OnCharacter(string characterId, Action<Team, Character> change)
    {
        string teamId = Read(teams => teams.Values.FirstOrDefault(team => team.Characters.Exists(one => one.Id == characterId))?.Id)
            ?? throw NoCharacter();
        Change(teamId, team => change(team, team.Characters.Find(one => one.Id == characterId) ?? throw NoCharacter()));
    }

    public static CampaignException NoCharacter() => new(Texts.Say($"Ce personnage n'est plus dans l'équipe."));

    private static CampaignException NoPlayer() => new(Texts.Say($"Cette personne n'est plus sur la table."));

    private List<PlayerRef> Players(IReadOnlyList<string> personIds) =>
        [.. _people.All.Where(person => personIds.Contains(person.Id)).Select(RefOf)];

    private static string NameOf(string name) => Clean(name) is { Length: > 0 } given
        ? given
        : throw new CampaignException(Texts.Say($"Donne un nom au personnage."));

    private static string Clean(string name)
    {
        string clean = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return clean.Length <= MaxNameLength
            ? clean
            : throw new CampaignException(Texts.Say($"Ce nom est trop long ({MaxNameLength} lettres au plus)."));
    }

    private static CampaignException NotATeam() => new(Texts.Say($"Ce fichier n'est pas une équipe, ou il est abîmé."));

    private static TeamFile Read(ReadOnlyMemory<byte> text)
    {
        try
        {
            if (text.Span.StartsWith("\uFEFF"u8))
                text = text[3..];
            using JsonDocument json = JsonDocument.Parse(text);
            if (json.RootElement.TryGetProperty("format", out JsonElement format) && format.GetInt32() > TeamFile.KnownFormat)
                throw new CampaignException(Texts.Say($"Ce fichier vient d'une version plus récente de Viginti. Mets la table à jour, puis réessaie."));
            TeamFile? file = json.Deserialize<TeamFile>(Strict);
            // Its identifier becomes the name of a file, and so do those of its medias.
            if (file?.Team is { } team && Identifier().IsMatch(team.Id) && team.Characters.All(character => character.Id.Length > 0)
                && team.AllMedias.All(media => TeamFiles.IsName(media.File))
                && (file.Files ?? []).All(one => TeamFiles.IsName(one.Key) && TeamFiles.NameOf(one.Value, Path.GetExtension(one.Key)) == one.Key))
                return file;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException)
        {
            // Told below.
        }
        throw NotATeam();
    }

    private static readonly JsonSerializerOptions Strict = new(AppJson.File) { RespectNullableAnnotations = true };

    private string FileOf(string teamId) => Path.Combine(_folder, $"{teamId}.json");

    private void Plan(string teamId)
    {
        _dirty.Add(teamId);
        _timer.Change(SaveDelay, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Without waiting for the next quiet moment.</summary>
    public void SaveNow() => Save();

    private void Save()
    {
        lock (_lock)
        {
            foreach (string id in _dirty.ToArray())
            {
                try
                {
                    // Write aside then rename: a power cut cannot leave a half-written file.
                    string temporary = FileOf(id) + ".tmp";
                    File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(new TeamFile(TeamFile.KnownFormat, _teams[id]), AppJson.File));
                    File.Move(temporary, FileOf(id), overwrite: true);
                    _dirty.Remove(id);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    _logger.LogError(exception, "Impossible d'enregistrer l'équipe {Id}", id);
                }
            }
        }
    }

    [GeneratedRegex(@"\A[0-9a-f]{32}\z")]
    private static partial Regex Identifier();
}
