using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Extras;
using GameMaster.Server.Locks;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameMaster.Server.Tests;

/// <summary>With the games of tests/ExtraGames, as a program of its own.</summary>
public sealed class ExtraTests : IAsyncDisposable
{
    private const string Package = "example";
    private const string Game = "highest-alone";
    private static readonly string Built = AppContext.BaseDirectory.Replace(
        Path.Combine("tests", "GameMaster.Server.Tests"), Path.Combine("tests", "ExtraGames"));

    private readonly TemporaryFolder _data = new();
    private WebApplicationFactory<Program> _application;

    public ExtraTests() => _application = Start();

    private ExtraTable Extra => Get<ExtraTable>();
    private ExtraLibrary Library => Get<ExtraLibrary>();
    private ExtraState State => Get<Room>().State.Extra!;
    private Person[] People => [.. Get<PeopleStore>().All];

    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
        _data.Dispose();
    }

    [Fact]
    public async Task A_whole_match_keeps_its_secrets_and_survives_a_restart()
    {
        await InstallAsync(MakePackage());
        Assert.Equal(Game, Assert.Single(Assert.Single(Library.State.Packages).Games).Id);
        Arrive();
        (Person ada, Person bob, Person cleo) = (People[0], People[1], People[2]);
        await Assert.ThrowsAsync<CampaignException>(() => Extra.StartAsync([ada.Id], Package, Game, Options));
        await Extra.StartAsync([ada.Id, bob.Id], Package, Game, Options);
        Assert.Equal("Le plus haut, seul", State.Title);

        await PlayAsync(ada, 1, 5);
        Assert.Equal(1, State.Step);
        Assert.DoesNotContain("chosen", JsonSerializer.Serialize(State.Table), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(5, Extra.ViewOf(ada)!.View!.Value.GetProperty("chosen").GetInt32());
        Assert.Equal(JsonValueKind.Null, Extra.ViewOf(bob)!.View!.Value.GetProperty("chosen").ValueKind);
        Assert.Null(Extra.ViewOf(cleo)!.View);
        Assert.Null(Extra.ViewOf(null)!.View);
        await Assert.ThrowsAsync<CampaignException>(() => PlayAsync(cleo, 1, 5));
        CampaignException refusal = await Assert.ThrowsAsync<CampaignException>(() => PlayAsync(bob, 1, 9));
        Assert.Equal("Tu n'as plus cette carte.", refusal.Message);

        string match = State.Id;
        // The application may still be closing on its own thread when this returns: its settings are saved before.
        Get<SettingsStore>().Dispose();
        await _application.DisposeAsync();
        _application = Start();
        Assert.Equal((match, 1), (State.Id, State.Step));
        await PlayAsync(bob, 1, 2);
        Assert.Equal(1, State.Table!.Value.GetProperty("scores").GetProperty(ada.Id).GetInt32());

        foreach (int round in Enumerable.Range(2, 4))
        {
            await PlayAsync(ada, round, 6 - round);
            await PlayAsync(bob, round, round == 2 ? 1 : 8 - round);
        }
        Assert.True(State.Finished);

        Get<TableService>().Close();
        Assert.Null(Get<Room>().State.Extra);
        await Assert.ThrowsAsync<CampaignException>(() => Extra.PlayAsync(ada, match, Move(1, 1)));
    }

    [Fact]
    public async Task Pages_are_strangers_to_the_table()
    {
        await InstallAsync(MakePackage());
        Arrive();
        await Extra.StartAsync([People[0].Id, People[1].Id], Package, Game, Options);
        using HttpClient client = _application.CreateClient();

        using HttpResponseMessage page = await GetAsync(State.Page);
        Assert.Equal("<p>Ici</p>", await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("text/html", page.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("sandbox", Assert.Single(page.Headers.GetValues("Content-Security-Policy")), StringComparison.Ordinal);
        Assert.DoesNotContain("allow-same-origin", page.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync($"{ExtraEndpoints.PagesPath}/{State.Id}/%2e%2e%2fgames.json")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync($"{ExtraEndpoints.PagesPath}/another/index.html")).StatusCode);

        // What a page may try, from its frame: its origin is "null".
        using HttpRequestMessage command = new(HttpMethod.Post, "/table/extras");
        command.Headers.Add("Origin", "null");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(command, TestContext.Current.CancellationToken)).StatusCode);

        Task<HttpResponseMessage> GetAsync(string path) => client.GetAsync(path, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_bad_file_leaves_the_games_already_here()
    {
        await InstallAsync(MakePackage());
        await Assert.ThrowsAsync<CampaignException>(() => InstallAsync(new MemoryStream([1, 2, 3])));
        await Assert.ThrowsAsync<CampaignException>(() => InstallAsync(MakePackage(manifest => manifest["run"] = "../extra-games")));
        await Assert.ThrowsAsync<CampaignException>(() => InstallAsync(MakePackage(manifest => manifest["format"] = 2)));
        await Assert.ThrowsAsync<CampaignException>(() => InstallAsync(MakePackage(manifest =>
        {
            manifest["version"] = "2.0.0";
            manifest["run"] = "games.json"; // Not a program.
        })));
        Assert.Equal("1.0.0", Assert.Single(Library.State.Packages).Version);

        await InstallAsync(MakePackage(manifest => manifest["version"] = "2.0.0"));
        Assert.Equal("2.0.0", Assert.Single(Library.State.Packages).Version);
        Arrive();
        await Extra.StartAsync([People[0].Id, People[1].Id], Package, Game, Options);
        Assert.Throws<CampaignException>(() => Library.Remove(Package));
        await Assert.ThrowsAsync<CampaignException>(() => InstallAsync(MakePackage()));
        Get<TableService>().Close();
        Library.Remove(Package);
        Assert.Empty(Library.State.Packages);
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(_data.Path, "extras")));
    }

    [Fact]
    public async Task A_game_presents_itself_to_the_game_master_alone()
    {
        await InstallAsync(MakePackage(manifest =>
        {
            JsonNode game = manifest["games"]![0]!;
            game["thumbnail"] = "about/small.svg";
            game["image"] = "about/missing.webp";
            game["description"] = new JsonObject { ["fr"] = "about/fr.md", ["en"] = "about/en.md" };
            (game["minAge"], game["category"], game["private"]) = (8, "cards", true);
        }));
        ShownGame shown = Assert.Single(Assert.Single(Library.State.Packages).Games);
        Assert.Equal((8, "cards", true), (shown.MinAge, shown.Category, shown.Private));

        using HttpClient client = _application.CreateClient();
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(shown.Thumbnail, cancellation)).StatusCode);
        using HttpResponseMessage arrival = await client.PostAsJsonAsync("/accounts/game-master", new { name = "Ada" }, cancellation);
        DefaultHttpContext tablet = new() { RequestServices = _application.Services };
        tablet.Request.Headers.Cookie = arrival.Headers.GetValues("Set-Cookie").Single().Split(';')[0];

        // Even for the game master, a private game waits for its code.
        foreach (string? address in new[] { shown.Thumbnail, shown.Description })
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(address, cancellation)).StatusCode);
        Get<TableLocks>().SetPrivateCode(tablet, "", "1234");
        using HttpResponseMessage small = await client.GetAsync(shown.Thumbnail, cancellation);
        Assert.Equal("image/svg+xml", small.Content.Headers.ContentType?.MediaType);
        Assert.Equal("**Bonjour**", await client.GetStringAsync(shown.Description, cancellation));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(shown.Image, cancellation)).StatusCode);
        Get<TableLocks>().ClosePrivate(tablet);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(shown.Thumbnail, cancellation)).StatusCode);

        await Assert.ThrowsAsync<CampaignException>(() =>
            InstallAsync(MakePackage(manifest => manifest["games"]![0]!["thumbnail"] = "../../reglages.json")));
    }

    private static Dictionary<string, string> Options => new() { ["cards"] = "5", ["unknown"] = "x" };

    private static JsonElement Move(int round, int card) => JsonSerializer.SerializeToElement(new { round, card });
    private Task PlayAsync(Person person, int round, int card) => Extra.PlayAsync(person, State.Id, Move(round, card));

    private void Arrive()
    {
        PeopleStore people = Get<PeopleStore>();
        people.BecomeGameMaster("Ada");
        people.Join("Bob");
        people.Join("Cléo");
    }

    private Task<string> InstallAsync(Stream file) => Library.InstallAsync(file, TestContext.Current.CancellationToken);

    private static MemoryStream MakePackage(Action<JsonNode>? change = null)
    {
        MemoryStream file = new();
        using (ZipArchive archive = new(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (string path in Directory.GetFiles(Built).Where(path => Path.GetFileName(path) != ExtraManifest.FileName))
                archive.CreateEntryFromFile(path, Path.GetFileName(path), CompressionLevel.Fastest);
            JsonNode manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(Built, ExtraManifest.FileName)))!;
            change?.Invoke(manifest);
            Write(ExtraManifest.FileName, manifest.ToJsonString());
            Write("pages/index.html", "<p>Ici</p>");
            Write("about/small.svg", "<svg xmlns='http://www.w3.org/2000/svg'/>");
            Write("about/fr.md", "**Bonjour**");

            void Write(string name, string text)
            {
                using StreamWriter writer = new(archive.CreateEntry(name).Open());
                writer.Write(text);
            }
        }
        file.Position = 0;
        return file;
    }

    private WebApplicationFactory<Program> Start() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host => host.UseSetting("donnees", _data.Path));

    private T Get<T>() where T : notnull => _application.Services.GetRequiredService<T>();
}
