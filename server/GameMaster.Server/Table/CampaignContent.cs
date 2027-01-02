using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using GameMaster.Server.Characters;
using GameMaster.Server.Maps;
using Viginti.Rules;

namespace GameMaster.Server.Table;

/// <summary>Something about a campaign that cannot be done, with the reason to show.</summary>
public sealed class CampaignException(string reason) : Exception(reason);

/// <summary>
/// What the table reads in the campagne.json of a .vcampaign file, written by the workshop.
/// The rest of the file is kept on disk, for the screens to come.
/// </summary>
/// <param name="System">The rules of its game, or null when it was prepared without.</param>
public sealed partial record CampaignContent(
    int Format,
    DateTimeOffset ExportedAt,
    CampaignContent.Header Campaign,
    IReadOnlyList<CampaignContent.Session> Sessions,
    IReadOnlyList<CampaignContent.Scene> Scenes,
    IReadOnlyList<CampaignContent.Ambiance> Ambiances,
    IReadOnlyList<CampaignContent.Media> Medias,
    IReadOnlyList<CampaignContent.LoreEntry>? Lore = null,
    IReadOnlyList<CampaignContent.Map>? Maps = null,
    [property: JsonConverter(typeof(CampaignPackConverter))] SystemPack? System = null,
    IReadOnlyList<CampaignContent.MapItem>? MapItems = null)
{
    public const string FileName = "campagne.json";
    private const int KnownFormat = 1;
    private const long MaxLength = 200_000_000;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <param name="CoverId">The picture of its cover, or null.</param>
    public sealed record Header(string Id, string Name, string Game, string? CoverId = null);

    /// <param name="Truth">What is really going on. Markdown, for the game master alone, like the other texts.</param>
    public sealed record Session(
        string Id, string Name, double Position, string Truth = "", string KnownToPlayers = "", string Intention = "");

    /// <param name="SessionId">Null for a generic step, offered in every session.</param>
    /// <param name="ImageId">The picture shown on the common screen.</param>
    /// <param name="MapId">The map opened with the scene.</param>
    /// <param name="Text">Markdown. The entries it links to count among those of the scene.</param>
    /// <param name="Reminders">What must not be forgotten, one per line.</param>
    /// <param name="LoreIds">Useful entries that the text does not mention.</param>
    public sealed record Scene(
        string Id, string Name, string? SessionId, string? AmbianceId, string? ImageId, double Position,
        string Text = "", string Reminders = "", IReadOnlyList<string>? LoreIds = null, string? MapId = null);

    /// <param name="ImageId">Null for a plain plan: a grid and its rooms.</param>
    /// <param name="Start">Where the tokens of the players are at first.</param>
    /// <param name="Covered">Without any room: whether the players see nothing of it at first.</param>
    /// <param name="CellSize">The length of the side of a cell, or 0 when nobody said it.</param>
    public sealed record Map(
        string Id, string Name, string? ImageId, int Columns, int Rows,
        IReadOnlyList<MapRoom> Rooms, IReadOnlyList<MapToken> Tokens, MapPoint? Start = null, IReadOnlyList<PlacedItem>? Items = null,
        bool Covered = false, double CellSize = 0, string Unit = "");

    /// <summary>Measures go from 0 to 1 across the map.</summary>
    /// <param name="Visible">Whether the players see it from the start.</param>
    public sealed record MapRoom(string Id, string Name, double X, double Y, double Width, double Height, bool Visible);

    /// <summary>Someone other than the players. Its point is the top left corner of its cell.</summary>
    /// <param name="EntryId">The entry that gives its picture. Null in the files of an older workshop.</param>
    /// <param name="Hidden">Whether the players miss it at first, even in a room that they see.</param>
    public sealed record MapToken(string Id, string Name, double X, double Y, string? EntryId = null, bool Hidden = false);

    /// <summary>A table, a lamp, a chest, described once for all the maps.</summary>
    /// <param name="Shape">The cells it takes, row by row: <c>["##", "#."]</c> for a corner.</param>
    /// <param name="Blocking">Whether nobody can stand there.</param>
    public sealed record MapItem(string Id, string Name, IReadOnlyList<string> Shape, string? ImageId, bool Blocking);

    /// <summary>Its point is the top left corner of the cells it takes once turned.</summary>
    /// <param name="Turns">Quarters of a turn, clockwise.</param>
    public sealed record PlacedItem(string Id, string ItemId, double X, double Y, int Turns = 0, bool Hidden = false);

    /// <param name="Type">"pnj", "lieu", "groupe" or "secret".</param>
    /// <param name="Text">Markdown. A link to another entry is written <c>[@Name](fiche:id)</c>.</param>
    /// <param name="KnownToPlayers">They may see its name, never its texts.</param>
    /// <param name="Rolls">Useful rolls, one per line.</param>
    /// <param name="ImageIds">Null in the files of an older workshop.</param>
    /// <param name="PawnId">The picture that stands for it on the maps, or null.</param>
    public sealed record LoreEntry(
        string Id, string Type, string Name, string Text = "", bool KnownToPlayers = false, string Acting = "", string Rolls = "",
        IReadOnlyList<string>? ImageIds = null, string? PawnId = null);

    /// <param name="General">For when the game takes an unexpected turn.</param>
    /// <param name="Light">Null leaves the lamps as they are.</param>
    public sealed record Ambiance(
        string Id, string Name, Music Music, IReadOnlyList<Background> Backgrounds, IReadOnlyList<string> EffectIds, bool General,
        Light? Light = null);

    /// <param name="Color">As #rrggbb.</param>
    /// <param name="Power">From 0 to 100.</param>
    /// <param name="Movement">"fixe", "bougie", "flammes", "orage", "respiration" or "eau". Null in the files of an older workshop.</param>
    /// <param name="Color2">The second and the third colours are optional.</param>
    public sealed record Light(string Color, float Power, string? Movement = null, string? Color2 = null, string? Color3 = null);

    /// <param name="Mode">"garder", "silence" or "jouer".</param>
    /// <param name="Volume">From 0 to 100.</param>
    public sealed record Music(string Mode, string? MediaId, float Volume);

    public sealed record Background(string MediaId, float Volume);

    /// <param name="Id">The SHA-256 of the file.</param>
    /// <param name="Kind">"image", "musique", "fond" or "effet".</param>
    /// <param name="Path">Null when the workshop had lost the file.</param>
    public sealed record Media(string Id, string Name, string Kind, string? Path, long Size)
    {
        public string FileName => Id + global::System.IO.Path.GetExtension(Path)?.ToLowerInvariant();
        public string EntryName => $"medias/{FileName}";
    }

    public static async Task<CampaignContent> ReadAsync(ZipArchive archive, CancellationToken cancellation)
    {
        if (archive.GetEntry(FileName) is not { Length: <= MaxLength } entry)
            throw new CampaignException(Texts.Say($"Ce fichier n'est pas une campagne."));
        await using Stream stream = await entry.OpenAsync(cancellation);
        return await ReadAsync(stream, cancellation);
    }

    public static async Task<CampaignContent> ReadAsync(Stream stream, CancellationToken cancellation)
    {
        try
        {
            using JsonDocument json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellation);
            // Checked first: the rest of a newer file may not have the expected shape.
            if (json.RootElement.TryGetProperty("format", out JsonElement format) && format.GetInt32() > KnownFormat)
                throw new CampaignException(Texts.Say($"Ce fichier vient d'une version plus récente de Viginti. Mets la table à jour, puis réessaie."));
            CampaignContent? content = json.Deserialize<CampaignContent>(Options);
            // The identifiers become names of folders and files.
            if (content is not null
                && Identifier().IsMatch(content.Campaign.Id)
                && content.Medias.All(media => MediaFileName().IsMatch(media.FileName))
                && (content.Maps ?? []).All(map => map is { Columns: > 0, Rows: > 0 })
                && (content.MapItems ?? []).All(item => ItemShape.IsValid(item.Shape)))
                return content;
        }
        catch (PackException problem)
        {
            throw new CampaignException(Texts.Say($"Le système de jeu de cette campagne ne peut pas être lu. {problem.Message}"));
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException)
        {
            // Told below.
        }
        throw new CampaignException(Texts.Say($"Ce fichier de campagne est abîmé."));
    }

    public static bool IsIdentifier(string id) => Identifier().IsMatch(id);

    [GeneratedRegex(@"\A[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}\z")]
    private static partial Regex Identifier();

    [GeneratedRegex(@"\A[0-9a-f]{64}(\.[a-z0-9]{1,8})?\z")]
    private static partial Regex MediaFileName();
}
