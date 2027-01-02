using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Atelier.Server.Ambiances;
using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using Atelier.Server.Library;
using Atelier.Server.Lore;
using Atelier.Server.Maps;
using Atelier.Server.Sessions;
using Atelier.Server.Systems;
using Viginti.Rules;

namespace Atelier.Server.Exchange;

/// <summary>Everything a campaign is made of, as written in the exchange file. The media files come next to it.</summary>
/// <param name="MapItems">Null in a file from before they existed.</param>
/// <param name="System">The pack of its game: the table needs nothing else to play it.</param>
public sealed partial record CampaignContent(
    int Format,
    DateTime ExportedAt,
    Campaign Campaign,
    List<LoreEntry> Lore,
    List<Ambiance> Ambiances,
    List<GameMap> Maps,
    List<Session> Sessions,
    List<Scene> Scenes,
    List<Media> Medias,
    [property: JsonConverter(typeof(CampaignPackConverter))] SystemPack? System = null,
    List<MapItem>? MapItems = null)
{
    /// <summary>To raise when an older application would misread the file.</summary>
    public const int CurrentFormat = 1;

    private IEnumerable<CampaignDocument> Documents => [.. Lore, .. Ambiances, .. Maps, .. MapItems ?? [], .. Sessions, .. Scenes];

    public static async Task<CampaignContent?> ReadAsync(
        AtelierDatabase database, MediaCatalog catalog, SystemCatalog systems, string campaignId, CancellationToken cancellation)
    {
        if (await database.Campaigns.FindAsync(campaignId, cancellation) is not { } campaign)
            return null;
        List<Session> sessions = await database.Sessions.ListAsync(CampaignCollection.In<Session>(campaignId), cancellation);
        List<Scene> scenes = await database.Scenes.ListAsync(CampaignCollection.In<Scene>(campaignId), cancellation);
        HashSet<string> sessionIds = [.. sessions.Select(session => session.Id)];
        return new(
            CurrentFormat,
            DateTime.UtcNow,
            campaign,
            await database.Lore.ListAsync(CampaignCollection.In<LoreEntry>(campaignId), cancellation),
            await database.Ambiances.ListAsync(CampaignCollection.In<Ambiance>(campaignId), cancellation),
            await database.Maps.ListAsync(CampaignCollection.In<GameMap>(campaignId), cancellation),
            sessions,
            // The scenes of a deleted session are only kept to come back with it.
            [.. scenes.Where(scene => scene.SessionId is null || sessionIds.Contains(scene.SessionId))],
            await catalog.GetAsync(campaign.MediaIds, cancellation),
            await systems.FindAsync(campaign.Game, cancellation),
            await database.MapItems.ListAsync(CampaignCollection.In<MapItem>(campaignId), cancellation));
    }

    /// <summary>Whether the identifiers are safe to use in addresses, paths and links.</summary>
    public bool IsConsistent()
    {
        string[] ids = [Campaign.Id, .. Documents.Select(document => document.Id)];
        return ids.All(id => WholeIdentifier().IsMatch(id))
            && ids.Distinct().Count() == ids.Length
            && PackFile.IsIdentifier(Campaign.Game)
            && (System is null || System.Id == Campaign.Game)
            && Documents.All(document => document.CampaignId == Campaign.Id)
            && (MapItems ?? []).All(item => MapItem.IsShape(item.Shape))
            && Medias.All(media => MediaIdentifier().IsMatch(media.Id));
    }

    /// <summary>The same campaign with identifiers of its own. Links, also inside the texts, follow.</summary>
    public CampaignContent Copy(string name, JsonSerializerOptions options)
    {
        Dictionary<string, string> ids = Documents.Select(document => document.Id).Append(Campaign.Id)
            .ToDictionary(id => id, _ => Guid.CreateVersion7().ToString());
        string json = Identifier().Replace(
            JsonSerializer.Serialize(this, options), match => ids.GetValueOrDefault(match.Value, match.Value));
        CampaignContent copy = JsonSerializer.Deserialize<CampaignContent>(json, options)!;
        copy.Campaign.Name = name.Length > TextRules.NameLength ? name[^TextRules.NameLength..] : name;
        return copy;
    }

    [GeneratedRegex("[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}")]
    private static partial Regex Identifier();

    [GeneratedRegex(@"\A[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}\z")]
    private static partial Regex WholeIdentifier();

    [GeneratedRegex(@"\A[0-9a-f]{64}\z")]
    private static partial Regex MediaIdentifier();
}
