using System.Globalization;
using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Atelier.Server.Ambiances;
using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using Atelier.Server.Library;
using Atelier.Server.Lore;
using Atelier.Server.Maps;
using Atelier.Server.Sessions;

namespace Atelier.Server.Assistant;

/// <summary>A campaign with its contents, in the order of the workshop.</summary>
public sealed class CampaignContent(
    Campaign campaign, List<LoreEntry> lore, List<Session> sessions, List<Scene> scenes, List<Ambiance> ambiances, List<GameMap> maps, List<MapItem> items)
{
    public Campaign Campaign => campaign;

    public IReadOnlyList<LoreEntry> Lore { get; } = [.. lore.OrderBy(entry => entry.Type).ThenBy(entry => entry.Name, StringComparer.Ordinal)];

    public IReadOnlyList<Session> Sessions { get; } = [.. sessions.OrderBy(one => one.Position).ThenBy(one => one.Id, StringComparer.Ordinal)];

    public IReadOnlyList<Scene> Scenes { get; } = [.. scenes.OrderBy(one => one.Position).ThenBy(one => one.Id, StringComparer.Ordinal)];

    public static async Task<CampaignContent?> ReadAsync(AtelierDatabase database, string id, CancellationToken cancellation)
    {
        if (await database.Campaigns.FindAsync(id, cancellation) is not { } campaign)
            return null;
        Task<List<LoreEntry>> lore = database.Lore.ListAsync(CampaignCollection.In<LoreEntry>(id), cancellation);
        Task<List<Session>> sessions = database.Sessions.ListAsync(CampaignCollection.In<Session>(id), cancellation);
        Task<List<Scene>> scenes = database.Scenes.ListAsync(CampaignCollection.In<Scene>(id), cancellation);
        Task<List<Ambiance>> ambiances = database.Ambiances.ListAsync(CampaignCollection.In<Ambiance>(id), cancellation);
        Task<List<GameMap>> maps = database.Maps.ListAsync(CampaignCollection.In<GameMap>(id), cancellation);
        Task<List<MapItem>> items = database.MapItems.ListAsync(CampaignCollection.In<MapItem>(id), cancellation);
        return new CampaignContent(campaign, await lore, await sessions, await scenes, await ambiances, await maps, await items);
    }

    /// <summary>One block per document: the campaign, its lore, each session followed by its scenes, the generic steps, then what stages them.</summary>
    public IEnumerable<(string Id, string Name, string Block)> Blocks()
    {
        yield return (campaign.Id, campaign.Name, DocumentText.Of(campaign));
        foreach (LoreEntry entry in Lore)
            yield return (entry.Id, entry.Name, DocumentText.Of(entry));
        foreach (Session session in Sessions)
        {
            yield return (session.Id, session.Name, DocumentText.Of(session));
            foreach (Scene scene in Scenes.Where(scene => scene.SessionId == session.Id))
                yield return (scene.Id, scene.Name, DocumentText.Of(scene));
        }
        foreach (Scene scene in Scenes.Where(scene => Sessions.All(session => session.Id != scene.SessionId)))
            yield return (scene.Id, scene.Name, DocumentText.Of(scene));
        foreach (Ambiance ambiance in ambiances.OrderBy(one => one.Name, StringComparer.Ordinal))
            yield return (ambiance.Id, ambiance.Name, DocumentText.Of(ambiance));
        foreach (GameMap map in maps.OrderBy(one => one.Name, StringComparer.Ordinal))
            yield return (map.Id, map.Name, DocumentText.Of(map));
        foreach (MapItem item in items.OrderBy(one => one.Name, StringComparer.Ordinal))
            yield return (item.Id, item.Name, DocumentText.Of(item));
    }
}

/// <summary>The documents as an assistant reads them: tags for the fields, and the texts left as they are.</summary>
public static partial class DocumentText
{
    public static string Of(Campaign campaign) => Block(
        "campaign", campaign, campaign.Name, [("game", campaign.Game), ("coverId", MediaText.ShortId(campaign.CoverId))], [("text", campaign.Text)]);

    public static string Of(LoreEntry entry) => Block(
        "entry", entry, entry.Name,
        [
            ("type", JsonSerializer.Serialize(entry.Type).Trim('"')),
            ("knownToPlayers", entry.KnownToPlayers ? "true" : "false"),
            ("imageIds", entry.ImageIds.Count > 0 ? MediaText.ShortIds(entry.ImageIds) : null),
            ("pawnId", MediaText.ShortId(entry.PawnId)),
        ],
        entry.Type == LoreType.Npc
            ? [("text", entry.Text), ("acting", entry.Acting), ("rolls", entry.Rolls)]
            : [("text", entry.Text)]);

