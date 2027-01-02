using MongoDB.Driver;

namespace Atelier.Server.Data;

public enum SaveOutcome
{
    Saved,
    Outdated,
    Missing,
}

/// <param name="Current">The saved document, or the newer one that caused the refusal.</param>
public sealed record SaveResult<T>(SaveOutcome Outcome, T? Current)
    where T : VersionedDocument;

public sealed class VersionedCollection<T>(IMongoCollection<T> collection)
    where T : VersionedDocument
{
    private static readonly FilterDefinitionBuilder<T> Filter = Builders<T>.Filter;
    private static readonly FindOneAndUpdateOptions<T> ReturnUpdated = new() { ReturnDocument = ReturnDocument.After };

    public Task<List<T>> ListAsync(FilterDefinition<T> scope, CancellationToken cancellation) =>
        collection.Find(scope & Live).ToListAsync(cancellation);

    /// <summary>When something last changed there, deletions included. Null when there never was anything.</summary>
    public async Task<DateTime?> LastChangeAsync(FilterDefinition<T> scope, CancellationToken cancellation) =>
        await collection.Find(scope)
            .SortByDescending(document => document.UpdatedAt)
            .Project(document => (DateTime?)document.UpdatedAt)
            .FirstOrDefaultAsync(cancellation);

    public Task<long> CountAsync(FilterDefinition<T> scope, CancellationToken cancellation) =>
        collection.CountDocumentsAsync(scope & Live, cancellationToken: cancellation);

    public Task<bool> ExistsAsync(string id, CancellationToken cancellation) =>
        collection.Find(WithId(id) & Live).AnyAsync(cancellation);

    public async Task<T?> FindAsync(string id, CancellationToken cancellation) =>
        await collection.Find(WithId(id) & Live).FirstOrDefaultAsync(cancellation);

    /// <summary>For changes that cannot erase someone else's, such as adding to a list. The version stays.</summary>
    public Task PatchAsync(string id, UpdateDefinition<T> changes, CancellationToken cancellation) =>
        collection.UpdateOneAsync(WithId(id) & Live, changes, cancellationToken: cancellation);

    public Task InsertAsync(T document, CancellationToken cancellation) =>
        collection.InsertOneAsync(document, cancellationToken: cancellation);

    /// <summary>
    /// Makes these documents the only live ones of the scope. Their versions grow past the ones they replace,
    /// so that a page still open on the old content cannot save over the new one.
    /// </summary>
    public async Task ReplaceAllAsync(FilterDefinition<T> scope, IReadOnlyCollection<T> documents, CancellationToken cancellation)
    {
        await PutAsync(scope, documents, cancellation);
        FilterDefinition<T> others = scope & Live & Filter.Nin(document => document.Id, documents.Select(document => document.Id));
        await collection.UpdateManyAsync(
            others, Stamp(Builders<T>.Update.Set(document => document.DeletedAt, DateTime.UtcNow)), cancellationToken: cancellation);
    }

    /// <summary>Adds documents, or replaces those of the scope that have the same id, deleted ones included.</summary>
    public async Task PutAsync(FilterDefinition<T> scope, IReadOnlyCollection<T> documents, CancellationToken cancellation)
    {
        if (documents.Count == 0)
            return;
        Dictionary<string, int> versions = (await collection
            .Find(scope & Filter.In(document => document.Id, documents.Select(document => document.Id)))
            .Project(document => new { document.Id, document.Version })
            .ToListAsync(cancellation)).ToDictionary(known => known.Id, known => known.Version);
        foreach (T document in documents)
            document.Version = Math.Max(document.Version, versions.GetValueOrDefault(document.Id)) + 1;
        await collection.BulkWriteAsync(
            documents.Select(document => new ReplaceOneModel<T>(scope & WithId(document.Id), document) { IsUpsert = true }),
            cancellationToken: cancellation);
    }

    public async Task<SaveResult<T>> UpdateAsync(
        FilterDefinition<T> scope, string id, int version, UpdateDefinition<T> changes, CancellationToken cancellation)
    {
        FilterDefinition<T> target = scope & WithId(id) & Live;
        T? saved = await collection.FindOneAndUpdateAsync(
            target & Filter.Eq(document => document.Version, version), Stamp(changes), ReturnUpdated, cancellation);
        if (saved is not null)
            return new(SaveOutcome.Saved, saved);

        T? current = await collection.Find(target).FirstOrDefaultAsync(cancellation);
        return new(current is null ? SaveOutcome.Missing : SaveOutcome.Outdated, current);
    }

    public async Task<bool> DeleteAsync(FilterDefinition<T> scope, string id, CancellationToken cancellation)
    {
        UpdateDefinition<T> deletion = Builders<T>.Update.Set(document => document.DeletedAt, DateTime.UtcNow);
        UpdateResult result = await collection.UpdateOneAsync(
            scope & WithId(id) & Live, Stamp(deletion), cancellationToken: cancellation);
        return result.MatchedCount > 0;
    }

    /// <summary>Restoring a document that was not deleted changes nothing visible.</summary>
    public async Task<T?> RestoreAsync(FilterDefinition<T> scope, string id, CancellationToken cancellation) =>
        await collection.FindOneAndUpdateAsync(
            scope & WithId(id),
            Stamp(Builders<T>.Update.Unset(document => document.DeletedAt)),
            ReturnUpdated,
            cancellation);

    private static FilterDefinition<T> Live => Filter.Eq(document => document.DeletedAt, null);

    private static FilterDefinition<T> WithId(string id) => Filter.Eq(document => document.Id, id);

    private static UpdateDefinition<T> Stamp(UpdateDefinition<T> changes) =>
        Builders<T>.Update.Combine(
            changes,
            Builders<T>.Update.Inc(document => document.Version, 1),
            Builders<T>.Update.Set(document => document.UpdatedAt, DateTime.UtcNow));
}
