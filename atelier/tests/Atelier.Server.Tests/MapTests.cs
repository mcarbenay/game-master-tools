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

    [Fact]
    public async Task An_imported_map_brings_its_picture_its_grid_and_what_it_knows()
    {
        JsonNode map = await ImportAsync(UniversalMap(), HttpStatusCode.Created);
        Assert.Equal("Crypte 2", (string?)map["name"]);
        Assert.Equal((20, 10, true), ((int)map["columns"]!, (int)map["rows"]!, (bool)map["covered"]!));
        // The origin of the file is its own affair.
        Assert.Equal(
            """[{"points":[{"x":0,"y":0},{"x":0.5,"y":0.5}],"object":false},{"points":[{"x":0.1,"y":0.1},{"x":0.2,"y":0.1}],"object":true}]""",
            map["walls"]!.ToJsonString());
        Assert.Equal("""[{"from":{"x":0.5,"y":0},"to":{"x":0.5,"y":0.1},"closed":false}]""", map["doors"]!.ToJsonString());
        Assert.Equal("""[{"x":0.25,"y":0.5,"range":4.5,"intensity":1,"color":"#eccd8b","shadows":true}]""", map["lights"]!.ToJsonString());

        string campaign = _maps[.._maps.LastIndexOf('/')];
        JsonNode media = Assert.Single((await _client.GetFromJsonAsync<JsonArray>($"{campaign}/media", Cancellation))!)!;
        Assert.Equal((string?)media["id"], (string?)map["imageId"]);
        Assert.Equal(Picture, await _client.GetByteArrayAsync($"/api/media/{media["id"]}/file", Cancellation));
    }

    [Fact]
    public async Task Changing_an_imported_map_keeps_its_walls()
    {
        _map = await ImportAsync(UniversalMap(), HttpStatusCode.Created);
        foreach (string field in (string[])["walls", "doors", "lights", "covered"])
            _map.AsObject().Remove(field);
        _map["cellSize"] = 1.5;
        _map["unit"] = "m";
        Assert.Equal(HttpStatusCode.OK, await SaveAsync());
        JsonNode read = (await _client.GetFromJsonAsync<JsonArray>(_maps, Cancellation))!.Single(map => (string?)map!["id"] == (string?)_map["id"])!;
        Assert.Equal((2, 1, 1), (read["walls"]!.AsArray().Count, read["doors"]!.AsArray().Count, read["lights"]!.AsArray().Count));
        Assert.Equal((true, 1.5, "m"), ((bool)read["covered"]!, (double)read["cellSize"]!, (string?)read["unit"]));
    }

    [Fact]
    public async Task A_file_with_only_a_grid_and_a_picture_is_enough()
    {
        JsonObject file = UniversalMap();
        foreach (string field in (string[])["line_of_sight", "objects_line_of_sight", "portals", "lights"])
            file.Remove(field);
        file["resolution"]!.AsObject().Remove("map_origin");
        file["image"] = $"data:image/png;base64,{file["image"]}";
        JsonNode map = await ImportAsync(file, HttpStatusCode.Created);
        Assert.Empty(map["walls"]!.AsArray());
    }

    [Theory]
    [InlineData("resolution", "{}")]
    [InlineData("resolution", """{"map_size":{"x":100000,"y":2}}""")]
    [InlineData("image", "null")]
    [InlineData("image", "\"bm90IGEgcGljdHVyZQ==\"")]
    public async Task What_is_not_a_map_is_refused(string field, string value)
    {
        JsonObject file = UniversalMap();
        file[field] = JsonNode.Parse(value);
        await ImportAsync(file, HttpStatusCode.BadRequest);
        Assert.Single((await _client.GetFromJsonAsync<JsonArray>(_maps, Cancellation))!);
    }

    private static readonly byte[] Picture = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private static JsonObject UniversalMap() => JsonNode.Parse($$"""
        {
          "format": 0.3,
          "resolution": { "map_origin": { "x": 2, "y": 1 }, "map_size": { "x": 20, "y": 10 }, "pixels_per_grid": 70 },
          "line_of_sight": [[{ "x": 2, "y": 1 }, { "x": 12, "y": 6 }], [{ "x": 3, "y": 3 }]],
          "objects_line_of_sight": [[{ "x": 4, "y": 2 }, { "x": 6, "y": 2 }]],
          "portals": [{ "position": { "x": 12, "y": 1.5 }, "bounds": [{ "x": 12, "y": 1 }, { "x": 12, "y": 2 }], "rotation": 0, "closed": false }],
          "lights": [{ "position": { "x": 7, "y": 6 }, "range": 4.5, "intensity": 1, "color": "ffeccd8b", "shadows": true }],
          "image": "{{Convert.ToBase64String(Picture)}}"
        }
        """)!.AsObject();

    private async Task<JsonNode> ImportAsync(JsonObject file, HttpStatusCode expected)
    {
        HttpResponseMessage answer = await _client.PostAsync($"{_maps}/import?name=Crypte%202.dd2vtt", new StringContent(file.ToJsonString()), Cancellation);
        Assert.Equal(expected, answer.StatusCode);
        return expected == HttpStatusCode.Created ? (await answer.Content.ReadFromJsonAsync<JsonNode>(Cancellation))! : new JsonObject();
    }

    private void Fill()
    {
        _map["covered"] = true;
        _map["cellSize"] = 1.5;
        _map["unit"] = "m";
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
