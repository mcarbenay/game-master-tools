using System.Reflection;
using Atelier.Server.Data;
using MongoDB.Driver;
using Viginti.Rules;

namespace Atelier.Server.Systems;

/// <summary>A pack imported by someone. Kept as its file, which is checked again at each reading.</summary>
public sealed record StoredPack(string Id, string Json, DateTime ImportedAt);

/// <param name="BuiltIn">Whether the one in use comes with Viginti.</param>
/// <param name="Replaces">Whether taking the imported one away gives the one of Viginti back.</param>
public sealed record InstalledPack(SystemPack Pack, bool BuiltIn, bool Replaces);

/// <summary>The game systems that come with Viginti, and those imported on top of them.</summary>
public sealed class SystemCatalog(AtelierDatabase database, ILogger<SystemCatalog> logger)
{
    private static readonly Lazy<Dictionary<string, SystemPack>> Provided = new(() =>
    {
        Assembly assembly = typeof(SystemCatalog).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(name => name.Contains(".Systems.Packs.", StringComparison.Ordinal))
            .Select(name =>
            {
                using StreamReader reader = new(assembly.GetManifestResourceStream(name)!);
                return PackFile.Read(reader.ReadToEnd());
            })
            .ToDictionary(pack => pack.Id);
    });

    public async Task<List<InstalledPack>> ListAsync(CancellationToken cancellation)
    {
        Dictionary<string, InstalledPack> packs = Provided.Value.Values.ToDictionary(pack => pack.Id, pack => new InstalledPack(pack, true, false));
        foreach (StoredPack stored in await database.Systems.Find(Builders<StoredPack>.Filter.Empty).ToListAsync(cancellation))
        {
            SystemPack? provided = Provided.Value.GetValueOrDefault(stored.Id);
            if (Open(stored) is { } pack && (provided is null || pack.Version >= provided.Version))
                packs[stored.Id] = new InstalledPack(pack, false, provided is not null);
        }
        return [.. packs.Values];
    }

    public async Task<SystemPack?> FindAsync(string id, CancellationToken cancellation) =>
        (await ListAsync(cancellation)).Find(installed => installed.Pack.Id == id)?.Pack;

    public Task ImportAsync(SystemPack pack, CancellationToken cancellation) => database.Systems.ReplaceOneAsync(
        Builders<StoredPack>.Filter.Eq(stored => stored.Id, pack.Id),
        new StoredPack(pack.Id, PackFile.Write(pack), DateTime.UtcNow),
        new ReplaceOptions { IsUpsert = true },
        cancellation);

    /// <summary>Keeps the pack that came with a campaign, unless the one here is as recent.</summary>
    public async Task KeepAsync(SystemPack pack, CancellationToken cancellation)
    {
        if (await FindAsync(pack.Id, cancellation) is not { } known || known.Version < pack.Version)
            await ImportAsync(pack, cancellation);
    }

    public Task RemoveAsync(string id, CancellationToken cancellation) =>
        database.Systems.DeleteOneAsync(Builders<StoredPack>.Filter.Eq(stored => stored.Id, id), cancellation);

    private SystemPack? Open(StoredPack stored)
    {
        try
        {
            return PackFile.Read(stored.Json);
        }
        catch (PackException problem)
        {
            logger.LogWarning("Pack illisible, ignoré : {Id} ({Reason})", stored.Id, problem.Message);
            return null;
        }
    }
}
