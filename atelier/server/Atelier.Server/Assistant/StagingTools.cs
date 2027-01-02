using System.ComponentModel;
using Atelier.Server.Ambiances;
using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using Atelier.Server.Library;
using Atelier.Server.Maps;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using MongoDB.Bson;
using static Atelier.Server.Assistant.AssistantWriter;

namespace Atelier.Server.Assistant;

/// <summary>What surrounds a scene: ambiances, maps, and the items laid on them.</summary>
[McpServerToolType]
public sealed class StagingTools(AtelierDatabase database, AssistantWriter writer, Thumbnails thumbnails)
{
    private const string MusicHelp = "garder keeps what is playing, silence stops it, jouer plays mediaId, a sound of the kind musique. Volume from 0 to 100.";
    private const string BackgroundsHelp = "Looping sounds of the kind fond. Volume from 0 to 100.";
    private const string EffectsHelp = "Sounds of the kind effet, shown as buttons.";
    private const string LightHelp =
        "One to three colours as #rrggbb, a power from 0 to 100 and a movement: fixe (still), bougie (candle), flammes (flames), orage (storm), respiration (breathing), eau (water).";
    private const string GeneralHelp = "Offered in every scene, for when the game takes an unexpected turn.";
    private const string RowsHelp = "Leave out to follow the proportions of the picture.";
    private const string CoveredHelp = "Whether a map without rooms starts hidden, for the game master to reveal by hand.";
    private const string ShapeHelp = "The cells it takes, row by row, 8 by 8 at most: # for a taken one, . for a free one. [\"##\", \"#.\"] is a corner.";

    [McpServerTool(Name = "create_ambiance", Destructive = false, OpenWorld = false)]
    [Description("Adds an ambiance to a campaign: music, looping sounds, effects and light that start together. Then name it in a scene with update_scene.")]
    public async Task<string> CreateAmbianceAsync(
        string campaignId, string name, [Description(MusicHelp)] AmbianceMusic? music = null,
        [Description(BackgroundsHelp)] AmbianceBackground[]? backgrounds = null, [Description(EffectsHelp)] string[]? effectIds = null,
        [Description(LightHelp)] AmbianceLight? light = null, [Description(GeneralHelp)] bool general = false,
        CancellationToken cancellation = default)
    {
        await writer.CampaignAsync(campaignId, cancellation);
        Sounds sounds = await SoundsAsync(music, backgrounds, effectIds, cancellation);
        Ambiance blank = new() { CampaignId = campaignId, Name = name.Trim() };
        Ambiance ambiance = new()
        {
            CampaignId = campaignId, Name = name.Trim(), Music = sounds.Music ?? blank.Music, Backgrounds = sounds.Backgrounds ?? [],
            EffectIds = sounds.EffectIds ?? [], Light = light, General = general,
        };
        Refuse(CheckAmbiance(ambiance));
        string created = await writer.AddAsync(AssistantHistory.AmbianceKind, ambiance, cancellation);
        await writer.TakeAsync(campaignId, sounds.Medias, cancellation);
        return created;
    }

    [McpServerTool(Name = "update_ambiance", Destructive = false, OpenWorld = false)]
    [Description("Changes an ambiance. Each given field replaces the whole former one, lists included.")]
    public async Task<string> UpdateAmbianceAsync(
        string ambianceId, [Description(VersionHelp)] int version, string? name = null, [Description(MusicHelp)] AmbianceMusic? music = null,
        [Description(BackgroundsHelp)] AmbianceBackground[]? backgrounds = null, [Description(EffectsHelp)] string[]? effectIds = null,
        [Description(LightHelp)] AmbianceLight? light = null, [Description("True for an ambiance that leaves the lamps as they are.")] bool withoutLight = false,
        [Description(GeneralHelp)] bool? general = null, CancellationToken cancellation = default)
    {
        Ambiance current = await writer.InCampaignAsync(await database.Ambiances.FindAsync(ambianceId, cancellation), ambianceId, cancellation);
        Sounds sounds = await SoundsAsync(music, backgrounds, effectIds, cancellation);
        Refuse(CheckAmbiance(new Ambiance
        {
            CampaignId = current.CampaignId, Name = name ?? current.Name, Music = sounds.Music ?? current.Music,
            Backgrounds = sounds.Backgrounds ?? current.Backgrounds, EffectIds = sounds.EffectIds ?? current.EffectIds, Light = light ?? current.Light,
        }));
        string saved = await writer.SaveAsync(AssistantHistory.AmbianceKind, current.CampaignId, current, version, name ?? current.Name, Given(
            ("name", name?.Trim()),
            ("music", sounds.Music?.ToBsonDocument()),
            ("backgrounds", sounds.Backgrounds is { } list ? new BsonArray(list.Select(sound => sound.ToBsonDocument())) : null),
            ("effectIds", sounds.EffectIds),
            ("light", withoutLight ? BsonNull.Value : light?.ToBsonDocument()),
            ("general", general)), cancellation);
        await writer.TakeAsync(current.CampaignId, sounds.Medias, cancellation);
        return saved;
    }

