using System.Security.Claims;
using System.Text.RegularExpressions;
using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using Atelier.Server.Library;
using Atelier.Server.Lore;
using Atelier.Server.Sessions;
using ModelContextProtocol;
using MongoDB.Bson;

namespace Atelier.Server.Assistant;

/// <summary>What the writing tools share: checks, links to other documents, and saves that can be undone.</summary>
public sealed partial class AssistantWriter(
    AtelierDatabase database, MediaCatalog catalog, AssistantHistory history, IHttpContextAccessor http)
{
    public const string VersionHelp = "The version that was read.";
    public const string Unchanged = "Leave out to keep it as it is.";
    public const string Clearable = "Leave out to keep it as it is, give an empty text to remove it.";
    private const int MaxLinks = 500;

    public string By => http.HttpContext?.User.Identity?.Name ?? "MCP";

    public string AccessId => http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    public async Task<string> AddAsync<T>(string kind, T document, CancellationToken cancellation)
        where T : CampaignDocument
    {
        await history.AddAsync(kind, document, By, cancellation);
        return $"Created \"{document.Name}\" (id {document.Id}), version {document.Version}.";
    }

    /// <summary>An image or a sound, from its id or the start of it.</summary>
    public async Task<Media> MediaAsync(string id, CancellationToken cancellation)
    {
        string start = id.Trim().ToLowerInvariant();
        List<Media> found = MediaId().IsMatch(start) ? await catalog.FindByStartAsync(start, cancellation) : [];
        return found.Count == 1 ? found[0] : throw new McpException($"No image or sound has the id {id}. Use search_media.");
    }

    /// <summary>One that can be used in a document: its file is there, and it is of the right kind.</summary>
    public async Task<Media> MediaAsync(string id, MediaKind kind, CancellationToken cancellation)
    {
        Media media = await MediaAsync(id, cancellation);
        if (media.Path is null)
            throw new McpException($"The file of \"{media.Name}\" is no longer in the library.");
        return media.Kind == kind
            ? media
            : throw new McpException($"\"{media.Name}\" is of the kind {MediaText.Of(media.Kind)}, and this takes {MediaText.Of(kind)}.");
    }

    public async Task<List<Media>> MediasAsync(IReadOnlyCollection<string>? ids, MediaKind kind, CancellationToken cancellation)
    {
        if (ids?.Count > MaxLinks)
            throw new McpException($"At most {MaxLinks} images or sounds.");
        List<Media> medias = [];
        foreach (string id in ids ?? [])
            medias.Add(await MediaAsync(id, kind, cancellation));
        return [.. medias.DistinctBy(media => media.Id)];
    }

    /// <summary>For a field that can be emptied: nothing to change, to remove, or the picture to put there.</summary>
    public async Task<(object? Value, Media? Media)> PictureAsync(string? id, CancellationToken cancellation)
    {
        if (id is null)
            return (null, null);
        if (id.Trim().Length == 0)
            return (BsonNull.Value, null);
        Media media = await MediaAsync(id, MediaKind.Image, cancellation);
        return (media.Id, media);
    }

    /// <summary>What a campaign uses has to be among its medias, or its file would leave without them.</summary>
    public async Task TakeAsync(string campaignId, IEnumerable<Media?> medias, CancellationToken cancellation)
    {
        foreach (Media? media in medias)
        {
            if (media is not null)
                await history.TakeMediaAsync(campaignId, media, By, cancellation);
        }
    }

    /// <summary>For the id of a document in a field that can be emptied.</summary>
    public static object? Link(string? id) => id is null ? null : id.Trim().Length == 0 ? BsonNull.Value : id;

    public static string? NotEmpty(string? id) => string.IsNullOrWhiteSpace(id) ? null : id;

    /// <summary>At least the length that <see cref="MediaText.ShortId"/> gives.</summary>
    [GeneratedRegex("^[0-9a-f]{12,64}$")]
    private static partial Regex MediaId();

    public async Task<string> SaveAsync<T>(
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
    public static BsonDocument Given(params ReadOnlySpan<(string Name, object? Value)> fields)
    {
        BsonDocument given = [];
        foreach ((string name, object? value) in fields)
        {
            if (value is not null)
                given.Add(name, value as BsonValue ?? BsonValue.Create(value));
        }
        return given;
    }

    public async Task<Campaign> CampaignAsync(string id, CancellationToken cancellation) =>
        await database.Campaigns.FindAsync(id, cancellation) ?? throw ReadingTools.UnknownCampaign();

    /// <summary>The contents of a deleted campaign are still there, but no longer to be changed.</summary>
    public async Task<T> InCampaignAsync<T>(T? document, string id, CancellationToken cancellation)
        where T : CampaignDocument =>
        document is not null && await database.Campaigns.ExistsAsync(document.CampaignId, cancellation) ? document : throw Unknown(id);

    public async Task CheckLinksAsync(string campaignId, string[]? loreIds, string[]? sceneIds, CancellationToken cancellation)
    {
        if (loreIds?.Length > MaxLinks || sceneIds?.Length > MaxLinks)
            throw new McpException($"At most {MaxLinks} links.");
        if (loreIds is { Length: > 0 })
            CheckKnown(loreIds, await database.Lore.ListAsync(CampaignCollection.In<LoreEntry>(campaignId), cancellation));
        if (sceneIds is { Length: > 0 })
            CheckKnown(sceneIds, await database.Scenes.ListAsync(CampaignCollection.In<Scene>(campaignId), cancellation));
    }

    public static void CheckKnown<T>(string[] ids, List<T> documents)
        where T : CampaignDocument
    {
        if (ids.Except(documents.Select(document => document.Id)).FirstOrDefault() is { } unknown)
            throw Unknown(unknown);
    }

    public static void Check(string name, params ReadOnlySpan<string> texts)
    {
        if (TextRules.Check(name, texts) is { } refusal)
            throw new McpException(refusal);
    }

    public static McpException Unknown(string id) => new($"No document has the id {id} in this campaign.");

    public static double After(IEnumerable<double> positions) => positions.DefaultIfEmpty(0).Max() + 1;
}
