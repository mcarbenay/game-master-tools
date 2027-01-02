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
            "/api/campaigns", new { name = "La cloche muette", game = "ars-magica" }, Cancellation);
        _maps = $"/api/campaigns/{(await campaign.Content.ReadFromJsonAsync<JsonNode>(Cancellation))!["id"]}/maps";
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
    [InlineData("items", "x")]
    [InlineData("items", "turns", 4)]
    public async Task What_leaves_the_map_is_refused(string list, string measure, double value = 1.5)
    {
        Fill();
        _map[list]![0]![measure] = value;
        Assert.Equal(HttpStatusCode.BadRequest, await SaveAsync());
    }

    [Fact]
    public async Task A_page_opened_before_the_items_existed_does_not_remove_them()
    {
        Fill();
        await SaveAsync();
        JsonObject older = (JsonObject)Assert.Single((await _client.GetFromJsonAsync<JsonArray>(_maps, Cancellation))!)!;
        older.Remove("items");
        _map = older;
        Assert.Equal(HttpStatusCode.OK, await SaveAsync());
        JsonNode read = Assert.Single((await _client.GetFromJsonAsync<JsonArray>(_maps, Cancellation))!)!;
        Assert.Equal("o1", (string?)read["items"]![0]!["id"]);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "##", "#.")]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.BadRequest, "##", "#")]
    [InlineData(HttpStatusCode.BadRequest, "..")]
    [InlineData(HttpStatusCode.BadRequest, "#x")]
    [InlineData(HttpStatusCode.BadRequest, "#########")]
    public async Task An_item_has_a_shape_made_of_cells(HttpStatusCode expected, params string[] shape)
    {
        string items = _maps.Replace("/maps", "/map-items", StringComparison.Ordinal);
        HttpResponseMessage created = await _client.PostAsJsonAsync(items, new { name = "Table" }, Cancellation);
        JsonNode item = (await created.Content.ReadFromJsonAsync<JsonNode>(Cancellation))!;
        Assert.Equal("""["#"]""", item["shape"]!.ToJsonString());
        item["shape"] = new JsonArray([.. shape.Select(row => (JsonNode)row)]);
        item["blocking"] = false;
        Assert.Equal(expected, (await _client.PutAsJsonAsync($"{items}/{item["id"]}", item, Cancellation)).StatusCode);
        JsonNode read = Assert.Single((await _client.GetFromJsonAsync<JsonArray>(items, Cancellation))!)!;
        Assert.Equal(expected != HttpStatusCode.OK, (bool)read["blocking"]!);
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
        _map["tokens"] = new JsonArray(new JsonObject { ["id"] = "t1", ["name"] = "Le curé", ["x"] = 0.5, ["y"] = 0.5, ["entryId"] = "f1", ["hidden"] = true });
        _map["items"] = new JsonArray(new JsonObject { ["id"] = "o1", ["itemId"] = "table", ["x"] = 0.5, ["y"] = 0.25, ["turns"] = 3, ["hidden"] = true });
    }

    private async Task<HttpStatusCode> SaveAsync() =>
        (await _client.PutAsJsonAsync($"{_maps}/{_map["id"]}", _map, Cancellation)).StatusCode;
}
