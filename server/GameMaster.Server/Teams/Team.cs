using System.Text.Json.Serialization;
using GameMaster.Server.Characters;
using GameMaster.Server.Maps;
using GameMaster.Server.Table;
using Viginti.Rules;

namespace GameMaster.Server.Teams;

/// <summary>People who play together, with their characters and all that happened to them. One file each.</summary>
public sealed class Team
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    /// <summary>Identifier of its game system.</summary>
    public string Game { get; set; } = "";

    /// <summary>The last change, to know which of two copies is the newer.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    public List<Character> Characters { get; set; } = [];

    /// <summary>People added by the game master. Those who have a character count as well, see <see cref="TeamStore.MembersOf"/>.</summary>
    public List<PlayerRef> Players { get; set; } = [];

    /// <summary>The character that each player is playing, by person id. Otherwise their first one.</summary>
    public Dictionary<string, string> Playing { get; set; } = [];

    /// <summary>Ids of the characters of this evening. Null until the game master chooses: those that the players play.</summary>
    public List<string>? InPlay { get; set; }

    /// <summary>By campaign id. Removing a campaign from the table leaves it there.</summary>
    public Dictionary<string, CampaignRun> Campaigns { get; set; } = [];

    /// <summary>What they share, such as the points of a plan, by gauge id.</summary>
    public Dictionary<string, int> Gauges { get; set; } = [];

    /// <summary>States made up by the game master, offered next to the common ones.</summary>
    public List<TokenState> States { get; set; } = [];

    /// <summary>The oldest first.</summary>
    public List<JournalLine> Journal { get; set; } = [];

    /// <summary>Of the whole team: its arms, a picture of everyone, its war cry.</summary>
    public List<Media> Medias { get; set; } = [];

    /// <summary>With those of the characters.</summary>
    [JsonIgnore]
    public IEnumerable<Media> AllMedias => Medias.Concat(Characters.SelectMany(character => character.Medias));

    public CampaignRun RunOf(CampaignContent content)
    {
        if (!Campaigns.TryGetValue(content.Campaign.Id, out CampaignRun? run))
            Campaigns[content.Campaign.Id] = run = new CampaignRun();
        run.Name = content.Campaign.Name;
        return run;
    }
}

/// <summary>A player, as the file remembers them. At another table, their name alone is recognised.</summary>
public sealed record PlayerRef(string Id, string Name);

/// <summary>How far a team went in a campaign.</summary>
public sealed class CampaignRun
{
    public string Name { get; set; } = "";

    /// <summary>The session launched last.</summary>
    public string? SessionId { get; set; }

    public DateTimeOffset? LastPlayed { get; set; }

    /// <summary>The map on the table, or null.</summary>
    public string? MapId { get; set; }

    public Dictionary<string, MapProgress> Maps { get; set; } = [];

    /// <summary>In the order in which they were created.</summary>
    public List<Counter> Counters { get; set; } = [];
}

/// <summary>Anything the game master counts.</summary>
/// <param name="Shown">Whether the players see it.</param>
public sealed record Counter(string Id, string Name, int Value, bool Shown);

public enum LineKind
{
    /// <summary>A game begins: the campaign, its session and who is there.</summary>
    Game,
    Scene,
    Roll,

    /// <summary>A wound, some fatigue, points spent: what became of a gauge.</summary>
    Gauge,
    Note,
}

/// <param name="Text">The name of the campaign, of the scene, of the roll or of the gauge, or the note itself.</param>
/// <param name="Who">The character, or the author of a note.</param>
/// <param name="AuthorId">Who wrote the note.</param>
/// <param name="Secret">For the game master alone.</param>
public sealed record JournalLine(
    string Id, DateTimeOffset At, LineKind Kind, string Text, string? Who = null, string? AuthorId = null, bool Secret = false)
{
    public string? CampaignId { get; init; }
    public string? SessionId { get; init; }

    /// <summary>Name of the session.</summary>
    public string? Session { get; init; }

    public IReadOnlyList<string>? Present { get; init; }
    public string? SceneId { get; init; }
    public Reading? Reading { get; init; }

    /// <summary>Which gauge of which character.</summary>
    public string? Target { get; init; }

    public string? Before { get; init; }
    public string? After { get; init; }
}

/// <summary>What a file of the workshop or of another table holds.</summary>
public sealed record TeamFile(int Format, Team Team)
{
    public const int KnownFormat = 1;

    /// <summary>Pictures and sounds, by name. Only in the file that someone takes away.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, byte[]>? Files { get; init; }
}

/// <summary>A team as the game master sees it in a list.</summary>
/// <param name="SentAt">When the workshop last received it as it is now, or null.</param>
/// <param name="Groups">Those of its game system. Empty when it has none, or when the table does not know it.</param>
/// <param name="HasSystem">Whether the sheets can be opened: a campaign of this game is on the table.</param>
public sealed record TeamSummary(
    string Id, string Name, string Game, IReadOnlyList<CharacterGroup> Groups, bool HasSystem,
    IReadOnlyList<MemberSummary> Players, IReadOnlyList<CharacterSummary> Characters, IReadOnlyList<RunSummary> Campaigns,
    DateTimeOffset? LastPlayed, DateTimeOffset? SentAt, IReadOnlyList<ShownMedia> Medias);

/// <param name="CharacterId">The one they play next, or null.</param>
/// <param name="SeenAt">Their last game with this team, or null.</param>
public sealed record MemberSummary(string Id, string Name, string? CharacterId, DateTimeOffset? SeenAt);

/// <param name="Group">One of those of the team, or null.</param>
/// <param name="Everyone">Whether any player may take it.</param>
public sealed record CharacterSummary(
    string Id, string Name, string Role, string? Group, bool Everyone, IReadOnlyList<PlayerRef> Players, IReadOnlyList<ShownMedia> Medias);

public sealed record RunSummary(string Id, string Name, string? SessionId, DateTimeOffset? LastPlayed);

/// <param name="Lines">The latest first.</param>
/// <param name="More">Whether older ones remain.</param>
public sealed record JournalPage(IReadOnlyList<JournalLine> Lines, bool More);
