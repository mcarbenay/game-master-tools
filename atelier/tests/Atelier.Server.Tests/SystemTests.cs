using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Atelier.Server.Systems;
using Viginti.Rules;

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
    [InlineData("\"die\": 20", "\"die\": 1", "« dice.d20.throws[0].die »")]
    [InlineData("\"die\": 20", "\"die\": \"vingt\"", "dice.d20.throws[0].die")]
    [InlineData("\"type\": \"points\"", "\"type\": \"vies\"", "gauges[0].type")]
    [InlineData("\"format\": 4", "\"format\": 5", "version plus récente")]
    [InlineData("\"format\": 4", "\"format\": 3", "ancien format")]
    [InlineData("\"total\": \"", "\"total\": \"2 * (", "« dice.d20.total » : la formule n’est pas finie")]
    [InlineData("\"start\": 8", "\"start\": \"force\"", "« gauges[0].start » : « force » n’existe pas")]
    [InlineData("\"start\": 8", "\"start\": \"hp + 1\"", "« hp » dépend de lui-même")]
    [InlineData("\"die\": 20", "\"die\": 20, \"count\": \"sum(d20)\"", "« d20 » n’est pas encore lancé")]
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
    [InlineData("\"usual\": 1", "\"usual\": 9", "« dice.pool.choices[3].usual »")]
    [InlineData("\"with\": \"anarchy\"", "\"with\": \"light\"", "« dice.pool.rethrow.with »")]
    [InlineData("\"keep\": [\"ones\"", "\"keep\": [\"twos\"", "« dice.pool.rethrow.keep »")]
    [InlineData("5 - advantage", "5 - avantage", "« dice.pool.values.threshold » : « avantage » n’existe pas")]
    [InlineData("count(risky = 1)", "count(risqué = 1)", "« dice.pool.values.ones » : « é »")]
    [InlineData("\"value\": \"reduction\"", "\"value\": \"effect\"", "« dice.pool.choices[2].from.value »")]
    [InlineData("\"trait\": \"applies\"", "\"trait\": \"effect\"", "« dice.pool.choices[2].from.trait »")]
    [InlineData("\"list\": \"specializations\"", "\"list\": \"weapon\"", "« dice.pool.choices[0].from.list »")]
    [InlineData("\"from\": [\"skills\"]", "\"from\": [\"talents\"]", "« lists[1].fields[0].from »")]
    [InlineData("\"strength\": 6", "\"stregth\": 6", "« kinds.options[4].max »")]
    [InlineData("\"start\": { \"anarchy\"", "\"start\": { \"strength\"", "« kinds.options[0].start »")]
    [InlineData("\"standsFor\": \"anarchy\"", "\"standsFor\": \"light\"", "« teamGauges[0].standsFor »")]
    [InlineData("\"gauge\": \"severe\", \"over\": 3", "\"gauge\": \"severe\", \"over\": 0", "« damage[0].wounds[1].over »")]
    [InlineData("\"resists\": \"firewall\"", "\"resists\": \"firewal\"", "« damage[2].resists »")]
    [InlineData("\"gives\": { \"light\": 1", "\"gives\": { \"lihgt\": 1", "« rules[2].notes[1].gives »")]
    [InlineData("\"least-risk\": \"matrix-risk\"", "\"least-riks\": \"matrix-risk\"", "« rules[4].add")]
    [InlineData("essence <= 1", "essense <= 1", "« rules[7].when »")]
    [InlineData("\"gives\": { \"planning\"", "\"gives\": { \"stealth\"", "« rolls[1].gives »")]
    [InlineData("\"over\": [\"structure\", \"plating\"]", "\"over\": [\"structure\", \"fittings\"]", "« lists[4].fields[6].over »")]
    [InlineData("\"only\": \"only\"", "\"only\": \"level\"", "« dice.pool.choices[2].from.only »")]
    public async Task A_mistake_in_a_long_pack_is_located(string before, string after, string expected)
    {
        string json = await _client.GetStringAsync("/api/systems/shadowrun-anarchy/file", Cancellation);
        Assert.Equal(json, PackFile.WriteForPeople(PackFile.Read(json)));
        string compact = PackFile.Write(PackFile.Read(json)).Replace(":", ": ").Replace(",", ", ").Replace("{", "{ ");
        string wrong = compact.Replace(before, after);
        Assert.NotEqual(compact, wrong);
        Assert.Contains(expected, Assert.Throws<PackException>(() => PackFile.Read(wrong)).Message);
    }

    [Fact]
    public void A_pack_cannot_ask_for_endless_calculations()
    {
        string Chain(int length) => string.Join(", ", Enumerable.Range(1, length).Select(i => $$"""{ "id": "t{{i}}", "name": "T", "start": "t{{i - 1}} + 1" }"""));
        string With(int length) => Pack().Replace("\"traits\": [{ \"id\": \"str\"", $$""" "traits": [{ "id": "t0", "name": "T" }, {{Chain(length)}}, { "id": "str" """);
        Assert.NotNull(PackFile.Read(With(20)));
        Assert.Contains("trop de calculs", Assert.Throws<PackException>(() => PackFile.Read(With(200))).Message);
    }

    [Fact]
    public async Task The_examples_of_the_guide_can_be_imported()
    {
        string example = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "vingt-faces.json"), Cancellation);
        string guide = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "PACKS.md"), Cancellation);
        foreach (string json in new[] { example, guide.Split("```jsonc")[1].Split("```")[0] })
        {
            HttpResponseMessage answer = await ImportAsync(json.Replace("\"vingt-faces\"", $"\"{_id}\"").Replace("\"mon-jeu\"", $"\"{_id}-2\""));
            Assert.True(answer.IsSuccessStatusCode, await answer.Content.ReadAsStringAsync(Cancellation));
        }
    }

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
        { "format": 4, "id": "{{_id}}", "version": 1, "name": "Essai",
          "traits": [{ "id": "abilities", "name": "Abilities", "max": 20, "traits": [{ "id": "str", "name": { "fr": "Force", "en": "Strength" } }] }],
          "gauges": [{ "id": "hp", "name": "PV", "type": "points", "start": 8, "max": 8 }], // Comments are welcome.
          "dice": { "d20": { "name": "D20", "throws": [{ "id": "d20", "die": 20 }], "total": "sum(d20) + score", "outcomes": [{ "name": "" }] } },
          "rolls": [{ "id": "check", "name": "Test", "dice": "d20", "add": ["str"] }] }
        """;
}
