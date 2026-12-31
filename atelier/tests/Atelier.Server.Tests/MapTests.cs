using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Atelier.Server.Tests;

public sealed class MapTests(AtelierFixture atelier) : IAsyncLifetime
{
    private readonly HttpClient _client = atelier.Client;
    private string _maps = "";
    private JsonNode _map = new JsonObject();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        HttpResponseMessage campaign = await _client.PostAsJsonAsync(
            "/api/campagnes", new { name = "La cloche muette", game = "ars-magica" }, Cancellation);
        _maps = $"/api/campagnes/{(await campaign.Content.ReadFromJsonAsync<JsonNode>(Cancellation))!["id"]}/cartes";
        HttpResponseMessage created = await _client.PostAsJsonAsync(_maps, new { name = "Crypte" }, Cancellation);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        _map = (await created.Content.ReadFromJsonAsync<JsonNode>(Cancellation))!;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_map_keeps_everything_that_was_drawn()
    {
        Fill();
        Assert.Equal(HttpStatusCode.OK, await SaveAsync());
        JsonObject read = (JsonObject)Assert.Single((await _client.GetFromJsonAsync<JsonArray>(_maps, Cancellation))!)!;
        foreach ((string field, JsonNode? value) in read)
        {
            if (field is not ("version" or "updatedAt"))
                Assert.True(JsonNode.DeepEquals(_map[field], value), field);
        }
    }

    [Theory]
    [InlineData("columns", 0)]
    [InlineData("rows", 100_000)]
    public async Task A_grid_out_of_bounds_is_refused(string field, int count)
    {
        _map[field] = count;
        Assert.Equal(HttpStatusCode.BadRequest, await SaveAsync());
    }

    [Theory]
    [InlineData("rooms", "width")]
    [InlineData("tokens", "y")]
    public async Task What_leaves_the_map_is_refused(string list, string measure)
    {
        Fill();
        _map[list]![0]![measure] = 1.5;
        Assert.Equal(HttpStatusCode.BadRequest, await SaveAsync());
    }

    private void Fill()
    {
        _map["imageId"] = "i1";
        _map["columns"] = 30;
        _map["rows"] = 21;
        _map["rooms"] = new JsonArray(new JsonObject
        {
            ["id"] = "p1", ["name"] = "La nef", ["x"] = 0.1, ["y"] = 0.25, ["width"] = 0.5, ["height"] = 0.75, ["visible"] = true,
        });
        _map["start"] = new JsonObject { ["x"] = 0.3, ["y"] = 0.4 };
        _map["tokens"] = new JsonArray(new JsonObject { ["id"] = "t1", ["name"] = "Le curé", ["x"] = 0.5, ["y"] = 0.5 });
    }

    private async Task<HttpStatusCode> SaveAsync() =>
        (await _client.PutAsJsonAsync($"{_maps}/{_map["id"]}", _map, Cancellation)).StatusCode;
}
