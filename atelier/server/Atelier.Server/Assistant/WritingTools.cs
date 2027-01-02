using System.ComponentModel;
using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using Atelier.Server.Library;
using Atelier.Server.Lore;
using Atelier.Server.Sessions;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using static Atelier.Server.Assistant.AssistantWriter;

namespace Atelier.Server.Assistant;

/// <summary>Saved at once, and undone from the workshop. Nothing here deletes.</summary>
[McpServerToolType]
public sealed class WritingTools(AtelierDatabase database, AssistantWriter writer)
{
    private const string ImagesHelp = "Ids of images, from search_media. The first one is its portrait.";
    private const string PawnHelp = "The one of its images that stands for it on the maps.";

    [McpServerTool(Name = "update_campaign", Destructive = false, OpenWorld = false)]
    [Description("Changes the presentation of a campaign, or its cover.")]
    public async Task<string> UpdateCampaignAsync(
        string campaignId, [Description(VersionHelp)] int version, [Description(Unchanged)] string? name = null,
        [Description("Markdown. " + Unchanged)] string? text = null, [Description("Image of its cover. " + Clearable)] string? coverId = null,
        CancellationToken cancellation = default)
    {
        Campaign current = await writer.CampaignAsync(campaignId, cancellation);
        (object? cover, Media? picture) = await writer.PictureAsync(coverId, cancellation);
        string saved = await writer.SaveAsync(AssistantHistory.CampaignKind, campaignId, current, version, name ?? current.Name, Given(
            ("name", name?.Trim()),
            ("text", text),
            ("coverId", cover)), cancellation);
        await writer.TakeAsync(campaignId, [picture], cancellation);
        return saved;
    }

    [McpServerTool(Name = "create_lore_entry", Destructive = false, OpenWorld = false)]
    [Description("Adds a lore entry to a campaign: lieu (place), pnj (NPC), groupe (group) or secret.")]
    public async Task<string> CreateLoreEntryAsync(
        string campaignId, LoreType type, string name, [Description("Markdown.")] string text = "",
        [Description("For an NPC: voice, gestures, habits.")] string acting = "",
        [Description("For an NPC: useful rolls, one per line.")] string rolls = "",
        [Description("Whether the players already know that it exists.")] bool knownToPlayers = false,
        [Description(ImagesHelp)] string[]? imageIds = null, [Description(PawnHelp)] string? pawnId = null,
        CancellationToken cancellation = default)
    {
        await writer.CampaignAsync(campaignId, cancellation);
        Check(name, text, acting, rolls);
        List<Media> images = await writer.MediasAsync(imageIds, MediaKind.Image, cancellation);
        LoreEntry entry = new()
        {
            CampaignId = campaignId, Type = type, Name = name.Trim(), Text = text, Acting = acting, Rolls = rolls, KnownToPlayers = knownToPlayers,
            ImageIds = [.. images.Select(image => image.Id)],
            PawnId = NotEmpty(pawnId) is { } pawn ? await PawnAsync(pawn, images.Select(image => image.Id), cancellation) : null,
        };
        string created = await writer.AddAsync(AssistantHistory.LoreKind, entry, cancellation);
        await writer.TakeAsync(campaignId, images, cancellation);
        return created;
    }

    [McpServerTool(Name = "update_lore_entry", Destructive = false, OpenWorld = false)]
    [Description("Changes a lore entry. Each given field replaces the whole former one.")]
    public async Task<string> UpdateLoreEntryAsync(
        string entryId, [Description(VersionHelp)] int version, LoreType? type = null, string? name = null,
        [Description("Markdown. " + Unchanged)] string? text = null, string? acting = null, string? rolls = null,
        bool? knownToPlayers = null, [Description(ImagesHelp + " Replaces the whole list. " + Unchanged)] string[]? imageIds = null,
        [Description(PawnHelp + " " + Clearable)] string? pawnId = null, CancellationToken cancellation = default)
    {
        LoreEntry current = await writer.InCampaignAsync(await database.Lore.FindAsync(entryId, cancellation), entryId, cancellation);
        List<Media>? images = imageIds is null ? null : await ImagesAsync(imageIds, current.ImageIds, cancellation);
        IReadOnlyList<string> present = images is null ? current.ImageIds : [.. images.Select(image => image.Id)];
        object? pawn = NotEmpty(pawnId) is { } wanted ? await PawnAsync(wanted, present, cancellation) : Link(pawnId);
        // The one on the maps is always among the pictures.
        if (pawn is null && current.PawnId is { } former && !present.Contains(former))
            pawn = Link("");
        string saved = await writer.SaveAsync(AssistantHistory.LoreKind, current.CampaignId, current, version, name ?? current.Name, Given(
            ("type", type?.ToString()),
            ("name", name?.Trim()),
            ("text", text),
            ("acting", acting),
            ("rolls", rolls),
            ("knownToPlayers", knownToPlayers),
            ("imageIds", images is null ? null : present),
            ("pawnId", pawn)), cancellation);
        await writer.TakeAsync(current.CampaignId, images ?? [], cancellation);
        return saved;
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
        await writer.CampaignAsync(campaignId, cancellation);
        Check(name, truth, knownToPlayers, intention);
        List<Session> others = await database.Sessions.ListAsync(CampaignCollection.In<Session>(campaignId), cancellation);
        Session session = new()
        {
            CampaignId = campaignId, Name = name.Trim(), Shape = shape, Truth = truth, KnownToPlayers = knownToPlayers, Intention = intention,
            Position = After(others.Select(other => other.Position)),
        };
        return await writer.AddAsync(AssistantHistory.SessionKind, session, cancellation);
    }

