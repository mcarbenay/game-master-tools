using System.ComponentModel;
using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using Atelier.Server.Lore;
using Atelier.Server.Sessions;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using MongoDB.Bson;

namespace Atelier.Server.Assistant;

/// <summary>Saved at once, and undone from the workshop. Nothing here deletes, nor touches the medias.</summary>
[McpServerToolType]
public sealed class WritingTools(AtelierDatabase database, AssistantHistory history, IHttpContextAccessor http)
{
    private const int MaxLinks = 500;
    private const string VersionHelp = "The version that was read.";
    private const string Unchanged = "Leave out to keep it as it is.";

    private string By => http.HttpContext?.User.Identity?.Name ?? "MCP";

    [McpServerTool(Name = "update_campaign", Destructive = false, OpenWorld = false)]
    [Description("Changes the presentation of a campaign.")]
    public async Task<string> UpdateCampaignAsync(
        string campaignId, [Description(VersionHelp)] int version, [Description(Unchanged)] string? name = null,
        [Description("Markdown. " + Unchanged)] string? text = null, CancellationToken cancellation = default)
    {
        Campaign current = await CampaignAsync(campaignId, cancellation);
        return await SaveAsync(AssistantHistory.CampaignKind, campaignId, current, version, name ?? current.Name, Given(
            ("name", name?.Trim()),
            ("text", text)), cancellation);
    }

    [McpServerTool(Name = "create_lore_entry", Destructive = false, OpenWorld = false)]
    [Description("Adds a lore entry to a campaign: lieu (place), pnj (NPC), groupe (group) or secret.")]
    public async Task<string> CreateLoreEntryAsync(
        string campaignId, LoreType type, string name, [Description("Markdown.")] string text = "",
        [Description("For an NPC: voice, gestures, habits.")] string acting = "",
        [Description("For an NPC: useful rolls, one per line.")] string rolls = "",
        [Description("Whether the players already know that it exists.")] bool knownToPlayers = false,
        CancellationToken cancellation = default)
    {
        await CampaignAsync(campaignId, cancellation);
        Check(name, text, acting, rolls);
        LoreEntry entry = new()
        {
            CampaignId = campaignId, Type = type, Name = name.Trim(), Text = text, Acting = acting, Rolls = rolls, KnownToPlayers = knownToPlayers,
        };
        await history.AddAsync(AssistantHistory.LoreKind, entry, By, cancellation);
        return Created(entry);
    }

    [McpServerTool(Name = "update_lore_entry", Destructive = false, OpenWorld = false)]
    [Description("Changes a lore entry. Each given field replaces the whole former one.")]
    public async Task<string> UpdateLoreEntryAsync(
        string entryId, [Description(VersionHelp)] int version, LoreType? type = null, string? name = null,
        [Description("Markdown. " + Unchanged)] string? text = null, string? acting = null, string? rolls = null,
        bool? knownToPlayers = null, CancellationToken cancellation = default)
    {
        LoreEntry current = await InCampaignAsync(await database.Lore.FindAsync(entryId, cancellation), entryId, cancellation);
        return await SaveAsync(AssistantHistory.LoreKind, current.CampaignId, current, version, name ?? current.Name, Given(
            ("type", type?.ToString()),
            ("name", name?.Trim()),
            ("text", text),
            ("acting", acting),
            ("rolls", rolls),
            ("knownToPlayers", knownToPlayers)), cancellation);
    }

    [McpServerTool(Name = "create_session", Destructive = false, OpenWorld = false)]
    [Description("Adds a session at the end of a campaign.")]
    public async Task<string> CreateSessionAsync(
        string campaignId, string name,
        [Description("fil: the scenes follow one another. plan: the players choose where to go.")] SessionShape shape = SessionShape.Thread,
        [Description("What is really going on, for the game master. Markdown.")] string truth = "",
        [Description("What the players know when it starts. Markdown.")] string knownToPlayers = "",
        [Description("What the session should achieve. Markdown.")] string intention = "",
        CancellationToken cancellation = default)
    {
        await CampaignAsync(campaignId, cancellation);
        Check(name, truth, knownToPlayers, intention);
        List<Session> others = await database.Sessions.ListAsync(CampaignCollection.In<Session>(campaignId), cancellation);
        Session session = new()
        {
            CampaignId = campaignId, Name = name.Trim(), Shape = shape, Truth = truth, KnownToPlayers = knownToPlayers, Intention = intention,
            Position = After(others.Select(other => other.Position)),
        };
        await history.AddAsync(AssistantHistory.SessionKind, session, By, cancellation);
        return Created(session);
    }

    [McpServerTool(Name = "update_session", Destructive = false, OpenWorld = false)]
    [Description("Changes the scenario of a session. Each given field replaces the whole former one.")]
    public async Task<string> UpdateSessionAsync(
        string sessionId, [Description(VersionHelp)] int version, string? name = null, SessionShape? shape = null,
        [Description("Markdown. " + Unchanged)] string? truth = null, string? knownToPlayers = null, string? intention = null,
        CancellationToken cancellation = default)
    {
        Session current = await InCampaignAsync(await database.Sessions.FindAsync(sessionId, cancellation), sessionId, cancellation);
        return await SaveAsync(AssistantHistory.SessionKind, current.CampaignId, current, version, name ?? current.Name, Given(
            ("name", name?.Trim()),
            ("shape", shape?.ToString()),
            ("truth", truth),
            ("knownToPlayers", knownToPlayers),
            ("intention", intention)), cancellation);
    }

