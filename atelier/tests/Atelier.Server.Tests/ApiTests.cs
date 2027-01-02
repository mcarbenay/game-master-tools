using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Atelier.Server.Tests;

public sealed class ApiTests(AtelierFixture atelier)
{
    private readonly HttpClient _client = atelier.Client;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("fr", "Le nom est vide.")]
    [InlineData("en", "The name is empty.")]
    public async Task Refuses_in_the_language_of_the_person(string language, string reason)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, "/api/campaigns")
        {
            Content = JsonContent.Create(new { name = " ", game = "autre" }),
            Headers = { { "Accept-Language", language } },
        };
        HttpResponseMessage answer = await _client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Equal(reason, await answer.Content.ReadFromJsonAsync<string>(Cancellation));
    }

    [Fact]
    public async Task An_entry_keeps_everything_that_was_written()
    {
        string entries = await NewCampaignAsync();
        JsonNode created = await CreateAsync(entries, new { type = "pnj", name = "  Le curé Anselme " });
        Assert.Equal("Le curé Anselme", (string?)created["name"]);

        created["type"] = "secret";
        created["text"] = "Il ment à [@Berthe](fiche:123).";
        created["acting"] = "Parle bas";
        created["rolls"] = "Baratin +3\nPerspicacité +2";
        created["knownToPlayers"] = true;
        created["imageIds"] = new JsonArray("a", "b", "a");
        created["pawnId"] = "b";
        HttpResponseMessage saved = await SaveAsync(entries, created);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        JsonNode read = Assert.Single(await ListAsync(entries))!;
        foreach (string field in new[] { "type", "name", "text", "acting", "rolls", "knownToPlayers" })
            Assert.Equal(created[field]!.ToJsonString(), read[field]!.ToJsonString());
        Assert.Equal(2, (int)read["version"]!);
        Assert.Equal("""["a","b"]""", read["imageIds"]!.ToJsonString());

        // A page opened before the pictures existed knows nothing of them.
        read.AsObject().Remove("imageIds");
        await SaveAsync(entries, read);
        read = Assert.Single(await ListAsync(entries))!;
        Assert.Equal("""["a","b"]""", read["imageIds"]!.ToJsonString());
        Assert.Equal("b", (string?)read["pawnId"]);

        read["imageIds"] = new JsonArray("a");
        await SaveAsync(entries, read);
        Assert.Null(Assert.Single(await ListAsync(entries))!["pawnId"]);
    }

    [Fact]
    public async Task An_outdated_save_is_refused_and_returns_the_newer_entry()
    {
        string entries = await NewCampaignAsync();
        JsonNode mine = await CreateAsync(entries, new { type = "lieu", name = "Auberge" });
        JsonNode theirs = mine.DeepClone();
        theirs["text"] = "Leur texte";
        await SaveAsync(entries, theirs);

        mine["text"] = "Mon texte";
        HttpResponseMessage refused = await SaveAsync(entries, mine);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("Leur texte", (string?)(await ReadAsync(refused))["text"]);
        Assert.Equal("Leur texte", (string?)Assert.Single(await ListAsync(entries))!["text"]);
    }

    [Fact]
    public async Task Two_simultaneous_saves_never_overwrite_each_other()
    {
        string entries = await NewCampaignAsync();
        JsonNode entry = await CreateAsync(entries, new { type = "lieu", name = "Auberge" });

        HttpResponseMessage[] answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(i =>
        {
            JsonNode copy = entry.DeepClone();
            copy["text"] = $"Texte {i}";
            return SaveAsync(entries, copy);
        }));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
        Assert.Equal(7, answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task A_deletion_can_be_undone()
    {
        string entries = await NewCampaignAsync();
        JsonNode entry = await CreateAsync(entries, new { type = "lieu", name = "Auberge" });
        string address = $"{entries}/{entry["id"]}";

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(address, Cancellation)).StatusCode);
        Assert.Empty(await ListAsync(entries));
        Assert.Equal(HttpStatusCode.NotFound, (await SaveAsync(entries, entry)).StatusCode);

        JsonNode restored = await ReadAsync(await _client.PutAsync($"{address}/restore", null, Cancellation));
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(entries, restored)).StatusCode);
        Assert.Single(await ListAsync(entries));
    }

    [Fact]
    public async Task Entries_belong_to_one_campaign()
    {
        string first = await NewCampaignAsync();
        string second = await NewCampaignAsync();
        JsonNode entry = await CreateAsync(first, new { type = "lieu", name = "Auberge" });

        Assert.Empty(await ListAsync(second));
        Assert.Equal(HttpStatusCode.NotFound, (await SaveAsync(second, entry)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"{second}/{entry["id"]}", Cancellation)).StatusCode);
    }

    [Fact]
    public async Task A_deleted_campaign_comes_back_with_its_entries()
    {
        string entries = await NewCampaignAsync();
        await CreateAsync(entries, new { type = "lieu", name = "Auberge" });
        string campaign = entries.Replace("/lore", "");

        await _client.DeleteAsync(campaign, Cancellation);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(entries, Cancellation)).StatusCode);

        await _client.PutAsync($"{campaign}/restore", null, Cancellation);
        Assert.Single(await ListAsync(entries));
    }

    [Theory]
    [InlineData("""{"type":"lieu","name":"  "}""")]
    [InlineData("""{"type":"lieu","name":null}""")]
    [InlineData("""{"type":"dragon","name":"Auberge"}""")]
    [InlineData("""{"name":"Auberge"}""")]
    public async Task An_invalid_entry_is_refused(string body)
    {
        string entries = await NewCampaignAsync();
        using StringContent content = new(body, null, "application/json");
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync(entries, content, Cancellation)).StatusCode);
        Assert.Empty(await ListAsync(entries));
    }

    [Fact]
    public async Task Unknown_api_addresses_do_not_return_the_page() =>
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/inconnu", Cancellation)).StatusCode);

    /// <returns>The address of the entries of a new campaign.</returns>
    private async Task<string> NewCampaignAsync()
    {
        JsonNode campaign = await CreateAsync("/api/campaigns", new { name = "La cloche muette", game = "ars-magica" });
        return $"/api/campaigns/{campaign["id"]}/lore";
    }

    private async Task<JsonNode> CreateAsync(string address, object body)
    {
        HttpResponseMessage answer = await _client.PostAsJsonAsync(address, body, Cancellation);
        Assert.Equal(HttpStatusCode.Created, answer.StatusCode);
        return await ReadAsync(answer);
    }

    private Task<HttpResponseMessage> SaveAsync(string entries, JsonNode entry) =>
        _client.PutAsJsonAsync($"{entries}/{entry["id"]}", entry, Cancellation);

    private async Task<JsonArray> ListAsync(string entries) =>
        (await _client.GetFromJsonAsync<JsonArray>(entries, Cancellation))!;

    private static async Task<JsonNode> ReadAsync(HttpResponseMessage answer) =>
        (await answer.Content.ReadFromJsonAsync<JsonNode>(Cancellation))!;
}
