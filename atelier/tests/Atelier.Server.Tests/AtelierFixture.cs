using Atelier.Server.Tests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.MongoDb;

[assembly: AssemblyFixture(typeof(AtelierFixture))]

namespace Atelier.Server.Tests;

/// <summary>The real application on a real MongoDB, started once for all the tests.</summary>
public sealed class AtelierFixture : IAsyncLifetime
{
    private readonly MongoDbContainer _mongo = new MongoDbBuilder("mongo:8.0").Build();
    private WebApplicationFactory<Program>? _application;

    private readonly DirectoryInfo _data = Directory.CreateTempSubdirectory("atelier-");

    public string LibraryRoot => Path.Combine(_data.FullName, "bibliotheque");

    public HttpClient Client { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(LibraryRoot);
        await _mongo.StartAsync();
        _application = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
            host.UseSetting("Mongo:Connection", _mongo.GetConnectionString())
                .UseSetting("Library:Directory", LibraryRoot)
                .UseSetting("Library:Thumbnails", Path.Combine(_data.FullName, "vignettes")));
        Client = _application.CreateClient();
    }

    public async ValueTask DisposeAsync()
    {
        if (_application is not null)
            await _application.DisposeAsync();
        await _mongo.DisposeAsync();
        _data.Delete(recursive: true);
    }
}