    [McpServerTool(Name = "create_scene", Destructive = false, OpenWorld = false)]
    [Description("Adds a scene at the end of a session, or a generic step offered in every session.")]
    public async Task<string> CreateSceneAsync(
        string campaignId, string name, [Description("Leave out for a generic step: the inn, the way home.")] string? sessionId = null,
        [Description("Markdown.")] string text = "", [Description("What must not be forgotten, one per line.")] string reminders = "",
        [Description("Useful lore entries that the text does not mention.")] string[]? loreIds = null,
        [Description("In a session shaped as a plan: the scenes it leads to.")] string[]? nextSceneIds = null,
        CancellationToken cancellation = default)
    {
        await CampaignAsync(campaignId, cancellation);
        Check(name, text, reminders);
        if (sessionId is not null && (await database.Sessions.FindAsync(sessionId, cancellation))?.CampaignId != campaignId)
            throw new McpException("No session of this campaign has this id.");
        await CheckLinksAsync(campaignId, loreIds, nextSceneIds, cancellation);
        List<Scene> others = await database.Scenes.ListAsync(CampaignCollection.In<Scene>(campaignId), cancellation);
        Scene scene = new()
        {
            CampaignId = campaignId, Name = name.Trim(), SessionId = sessionId, Text = text, Reminders = reminders,
            LoreIds = [.. loreIds ?? []], NextIds = [.. nextSceneIds ?? []],
            Position = After(others.Where(other => other.SessionId == sessionId).Select(other => other.Position)),
        };
        await history.AddAsync(AssistantHistory.SceneKind, scene, By, cancellation);
        return Created(scene);
    }

    [McpServerTool(Name = "update_scene", Destructive = false, OpenWorld = false)]
    [Description("Changes a scene or a generic step. Each given field replaces the whole former one. Its ambiance, picture and map stay.")]
    public async Task<string> UpdateSceneAsync(
        string sceneId, [Description(VersionHelp)] int version, string? name = null,
        [Description("Markdown. " + Unchanged)] string? text = null, string? reminders = null,
        string[]? loreIds = null, string[]? nextSceneIds = null, CancellationToken cancellation = default)
    {
        Scene current = await InCampaignAsync(await database.Scenes.FindAsync(sceneId, cancellation), sceneId, cancellation);
        await CheckLinksAsync(current.CampaignId, loreIds, nextSceneIds, cancellation);
        return await SaveAsync(AssistantHistory.SceneKind, current.CampaignId, current, version, name ?? current.Name, Given(
            ("name", name?.Trim()),
            ("text", text),
            ("reminders", reminders),
            ("loreIds", loreIds),
            ("nextIds", nextSceneIds)), cancellation);
    }

    private async Task<string> SaveAsync<T>(
        string kind, string campaignId, T current, int version, string name, BsonDocument fields, CancellationToken cancellation)
        where T : VersionedDocument
    {
        Check(name, [.. fields.Values.Where(value => value.IsString).Select(value => value.AsString)]);
        SaveResult<T> result = await history.ChangeAsync(kind, campaignId, current, version, fields, By, cancellation);
        return result.Outcome switch
        {
            SaveOutcome.Saved => $"Saved \"{name.Trim()}\" (id {current.Id}), now version {result.Current!.Version}.",
            SaveOutcome.Outdated => throw new McpException(
                $"Not saved: this document is now at version {result.Current!.Version}. Read it again, then make the change on its present content."),
            _ => throw Unknown(current.Id),
        };
    }

    /// <summary>The fields that the assistant filled in, by stored name.</summary>
    private static BsonDocument Given(params ReadOnlySpan<(string Name, object? Value)> fields)
    {
        BsonDocument given = [];
        foreach ((string name, object? value) in fields)
        {
            if (value is not null)
                given.Add(name, BsonValue.Create(value));
        }
        return given;
    }

    private static string Created(CampaignDocument document) => $"Created \"{document.Name}\" (id {document.Id}), version {document.Version}.";

    private async Task<Campaign> CampaignAsync(string id, CancellationToken cancellation) =>
        await database.Campaigns.FindAsync(id, cancellation) ?? throw ReadingTools.UnknownCampaign();

    /// <summary>The contents of a deleted campaign are still there, but no longer to be changed.</summary>
    private async Task<T> InCampaignAsync<T>(T? document, string id, CancellationToken cancellation)
        where T : CampaignDocument =>
        document is not null && await database.Campaigns.ExistsAsync(document.CampaignId, cancellation) ? document : throw Unknown(id);

    private async Task CheckLinksAsync(string campaignId, string[]? loreIds, string[]? sceneIds, CancellationToken cancellation)
    {
        if (loreIds?.Length > MaxLinks || sceneIds?.Length > MaxLinks)
            throw new McpException($"At most {MaxLinks} links.");
        if (loreIds is { Length: > 0 })
            CheckKnown(loreIds, await database.Lore.ListAsync(CampaignCollection.In<LoreEntry>(campaignId), cancellation));
        if (sceneIds is { Length: > 0 })
            CheckKnown(sceneIds, await database.Scenes.ListAsync(CampaignCollection.In<Scene>(campaignId), cancellation));
    }

    private static void CheckKnown<T>(string[] ids, List<T> documents)
        where T : CampaignDocument
    {
        if (ids.Except(documents.Select(document => document.Id)).FirstOrDefault() is { } unknown)
            throw Unknown(unknown);
    }

    private static void Check(string name, params ReadOnlySpan<string> texts)
    {
        if (TextRules.Check(name, texts) is { } refusal)
            throw new McpException(refusal);
    }

    private static McpException Unknown(string id) => new($"No document has the id {id} in this campaign.");

    private static double After(IEnumerable<double> positions) => positions.DefaultIfEmpty(0).Max() + 1;
}
