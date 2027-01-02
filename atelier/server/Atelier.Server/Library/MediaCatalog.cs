using System.Text.RegularExpressions;
using Atelier.Server.Data;
using MongoDB.Driver;

namespace Atelier.Server.Library;

public sealed record MediaPage(long Total, List<Media> Items);

/// <summary>The descriptions of the files, and the memory of the files already read.</summary>
public sealed class MediaCatalog(AtelierDatabase database)
{
    public const int PageSize = 60;

    private static readonly FilterDefinitionBuilder<Media> Filter = Builders<Media>.Filter;
    private static readonly Collation French = new("fr", strength: CollationStrength.Primary, numericOrdering: true);

    private readonly IMongoCollection<Media> _medias = database.MediaDocuments;
    private readonly IMongoCollection<MediaFile> _files = database.MediaFiles;

    /// <param name="among">Only these ones, or null for the whole library.</param>
    public async Task<MediaPage> SearchAsync(
        string? query, MediaKind? kind, int skip, CancellationToken cancellation, IEnumerable<string>? among = null, bool withoutTags = false)
    {
        // A file that has disappeared is only of interest to the campaigns that use it.
        FilterDefinition<Media> filter = Filter.Ne(media => media.Path, null);
        if (kind is not null)
            filter &= Filter.Eq(media => media.Kind, kind);
        if (among is not null)
            filter &= Filter.In(media => media.Id, among);
        if (withoutTags)
            filter &= Filter.Size(media => media.Tags, 0);
        foreach (string word in PlainText.From(query ?? "").Split([' ', ','], StringSplitOptions.RemoveEmptyEntries))
            filter &= Filter.Regex(media => media.SearchText, new Regex(Regex.Escape(word)));

        Task<long> total = _medias.CountDocumentsAsync(filter, cancellationToken: cancellation);
        List<Media> items = await _medias.Find(filter, new FindOptions { Collation = French })
            .SortBy(media => media.Name).ThenBy(media => media.Id)
            .Skip(skip).Limit(PageSize)
            .ToListAsync(cancellation);
        return new(await total, items);
    }

    public Task<List<Media>> GetAsync(IEnumerable<string> ids, CancellationToken cancellation) =>
        _medias.Find(Filter.In(media => media.Id, ids)).ToListAsync(cancellation);

    public async Task<Media?> FindAsync(string id, CancellationToken cancellation) =>
        await _medias.Find(media => media.Id == id).FirstOrDefaultAsync(cancellation);

    /// <summary>Those whose id starts this way, two at most: enough to know whether there is only one.</summary>
    public Task<List<Media>> FindByStartAsync(string start, CancellationToken cancellation) =>
        _medias.Find(Filter.Regex(media => media.Id, new Regex($"^{Regex.Escape(start)}"))).Limit(2).ToListAsync(cancellation);

    /// <summary>After a change of name or of keywords made elsewhere than on the page of the library.</summary>
    public async Task RefreshSearchAsync(string id, CancellationToken cancellation)
    {
        if (await FindAsync(id, cancellation) is { } media)
            await MoveAsync(media, media.Path, cancellation);
    }

    public Task<List<MediaFile>> ListFilesAsync(CancellationToken cancellation) =>
        _files.Find(Builders<MediaFile>.Filter.Empty).ToListAsync(cancellation);

    /// <summary>Links a file to its description, which is created if this content was never seen.</summary>
    public async Task<Media> RegisterAsync(MediaFile file, MediaKind kind, CancellationToken cancellation)
    {
        string name = FileConventions.TitleOf(file.Path);
        try
        {
            await _medias.InsertOneAsync(
                new Media
                {
                    Id = file.MediaId,
                    Name = name,
                    Kind = kind,
                    Path = file.Path,
                    Size = file.Size,
                    SearchText = Media.BuildSearchText(name, [], file.Path),
                },
                cancellationToken: cancellation);
        }
        catch (MongoWriteException error) when (error.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // Already described: its name and keywords are kept.
        }
        await _files.ReplaceOneAsync(
            known => known.Path == file.Path, file, new ReplaceOptions { IsUpsert = true }, cancellation);

        Media media = (await FindAsync(file.MediaId, cancellation))!;
        return media.Path is null ? await MoveAsync(media, file.Path, cancellation) : media;
    }

    /// <summary>Descriptions that come from another workshop. Those already known here stay as they are.</summary>
    public async Task DescribeAsync(IEnumerable<Media> medias, CancellationToken cancellation)
    {
        List<Media> incoming = [.. medias];
        HashSet<string> known = [.. (await GetAsync(incoming.Select(media => media.Id), cancellation)).Select(media => media.Id)];
        foreach (Media media in incoming.Where(media => !known.Contains(media.Id)))
        {
            Media description = new()
            {
                Id = media.Id,
                Name = media.Name,
                Kind = media.Kind,
                Tags = media.Tags,
                Size = media.Size,
                SearchText = Media.BuildSearchText(media.Name, media.Tags, null),
            };
            await _medias.InsertOneAsync(description, cancellationToken: cancellation);
        }
    }

    public Task ForgetFilesAsync(IReadOnlyCollection<string> paths, CancellationToken cancellation) =>
        _files.DeleteManyAsync(Builders<MediaFile>.Filter.In(file => file.Path, paths), cancellation);

    /// <summary>After a reading: points each description to a file that exists, or to none.</summary>
    public async Task UpdatePathsAsync(CancellationToken cancellation)
    {
        ILookup<string, string> paths = (await ListFilesAsync(cancellation)).ToLookup(file => file.MediaId, file => file.Path);
        foreach (Media media in await _medias.Find(Filter.Empty).ToListAsync(cancellation))
        {
            if (media.Path is null ? paths.Contains(media.Id) : !paths[media.Id].Contains(media.Path))
                await MoveAsync(media, paths[media.Id].Order(StringComparer.Ordinal).FirstOrDefault(), cancellation);
        }
    }

    /// <summary>The version stays: a file that moves must not refuse the changes of someone who is typing.</summary>
    private Task<Media> MoveAsync(Media media, string? path, CancellationToken cancellation) =>
        _medias.FindOneAndUpdateAsync(
            Filter.Eq(other => other.Id, media.Id),
            Builders<Media>.Update
                .Set(other => other.Path, path)
                .Set(other => other.SearchText, Media.BuildSearchText(media.Name, media.Tags, path)),
            new FindOneAndUpdateOptions<Media> { ReturnDocument = ReturnDocument.After },
            cancellation);
}
