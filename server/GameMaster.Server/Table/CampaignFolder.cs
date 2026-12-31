using System.IO.Compression;
using System.Security.Cryptography;
using GameMaster.Server.Ambiance.Settings;

namespace GameMaster.Server.Table;

/// <summary>The campaigns installed on this table: one folder each, with campagne.json and its media files.</summary>
public sealed class CampaignFolder(SettingsStore settings, ILogger<CampaignFolder> logger)
{
    /// <summary>Work in progress. Whatever is left there comes from an interrupted installation.</summary>
    private const string WorkPrefix = ".en-cours-";

    private readonly string _root = Path.Combine(settings.DataDirectory, "campagnes");

    public string MediaPath(string campaignId, CampaignContent.Media media) =>
        Path.Combine(_root, campaignId, "medias", media.FileName);

    public async Task<List<CampaignContent>> LoadAllAsync()
    {
        Directory.CreateDirectory(_root);
        foreach (string leftover in Directory.GetFileSystemEntries(_root, WorkPrefix + "*"))
            Remove(leftover);

        List<CampaignContent> campaigns = [];
        foreach (string folder in Directory.GetDirectories(_root))
        {
            try
            {
                await using FileStream file = File.OpenRead(Path.Combine(folder, CampaignContent.FileName));
                campaigns.Add(await CampaignContent.ReadAsync(file, CancellationToken.None));
            }
            catch (Exception exception) when (exception is CampaignException or IOException or UnauthorizedAccessException)
            {
                logger.LogWarning("Campagne illisible, ignorée : {Folder} ({Reason})", folder, exception.Message);
            }
        }
        return campaigns;
    }

    /// <summary>A path to receive a file, on the same disk as the campaigns.</summary>
    public string NewWorkPath() => Path.Combine(_root, WorkPrefix + Guid.NewGuid().ToString("N"));

    /// <summary>Unpacks aside, then replaces the version already here, if any.</summary>
    /// <returns>The campaign, and how many of its files were missing or damaged.</returns>
    public async Task<(CampaignContent Content, int Missing)> InstallAsync(string file, CancellationToken cancellation)
    {
        string work = NewWorkPath();
        try
        {
            CampaignContent content;
            int missing = 0;
            await using (ZipArchive archive = await OpenAsync(file, cancellation))
            {
                content = await CampaignContent.ReadAsync(archive, cancellation);
                Directory.CreateDirectory(Path.Combine(work, "medias"));
                await archive.GetEntry(CampaignContent.FileName)!
                    .ExtractToFileAsync(Path.Combine(work, CampaignContent.FileName), cancellation);
                foreach (CampaignContent.Media media in content.Medias.DistinctBy(media => media.Id))
                {
                    if (!await ExtractAsync(archive, media, Path.Combine(work, "medias", media.FileName), cancellation))
                        missing++;
                }
            }

            string target = Path.Combine(_root, content.Campaign.Id);
            string old = NewWorkPath();
            if (Directory.Exists(target))
                Directory.Move(target, old);
            Directory.Move(work, target);
            Remove(old);
            return (content, missing);
        }
        catch (InvalidDataException)
        {
            throw new CampaignException(Texts.Say($"Ce fichier de campagne est abîmé ou incomplet."));
        }
        finally
        {
            Remove(work);
        }
    }

    public void Delete(string campaignId) => Remove(Path.Combine(_root, campaignId));

    public static void Remove(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
        else
            File.Delete(path);
    }

    private async Task<bool> ExtractAsync(
        ZipArchive archive, CampaignContent.Media media, string target, CancellationToken cancellation)
    {
        if (archive.GetEntry(media.EntryName) is not { } entry)
        {
            logger.LogWarning("Média absent de la campagne : {Name}", media.Name);
            return false;
        }
        await entry.ExtractToFileAsync(target, cancellation);
        await using (FileStream file = File.OpenRead(target))
        {
            if (Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellation)) == media.Id)
                return true;
        }
        logger.LogWarning("Média abîmé dans la campagne : {Name}", media.Name);
        File.Delete(target);
        return false;
    }

    private static async Task<ZipArchive> OpenAsync(string file, CancellationToken cancellation)
    {
        try
        {
            return await ZipFile.OpenReadAsync(file, cancellation);
        }
        catch (InvalidDataException)
        {
            throw new CampaignException(Texts.Say($"Ce fichier n'est pas une campagne, ou il est incomplet."));
        }
    }
}
