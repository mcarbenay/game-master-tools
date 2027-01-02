using System.IO.Compression;
using System.Text.Json;
using Atelier.Server.Library;
using Atelier.Server.Systems;

namespace Atelier.Server.Exchange;

/// <summary>A file that cannot be imported, with the reason to show.</summary>
public sealed class CampaignFileException(string reason) : Exception(reason);

/// <summary>
/// A .vcampaign file: a zip with the texts in campagne.json, and the images and sounds under their identifier.
/// </summary>
public static class CampaignFile
{
    private const string ContentName = "campagne.json";
    private const long MaxContentLength = 200_000_000;

    /// <summary>As the application's own, but a file from elsewhere may lack anything: better refuse it than store half of it.</summary>
    public static JsonSerializerOptions Strict(JsonSerializerOptions options) =>
        new(options) { RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true };

    /// <summary>Already compressed by their own format, except for a few.</summary>
    public static CompressionLevel CompressionFor(string path) =>
        Path.GetExtension(path).Equals(".wav", StringComparison.OrdinalIgnoreCase) ? CompressionLevel.Fastest : CompressionLevel.NoCompression;

    public static string NameOf(Media media) => $"medias/{media.Id}{Path.GetExtension(media.Path)?.ToLowerInvariant()}";

    public static async Task WriteContentAsync(
        ZipArchive archive, CampaignContent content, JsonSerializerOptions options, CancellationToken cancellation)
    {
        await using Stream entry = await archive.CreateEntry(ContentName).OpenAsync(cancellation);
        await JsonSerializer.SerializeAsync(entry, content, options, cancellation);
    }

    /// <summary>Throws a <see cref="CampaignFileException"/> when the file is not a campaign that can be read here.</summary>
    public static async Task<CampaignContent> ReadContentAsync(
        ZipArchive archive, JsonSerializerOptions options, CancellationToken cancellation)
    {
        if (archive.GetEntry(ContentName) is not { Length: <= MaxContentLength } entry)
            throw new CampaignFileException(Texts.Say($"Ce fichier n’est pas une campagne."));
        await using Stream stream = await entry.OpenAsync(cancellation);
        using JsonDocument json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellation);
        // Checked first: the rest of a newer file may not have the expected shape.
        if (json.RootElement.TryGetProperty("format", out JsonElement format) && format.GetInt32() > CampaignContent.CurrentFormat)
            throw new CampaignFileException(Texts.Say($"Ce fichier vient d’une version plus récente de Viginti. Mets cet atelier à jour, puis réessaie."));
        CampaignContent? content = json.Deserialize<CampaignContent>(options);
        try
        {
            if (content?.System is { } system)
                PackFile.Check(system);
        }
        catch (PackException problem)
        {
            throw new CampaignFileException(Texts.Say($"Le système de jeu de cette campagne est abîmé. {problem.Message}"));
        }
        return content?.IsConsistent() == true ? content : throw new CampaignFileException(Texts.Say($"Ce fichier de campagne est abîmé."));
    }
}
