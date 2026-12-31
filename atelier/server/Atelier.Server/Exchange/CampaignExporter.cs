using System.IO.Compression;
using System.Text.Json;
using Atelier.Server.Library;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

namespace Atelier.Server.Exchange;

public sealed class CampaignExporter(LibraryFolder folder, IOptions<JsonOptions> json, ILogger<CampaignExporter> logger)
{
    private readonly JsonSerializerOptions _options = json.Value.SerializerOptions;

    /// <summary>Written straight to the network: nothing is kept on the server's disk.</summary>
    public async Task WriteAsync(CampaignContent content, Stream output, CancellationToken cancellation)
    {
        await using ZipArchive archive = await ZipArchive.CreateAsync(output, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, cancellation);
        await CampaignFile.WriteContentAsync(archive, content, _options, cancellation);
        foreach (Media media in content.Medias.Where(media => media.Path is not null))
        {
            FileStream file;
            try
            {
                file = File.OpenRead(folder.FullPath(media.Path!));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning("Absent de l’export : {Path} ({Reason})", media.Path, error.Message);
                continue;
            }
            await using (file)
            {
                await using Stream entry = await archive.CreateEntry(CampaignFile.NameOf(media), CampaignFile.CompressionFor(media.Path!)).OpenAsync(cancellation);
                await file.CopyToAsync(entry, cancellation);
            }
        }
    }
}