    [McpServerTool(Name = "create_map", Destructive = false, OpenWorld = false)]
    [Description("Adds a map to a campaign, from a picture seen from above, or a plain grid without one. Then name it in a scene with update_scene.")]
    public async Task<string> CreateMapAsync(
        string campaignId, string name, string? imageId = null, [Description("How many cells across.")] int columns = 16,
        [Description(RowsHelp)] int? rows = null, [Description(CoveredHelp)] bool covered = false,
        [Description("The length of the side of a cell, or 0.")] double cellSize = 0, [Description("Such as m or ft.")] string unit = "",
        CancellationToken cancellation = default)
    {
        await writer.CampaignAsync(campaignId, cancellation);
        (_, Media? picture) = await writer.PictureAsync(imageId, cancellation);
        GameMap blank = new() { CampaignId = campaignId, Name = name.Trim() };
        GameMap map = new()
        {
            CampaignId = campaignId, Name = name.Trim(), ImageId = picture?.Id, Columns = columns,
            Rows = rows ?? RowsFor(columns, picture, blank), Covered = covered, CellSize = cellSize, Unit = unit.Trim(),
        };
        Refuse(CheckMap(map, map.Name, map.Columns, map.Rows, map.CellSize, map.Unit));
        string created = await writer.AddAsync(AssistantHistory.MapKind, map, cancellation);
        await writer.TakeAsync(campaignId, [picture], cancellation);
        return created;
    }

    [McpServerTool(Name = "update_map", Destructive = false, OpenWorld = false)]
    [Description("Changes the picture, the grid or the name of a map. Its rooms, tokens and items keep their places relative to the picture.")]
    public async Task<string> UpdateMapAsync(
        string mapId, [Description(VersionHelp)] int version, string? name = null, [Description(Clearable)] string? imageId = null,
        int? columns = null, [Description(RowsHelp)] int? rows = null, [Description(CoveredHelp)] bool? covered = null,
        double? cellSize = null, string? unit = null, CancellationToken cancellation = default)
    {
        GameMap current = await writer.InCampaignAsync(await database.Maps.FindAsync(mapId, cancellation), mapId, cancellation);
        (object? image, Media? picture) = await writer.PictureAsync(imageId, cancellation);
        int? height = rows;
        if (height is null && picture is not null)
            height = RowsFor(columns ?? current.Columns, picture, current);
        else if (height is null && columns is { } wanted)
            height = RowsFor(wanted, null, current);
        Refuse(CheckMap(
            current, name ?? current.Name, columns ?? current.Columns, height ?? current.Rows, cellSize ?? current.CellSize, unit ?? current.Unit));
        string saved = await writer.SaveAsync(AssistantHistory.MapKind, current.CampaignId, current, version, name ?? current.Name, Given(
            ("name", name?.Trim()),
            ("imageId", image),
            ("columns", columns),
            ("rows", height),
            ("covered", covered),
            ("cellSize", cellSize),
            ("unit", unit?.Trim())), cancellation);
        await writer.TakeAsync(current.CampaignId, [picture], cancellation);
        return saved;
    }

