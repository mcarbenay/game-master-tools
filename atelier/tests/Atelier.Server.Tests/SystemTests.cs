using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Atelier.Server.Systems;

namespace Atelier.Server.Tests;

public sealed class SystemTests(AtelierFixture atelier)
{
    private readonly HttpClient _client = atelier.Client;
    private readonly string _id = $"essai-{Guid.NewGuid():N}";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Viginti_comes_with_four_games()
    {
        JsonArray systems = await ListAsync();
        foreach (string id in new[] { "ars-magica", "cthulhu", "shadowrun", "shadowrun-anarchy" })
            Assert.True((bool?)systems.Single(system => (string?)system!["id"] == id)!["builtIn"]);
        Assert.Equal("Call of Cthulhu 7e", (string?)systems.Single(system => (string?)system!["id"] == "cthulhu")!["name"]!["en"]);
    }

    [Fact]
    public async Task A_pack_is_imported_replaced_then_removed()
    {
        Assert.Equal(HttpStatusCode.OK, (await ImportAsync(Pack())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ImportAsync(Pack().Replace("\"version\": 1", "\"version\": 3"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ImportAsync(Pack())).StatusCode);
        Assert.Equal(3, (int?)(await FindAsync())!["version"]);

        string file = await _client.GetStringAsync($"/api/systems/{_id}/file", Cancellation);
        Assert.Equal(HttpStatusCode.OK, (await ImportAsync(file)).StatusCode);

        string campaign = (string)(await (await _client.PostAsJsonAsync("/api/campaigns", new { name = "Essai", game = _id }, Cancellation))
            .Content.ReadFromJsonAsync<JsonNode>(Cancellation))!["id"]!;
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.DeleteAsync($"/api/systems/{_id}", Cancellation)).StatusCode);

        // The pack leaves with the campaign, and comes back with it.
        byte[] exported = await _client.GetByteArrayAsync($"/api/campaigns/{campaign}/export", Cancellation);
        await _client.DeleteAsync($"/api/campaigns/{campaign}", Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/systems/{_id}", Cancellation)).StatusCode);
        Assert.Null(await FindAsync());
        JsonNode waiting = (await (await _client.PostAsync("/api/imports", new ByteArrayContent(exported), Cancellation)).Content.ReadFromJsonAsync<JsonNode>(Cancellation))!;
        (await _client.PutAsJsonAsync($"/api/imports/{waiting["id"]}", new { asCopy = false }, Cancellation)).EnsureSuccessStatusCode();
        Assert.Equal(3, (int?)(await FindAsync())!["version"]);
    }

    [Theory]
    [InlineData("\"rolls\"", "\"rols\"", "rols")]
    [InlineData("\"str\"]", "\"force\"]", "« rolls[0].add[0] » : « force » n’existe pas")]
    [InlineData("\"die\": 20", "\"die\": 1", "« dice.d20.die »")]
    [InlineData("\"die\": 20", "\"die\": \"vingt\"", "dice.d20.die")]
    [InlineData("\"type\": \"points\"", "\"type\": \"vies\"", "gauges[0].type")]
    [InlineData("\"format\": 1", "\"format\": 4", "version plus récente")]
    [InlineData("\"id\": \"hp\"", "\"id\": \"str\"", "« str » sert déjà")]
    [InlineData("\"gauges\": [", "\"gauges\": [null, ", "élément vide")]
    [InlineData("\"name\": \"Essai\",", "", "name")]
    [InlineData("{ \"format\"", "{ \"format", "Ligne 1")]
    public async Task A_mistake_is_refused_and_located(string before, string after, string expected)
    {
        string json = Pack().Replace(before, after);
        Assert.NotEqual(Pack(), json);
        HttpResponseMessage answer = await ImportAsync(json);
        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Contains(expected, (await answer.Content.ReadFromJsonAsync<string>(Cancellation))!);
        Assert.Null(await FindAsync());
    }

    [Theory]
    [InlineData("\"start\": 1, \"reductionFrom\"", "\"start\": 9, \"reductionFrom\"", "« dice.pool.risk.start »")]
    [InlineData("\"rerollWith\": \"anarchy\"", "\"rerollWith\": \"light\"", "« dice.pool.rerollWith »")]
    [InlineData("\"advantage\": 1", "\"advantage\": 2", "« dice.pool.advantage »")]
    [InlineData("\"dice\": [6, 10, 13]", "\"dice\": [6, 10, 13, 15, 17]", "« dice.pool.risk.levels[3].dice »")]
    [InlineData("\"trait\": \"applies\"", "\"trait\": \"effect\"", "« dice.pool.risk.reductionFrom.trait »")]
    [InlineData("\"list\": \"specializations\"", "\"list\": \"weapon\"", "« rolls[0].bonus.from.list »")]
    [InlineData("\"from\": [\"skills\"]", "\"from\": [\"talents\"]", "« lists[1].fields[0].from »")]
    [InlineData("\"strength\": 6", "\"stregth\": 6", "« kinds.options[4].max »")]
    [InlineData("\"start\": { \"anarchy\"", "\"start\": { \"strength\"", "« kinds.options[0].start »")]
    [InlineData("\"standsFor\": \"anarchy\"", "\"standsFor\": \"light\"", "« teamGauges[0].standsFor »")]
    [InlineData("\"gauge\": \"severe\", \"over\": 3", "\"gauge\": \"severe\", \"over\": 0", "« damage[0].wounds[1].over »")]
    [InlineData("\"gives\": { \"light\": 1", "\"gives\": { \"lihgt\": 1", "« rules[0].complications[1].gives »")]
    [InlineData("\"minRisk\": \"matrix-risk\"", "\"minRisk\": \"light\"", "« rules[2].minRisk »")]
    [InlineData("\"trait\": \"essence\", \"atMost\": 1", "\"trait\": \"anarchy\", \"atMost\": 1", "« rules[5].when.trait »")]
    [InlineData("\"gives\": \"planning\"", "\"gives\": \"anarchy\"", "« rolls[1].gives »")]
    [InlineData("\"over\": [\"structure\", \"plating\"]", "\"over\": [\"structure\", \"fittings\"]", "« lists[4].fields[6].over »")]
    [InlineData("\"only\": \"only\"", "\"only\": \"level\"", "« dice.pool.risk.reductionFrom.only »")]
    public async Task A_mistake_about_risk_or_lists_is_located(string before, string after, string expected)
    {
        string json = await _client.GetStringAsync("/api/systems/shadowrun-anarchy/file", Cancellation);
        Assert.Equal(json, PackFile.WriteForPeople(PackFile.Read(json)));
        string compact = PackFile.Write(PackFile.Read(json)).Replace(":", ": ").Replace(",", ", ").Replace("{", "{ ");
        string wrong = compact.Replace(before, after);
        Assert.NotEqual(compact, wrong);
        Assert.Contains(expected, Assert.Throws<PackException>(() => PackFile.Read(wrong)).Message);
    }

    [Fact]
    public void An_ordinary_pack_can_still_be_read_by_an_older_workshop() =>
        Assert.DoesNotMatch("hinders|advantage|risk|rerollWith|lists|bonus\"|kinds|teamGauges|damage|rules|limit|gives", PackFile.Write(PackFile.Read(Pack())));

    [Fact]
    public void A_pack_survives_being_written_and_read()
    {
        string once = PackFile.Write(PackFile.Read(Pack()));
        Assert.Equal(once, PackFile.Write(PackFile.Read(once)));
    }

    private Task<HttpResponseMessage> ImportAsync(string json) =>
        _client.PostAsync("/api/systems", new StringContent(json, Encoding.UTF8, "application/json"), Cancellation);

    private async Task<JsonArray> ListAsync() => (await _client.GetFromJsonAsync<JsonArray>("/api/systems", Cancellation))!;

    private async Task<JsonNode?> FindAsync() => (await ListAsync()).SingleOrDefault(system => (string?)system!["id"] == _id);

    private string Pack() => $$"""
        { "format": 1, "id": "{{_id}}", "version": 1, "name": "Essai",
          "traits": [{ "id": "abilities", "name": "Abilities", "max": 20, "traits": [{ "id": "str", "name": { "fr": "Force", "en": "Strength" } }] }],
          "gauges": [{ "id": "hp", "name": "PV", "type": "points", "start": 8, "max": 8 }], // Comments are welcome.
          "dice": { "d20": { "name": "D20", "method": "sum", "die": 20 } },
          "rolls": [{ "id": "check", "name": "Test", "dice": "d20", "add": ["str"] }] }
        """;
}
