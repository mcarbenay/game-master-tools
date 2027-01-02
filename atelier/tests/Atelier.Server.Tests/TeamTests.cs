using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Atelier.Server.Tests;

public sealed class TeamTests(AtelierFixture atelier)
{
    private const string Campaign = "01a2cd87-347f-77f8-91be-7e2c1b53da97";

    private readonly HttpClient _client = atelier.Client;
    private readonly string _id = $"{Guid.NewGuid():N}";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_last_copy_sent_by_a_table_is_kept_as_it_came()
    {
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(Team("Ceux du mardi", "2026-12-31T20:00:00.1234567+00:00")));
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(Team("Ceux du mardi", "2026-12-31T20:00:00.1234567+00:00")));
        string newer = Team("Les mêmes", "2026-12-31T23:30:00+01:00");
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(newer));
        Assert.Equal(HttpStatusCode.Conflict, await SendAsync(Team("Ceux du mardi", "2026-12-31T20:00:00+00:00")));

        JsonNode summary = (await ListAsync()).Single(team => (string?)team!["id"] == _id)!;
        Assert.Equal("Les mêmes", (string?)summary["name"]);
        Assert.Equal("Gautier", (string?)summary["characters"]![0]);
        Assert.Equal(Campaign, (string?)summary["campaigns"]![0]);
        Assert.Equal("Les mêmes", (string?)(await _client.GetFromJsonAsync<JsonNode>($"/api/teams/{_id}", Cancellation))!["team"]!["name"]);
        Assert.Equal(newer, await _client.GetStringAsync($"/api/teams/{_id}/file", Cancellation));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/teams/{_id}", Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/teams/{_id}", Cancellation)).StatusCode);
    }

    [Fact]
    public async Task What_the_rules_calculate_is_added_to_the_sheets()
    {
        string team = Team("Ceux du mardi", "2026-12-31T20:00:00+00:00").Replace("\"game\":\"ars-magica\"", "\"game\":\"cthulhu\"")
            .Replace("\"name\":\"Gautier\"", """
                "name":"Gautier","traits":{"con":60,"siz":70},"gauges":{"luck":{"value":12}},"adjustments":{"hit-points":1}
                """);
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(team));
        JsonNode gauges = (await _client.GetFromJsonAsync<JsonNode>($"/api/teams/{_id}", Cancellation))!["team"]!["characters"]![0]!["gauges"]!;
        Assert.Equal((13, 14, 12), ((int)gauges["hit-points"]!["value"]!, (int)gauges["hit-points"]!["max"]!, (int)gauges["luck"]!["value"]!));
        Assert.Equal(team, await _client.GetStringAsync($"/api/teams/{_id}/file", Cancellation));
    }

    [Theory]
    [InlineData("bonjour")]
    [InlineData("[]")]
    [InlineData("""{"format":1,"team":{"id":"x"}}""")]
    [InlineData("""{"format":1,"team":null}""")]
    public async Task Anything_else_is_refused(string file) => Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(file));

    [Fact]
    public async Task A_newer_format_or_a_broken_journal_is_refused()
    {
        string team = Team("Ceux du mardi", "2026-12-31T20:00:00+00:00");
        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(team.Replace("\"format\":1", "\"format\":2")));
        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(team.Replace("\"kind\":\"note\"", "\"sort\":\"note\"")));
    }

    [Fact]
    public async Task Pictures_and_sounds_are_asked_for_once_and_given_back_inside_the_file()
    {
        byte[] sound = Encoding.UTF8.GetBytes($"RIFF {_id}");
        string name = Convert.ToHexStringLower(SHA256.HashData(sound).AsSpan(0, 16)) + ".wav";
        string team = Team("Ceux du mardi", "2026-12-31T20:00:00+00:00")
            .Replace("\"name\":\"Gautier\"", $$"""
                "name":"Gautier","medias":[{"id":"m1","kind":"sound","name":"Cri","file":"{{name}}"},{"id":"m2","kind":"image","name":"?","file":"../x.webp"}]
                """);

        using (HttpResponseMessage asked = await _client.PostAsync("/api/teams", new StringContent(team), Cancellation))
            Assert.Equal($$"""{"missing":["{{name}}"]}""", await asked.Content.ReadAsStringAsync(Cancellation));
        string address = $"/api/teams/{_id}/files/{name}";
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsync(address, new ByteArrayContent([1, 2]), Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PutAsync(address, new ByteArrayContent(sound), Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(team));

        Assert.Equal(sound, await _client.GetByteArrayAsync(address, Cancellation));
        JsonNode file = JsonNode.Parse(await _client.GetStringAsync($"/api/teams/{_id}/file", Cancellation))!;
        Assert.Equal(Convert.ToBase64String(sound), (string?)file["files"]![name]);
        Assert.Equal("Élan", (string?)file["team"]!["journal"]![0]!["text"]);

        // Removed from the table, it leaves the workshop too.
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(Team("Ceux du mardi", "2026-12-31T21:00:00+00:00")));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(address, Cancellation)).StatusCode);
    }

    private string Team(string name, string updatedAt) => $$"""
        {"format":1,"team":{"id":"{{_id}}","name":"{{name}}","game":"ars-magica","updatedAt":"{{updatedAt}}","later":{"kept":true},
        "characters":[{"id":"c1","name":"Gautier"}],"playing":{},"campaigns":{"{{Campaign}}":{"name":"La cloche muette"} },
        "journal":[{"id":"l1","at":"2026-12-31T20:00:00+00:00","kind":"note","text":"Élan"}]
        } }
        """;

    private async Task<HttpStatusCode> SendAsync(string file)
    {
        using StringContent content = new(file, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await _client.PostAsync("/api/teams", content, Cancellation);
        return response.StatusCode;
    }

    private async Task<JsonArray> ListAsync() => (await _client.GetFromJsonAsync<JsonArray>("/api/teams", Cancellation))!;
}