    [McpServerTool(Name = "create_map_item", Destructive = false, OpenWorld = false)]
    [Description("Adds an item that the game master can lay on the maps of a campaign: a table, a lamp, a chest.")]
    public async Task<string> CreateItemAsync(
        string campaignId, string name, [Description(ShapeHelp)] string[]? shape = null,
        [Description("Seen from above, on a transparent background if possible.")] string? imageId = null,
        [Description("Whether nobody can stand there.")] bool blocking = true, CancellationToken cancellation = default)
    {
        await writer.CampaignAsync(campaignId, cancellation);
        (_, Media? picture) = await writer.PictureAsync(imageId, cancellation);
        MapItem item = new() { CampaignId = campaignId, Name = name.Trim(), Shape = [.. shape ?? ["#"]], ImageId = picture?.Id, Blocking = blocking };
        Refuse(MapItemEndpoints.Check(item.Name, item.Shape));
        string created = await writer.AddAsync(AssistantHistory.MapItemKind, item, cancellation);
        await writer.TakeAsync(campaignId, [picture], cancellation);
        return created;
    }

    [McpServerTool(Name = "update_map_item", Destructive = false, OpenWorld = false)]
    [Description("Changes an item, on all the maps where it lies.")]
    public async Task<string> UpdateItemAsync(
        string itemId, [Description(VersionHelp)] int version, string? name = null, [Description(ShapeHelp)] string[]? shape = null,
        [Description(Clearable)] string? imageId = null, bool? blocking = null, CancellationToken cancellation = default)
    {
        MapItem current = await writer.InCampaignAsync(await database.MapItems.FindAsync(itemId, cancellation), itemId, cancellation);
        (object? image, Media? picture) = await writer.PictureAsync(imageId, cancellation);
        Refuse(MapItemEndpoints.Check(name ?? current.Name, [.. shape ?? [.. current.Shape]]));
        string saved = await writer.SaveAsync(AssistantHistory.MapItemKind, current.CampaignId, current, version, name ?? current.Name, Given(
            ("name", name?.Trim()),
            ("shape", shape),
            ("imageId", image),
            ("blocking", blocking)), cancellation);
        await writer.TakeAsync(current.CampaignId, [picture], cancellation);
        return saved;
    }

    /// <summary>The sounds with their whole ids. What was not given stays null.</summary>
    private sealed record Sounds(AmbianceMusic? Music, List<AmbianceBackground>? Backgrounds, List<string>? EffectIds, List<Media> Medias);

    private async Task<Sounds> SoundsAsync(
        AmbianceMusic? music, AmbianceBackground[]? backgrounds, string[]? effectIds, CancellationToken cancellation)
    {
        List<Media> medias = [];
        if (music is not null)
        {
            if (music.Mode == MusicMode.Play)
            {
                medias.Add(await writer.MediaAsync(NotEmpty(music.MediaId) ?? throw new McpException("jouer needs a mediaId."), MediaKind.Music, cancellation));
                music = music with { MediaId = medias[0].Id };
            }
            else
            {
                music = music with { MediaId = null };
            }
        }
        List<AmbianceBackground>? loops = backgrounds is null ? null : [];
        foreach (AmbianceBackground sound in backgrounds ?? [])
        {
            Media media = await writer.MediaAsync(sound.MediaId, MediaKind.Background, cancellation);
            medias.Add(media);
            if (loops!.All(one => one.MediaId != media.Id))
                loops!.Add(sound with { MediaId = media.Id });
        }
        List<Media> effects = await writer.MediasAsync(effectIds, MediaKind.Effect, cancellation);
        medias.AddRange(effects);
        return new(music, loops, effectIds is null ? null : [.. effects.Select(media => media.Id)], medias);
    }

    private static string? CheckAmbiance(Ambiance ambiance) => AmbianceEndpoints.Check(new AmbianceChanges(
        0, ambiance.Name, ambiance.Music, ambiance.Backgrounds, ambiance.EffectIds, ambiance.Light, ambiance.General));

    private static string? CheckMap(GameMap map, string name, int columns, int rows, double cellSize, string unit) => MapEndpoints.Check(new MapChanges(
        0, name, null, columns, rows, map.Rooms, map.Start, map.Tokens, map.Items, map.Covered, cellSize, unit));

    /// <summary>Square cells on the picture, or else the proportions that the map has.</summary>
    private int RowsFor(int columns, Media? picture, GameMap map)
    {
        double ratio = (picture is null ? null : thumbnails.RatioOf(picture)) ?? (double)map.Columns / map.Rows;
        return Math.Clamp((int)Math.Round(columns / ratio, MidpointRounding.AwayFromZero), 1, MapEndpoints.MaxCells);
    }

    private static void Refuse(string? reason)
    {
        if (reason is not null)
            throw new McpException(reason);
    }
}
