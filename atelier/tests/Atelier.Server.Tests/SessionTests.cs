using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Atelier.Server.Tests;

public sealed class SessionTests(AtelierFixture atelier) : IAsyncLifetime
{
    private readonly HttpClient _client = atelier.Client;
    private string _campaign = "";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        JsonNode campaign = await CreateAsync("/api/campagnes", new { name = "La cloche muette", game = "ars-magica" });
        _campaign = $"/api/campagnes/{campaign["id"]}";
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData("2027-01-09")]
    [InlineData(null)]
    public async Task A_session_keeps_everything_that_was_written(string? date)
    {
        JsonNode session = await CreateAsync($"{_campaign}/sessions", new { name = "Sous l’église", position = 1 });
        session["date"] = date;
        session["shape"] = "plan";
        session["truth"] = "Le curé cache l’acte de vente.";
        session["knownToPlayers"] = "La cloche s’est tue.";
        session["intention"] = "Le curé doit céder.";
        session["position"] = 1.5;
        await CheckRoundTripAsync($"{_campaign}/sessions", session);
    }

    [Fact]
    public async Task A_scene_keeps_everything_that_was_written()
    {
        JsonNode scene = await CreateAsync($"{_campaign}/scenes", new { name = "La crypte", sessionId = "s1", position = 2 });
        scene["sessionId"] = "s2";
        scene["text"] = "Il fait froid.";
        scene["reminders"] = "La clef\nLe bruit";
        scene["ambianceId"] = "a1";
        scene["imageId"] = "i1";
        scene["mapId"] = "m1";
        scene["loreIds"] = new JsonArray("l1", "l2");
        scene["nextIds"] = new JsonArray("n1");
        scene["position"] = 0.25;
        await CheckRoundTripAsync($"{_campaign}/scenes", scene);
    }

    [Fact]
    public async Task A_generic_step_has_no_session()
    {
        JsonNode step = await CreateAsync($"{_campaign}/scenes", new { name = "L’auberge", sessionId = (string?)null, position = 1 });
        Assert.Null(step["sessionId"]);
        await CheckRoundTripAsync($"{_campaign}/scenes", step);
    }

    private async Task CheckRoundTripAsync(string collection, JsonNode document)
    {
        HttpResponseMessage saved = await _client.PutAsJsonAsync($"{collection}/{document["id"]}", document, Cancellation);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        JsonObject read = (JsonObject)Assert.Single((await _client.GetFromJsonAsync<JsonArray>(collection, Cancellation))!)!;
        foreach ((string field, JsonNode? value) in read)
        {
            if (field is not ("version" or "updatedAt"))
                Assert.True(JsonNode.DeepEquals(document[field], value), field);
        }
    }

    private async Task<JsonNode> CreateAsync(string address, object body)
    {
        HttpResponseMessage answer = await _client.PostAsJsonAsync(address, body, Cancellation);
        Assert.Equal(HttpStatusCode.Created, answer.StatusCode);
        return (await answer.Content.ReadFromJsonAsync<JsonNode>(Cancellation))!;
    }
}