    public static string Of(Session session) => Block(
        "session", session, session.Name,
        [("date", session.Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("shape", JsonSerializer.Serialize(session.Shape).Trim('"'))],
        [("truth", session.Truth), ("knownToPlayers", session.KnownToPlayers), ("intention", session.Intention)]);

    public static string Of(Scene scene) => Block(
        "scene", scene, scene.Name,
        [
            ("sessionId", scene.SessionId),
            ("genericStep", scene.SessionId is null ? "true" : null),
            ("loreIds", scene.LoreIds.Count > 0 ? string.Join(' ', scene.LoreIds) : null),
            ("nextSceneIds", scene.NextIds.Count > 0 ? string.Join(' ', scene.NextIds) : null),
            ("imageId", MediaText.ShortId(scene.ImageId)),
            ("mapId", scene.MapId),
            ("ambianceId", scene.AmbianceId),
        ],
        [("text", scene.Text), ("reminders", scene.Reminders)]);

    public static string Of(Ambiance ambiance) => Block(
        "ambiance", ambiance, ambiance.Name,
        [("general", ambiance.General ? "true" : "false")],
        [
            ("music", JsonSerializer.Serialize(ambiance.Music with { MediaId = MediaText.ShortId(ambiance.Music.MediaId) }, Json)),
            ("backgrounds", ambiance.Backgrounds.Count == 0 ? "" : JsonSerializer.Serialize(
                ambiance.Backgrounds.Select(sound => sound with { MediaId = MediaText.ShortId(sound.MediaId) }), Json)),
            ("effectIds", MediaText.ShortIds(ambiance.EffectIds)),
            ("light", ambiance.Light is null ? "" : JsonSerializer.Serialize(ambiance.Light, Json)),
        ]);

    public static string Of(GameMap map) => Block(
        "map", map, map.Name,
        [
            ("imageId", MediaText.ShortId(map.ImageId)),
            ("columns", map.Columns.ToString(CultureInfo.InvariantCulture)),
            ("rows", map.Rows.ToString(CultureInfo.InvariantCulture)),
            ("cellSize", map.CellSize > 0 ? $"{map.CellSize.ToString(CultureInfo.InvariantCulture)} {map.Unit}".Trim() : null),
            ("covered", map.Covered ? "true" : null),
        ],
        [
            ("rooms", string.Join(", ", map.Rooms.Select(room => room.Name))),
            ("tokens", string.Join(", ", map.Tokens.Select(token => token.Name))),
        ]);

    public static string Of(MapItem item) => Block(
        "item", item, item.Name,
        [("imageId", MediaText.ShortId(item.ImageId)), ("shape", string.Join(' ', item.Shape)), ("blocking", item.Blocking ? "true" : "false")],
        []);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Lower case and without accents, with the names of the linked entries rather than their ids.</summary>
    public static string Searchable(string text) => Plain(Link().Replace(text, "$1"));

    public static string Plain(string text) => string.Concat(text
        .Normalize(NormalizationForm.FormD)
        .Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)).ToLowerInvariant();

    /// <summary>Cuts a long reading into pages, between two blocks.</summary>
    public static string Page(IEnumerable<string> blocks, int page, int length = 60_000)
    {
        List<StringBuilder> pages = [new()];
        foreach (string block in blocks)
        {
            if (pages[^1].Length > 0 && pages[^1].Length + block.Length > length)
                pages.Add(new StringBuilder());
            pages[^1].Append(block).Append('\n');
        }
        return page < 1 || page > pages.Count
            ? $"There is no page {page}: the last one is {pages.Count}."
            : $"Page {page} of {pages.Count}{(page < pages.Count ? $". Ask for page {page + 1} to read on" : "")}.\n\n{pages[page - 1]}";
    }

    private static string Block(
        string tag, VersionedDocument document, string name, (string Name, string? Value)[] attributes, (string Name, string Text)[] texts)
    {
        StringBuilder block = new();
        block.Append($"<{tag} id=\"{document.Id}\" version=\"{document.Version}\" name=\"{SecurityElement.Escape(name)}\"");
        foreach ((string attribute, string? value) in attributes)
        {
            if (value is not null)
                block.Append($" {attribute}=\"{SecurityElement.Escape(value)}\"");
        }
        block.Append(">\n");
        foreach ((string field, string text) in texts)
        {
            if (text.Length > 0)
                block.Append($"<{field}>\n{text}\n</{field}>\n");
        }
        return block.Append($"</{tag}>").ToString();
    }

    [GeneratedRegex(@"\[@((?:\\.|[^\]\\])*)\]\(fiche:[\w-]+\)")]
    private static partial Regex Link();
}