    [McpServerTool(Name = "update_session", Destructive = false, OpenWorld = false)]
    [Description("Changes the scenario of a session. Each given field replaces the whole former one.")]
    public async Task<string> UpdateSessionAsync(
        string sessionId, [Description(VersionHelp)] int version, string? name = null, SessionShape? shape = null,
        [Description("Markdown. " + Unchanged)] string? truth = null, string? knownToPlayers = null, string? intention = null,
        CancellationToken cancellation = default)
    {
        Session current = await writer.InCampaignAsync(await database.Sessions.FindAsync(sessionId, cancellation), sessionId, cancellation);
        return await writer.SaveAsync(AssistantHistory.SessionKind, current.CampaignId, current, version, name ?? current.Name, Given(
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
        [Description("Shown on the common screen.")] string? imageId = null, string? mapId = null, string? ambianceId = null,
        CancellationToken cancellation = default)
    {
        await writer.CampaignAsync(campaignId, cancellation);
        Check(name, text, reminders);
        if (sessionId is not null && (await database.Sessions.FindAsync(sessionId, cancellation))?.CampaignId != campaignId)
            throw new McpException("No session of this campaign has this id.");
        await writer.CheckLinksAsync(campaignId, loreIds, nextSceneIds, cancellation);
        await CheckStagingAsync(campaignId, mapId, ambianceId, cancellation);
        (_, Media? picture) = await writer.PictureAsync(imageId, cancellation);
        List<Scene> others = await database.Scenes.ListAsync(CampaignCollection.In<Scene>(campaignId), cancellation);
        Scene scene = new()
        {
            CampaignId = campaignId, Name = name.Trim(), SessionId = sessionId, Text = text, Reminders = reminders,
            LoreIds = [.. loreIds ?? []], NextIds = [.. nextSceneIds ?? []],
            ImageId = picture?.Id, MapId = NotEmpty(mapId), AmbianceId = NotEmpty(ambianceId),
            Position = After(others.Where(other => other.SessionId == sessionId).Select(other => other.Position)),
        };
        string created = await writer.AddAsync(AssistantHistory.SceneKind, scene, cancellation);
        await writer.TakeAsync(campaignId, [picture], cancellation);
        return created;
    }

    [McpServerTool(Name = "update_scene", Destructive = false, OpenWorld = false)]
    [Description("Changes a scene or a generic step. Each given field replaces the whole former one.")]
    public async Task<string> UpdateSceneAsync(
        string sceneId, [Description(VersionHelp)] int version, string? name = null,
        [Description("Markdown. " + Unchanged)] string? text = null, string? reminders = null,
        string[]? loreIds = null, string[]? nextSceneIds = null,
        [Description("Shown on the common screen. " + Clearable)] string? imageId = null, [Description(Clearable)] string? mapId = null,
        [Description(Clearable)] string? ambianceId = null, CancellationToken cancellation = default)
    {
        Scene current = await writer.InCampaignAsync(await database.Scenes.FindAsync(sceneId, cancellation), sceneId, cancellation);
        await writer.CheckLinksAsync(current.CampaignId, loreIds, nextSceneIds, cancellation);
        await CheckStagingAsync(current.CampaignId, mapId, ambianceId, cancellation);
        (object? image, Media? picture) = await writer.PictureAsync(imageId, cancellation);
        string saved = await writer.SaveAsync(AssistantHistory.SceneKind, current.CampaignId, current, version, name ?? current.Name, Given(
            ("name", name?.Trim()),
            ("text", text),
            ("reminders", reminders),
            ("loreIds", loreIds),
            ("nextIds", nextSceneIds),
            ("imageId", image),
            ("mapId", Link(mapId)),
            ("ambianceId", Link(ambianceId))), cancellation);
        await writer.TakeAsync(current.CampaignId, [picture], cancellation);
        return saved;
    }

    /// <summary>A picture already there may stay, even when its file is gone.</summary>
    private async Task<List<Media>> ImagesAsync(string[] ids, List<string> present, CancellationToken cancellation)
    {
        List<Media> images = [];
        foreach (string id in ids)
        {
            Media media = await writer.MediaAsync(id, cancellation);
            images.Add(present.Contains(media.Id) ? media : await writer.MediaAsync(media.Id, MediaKind.Image, cancellation));
        }
        return [.. images.DistinctBy(image => image.Id)];
    }

    private async Task<string> PawnAsync(string id, IEnumerable<string> images, CancellationToken cancellation)
    {
        string pawn = (await writer.MediaAsync(id, cancellation)).Id;
        return images.Contains(pawn) ? pawn : throw new McpException("pawnId must be one of the imageIds of the entry.");
    }

    private async Task CheckStagingAsync(string campaignId, string? mapId, string? ambianceId, CancellationToken cancellation)
    {
        if (NotEmpty(mapId) is { } map && (await database.Maps.FindAsync(map, cancellation))?.CampaignId != campaignId)
            throw Unknown(map);
        if (NotEmpty(ambianceId) is { } ambiance && (await database.Ambiances.FindAsync(ambiance, cancellation))?.CampaignId != campaignId)
            throw Unknown(ambiance);
    }
}
