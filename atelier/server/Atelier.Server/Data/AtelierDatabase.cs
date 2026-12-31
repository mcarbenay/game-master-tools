using Atelier.Server.Campaigns;
using Atelier.Server.Lore;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;

namespace Atelier.Server.Data;

public sealed class AtelierDatabase
{
    private readonly IMongoDatabase _database;
    private readonly IMongoCollection<LoreEntry> _lore;

    static AtelierDatabase() =>
        ConventionRegistry.Register(
            "atelier",
            new ConventionPack { new CamelCaseElementNameConvention(), new EnumRepresentationConvention(BsonType.String) },
            type => type.Namespace?.StartsWith("Atelier.", StringComparison.Ordinal) == true);

    public AtelierDatabase(IConfiguration configuration)
    {
        _database = new MongoClient(configuration["Mongo:Connection"]).GetDatabase(configuration["Mongo:Database"]);
        _lore = _database.GetCollection<LoreEntry>("lore");
        Campaigns = new(_database.GetCollection<Campaign>("campaigns"));
        Lore = new(_lore);
    }

    public VersionedCollection<Campaign> Campaigns { get; }

    public VersionedCollection<LoreEntry> Lore { get; }

    public Task CreateIndexesAsync() =>
        _lore.Indexes.CreateOneAsync(
            new CreateIndexModel<LoreEntry>(Builders<LoreEntry>.IndexKeys.Ascending(entry => entry.CampaignId)));

    public Task PingAsync(CancellationToken cancellation) =>
        _database.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: cancellation);
}
