using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;

namespace Atelier.Server.Tests;

// One test unplugs the library: those that need it run in turn.
[Collection("Library")]
public sealed class ExchangeTests(AtelierFixture atelier) : IAsyncLifetime
{
    private readonly HttpClient _client = atelier.Client;
    private readonly byte[] _sound = Guid.NewGuid().ToByteArray();
    private readonly string _name = $"La cloche fêlée {Guid.NewGuid():N}";
    private string _id = "";
    private string _campaign = "";
    private string _media = "";
    private string _curate = "";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(atelier.LibraryRoot);
        _id = Id(await PostAsync("/api/campaigns", new { name = _name, game = "ars-magica" }));
        _campaign = $"/api/campaigns/{_id}";
        _curate = Id(await PostAsync($"{_campaign}/lore", new { type = "pnj", name = "Anselme" }));
        JsonNode place = await PostAsync($"{_campaign}/lore", new { type = "lieu", name = "Crypte" });
        place["text"] = $"[@Anselme](fiche:{_curate}) y prie.";
        await PutAsync($"{_campaign}/lore/{Id(place)}", place);

        HttpResponseMessage sent = await _client.PutAsync("/api/media/files/glas.mp3?type=musique", new ByteArrayContent(_sound), Cancellation);
        _media = Id((await sent.Content.ReadFromJsonAsync<JsonNode>(Cancellation))!);
        await _client.PutAsync($"{_campaign}/media/{_media}", null, Cancellation);
        place["imageIds"] = new JsonArray(_media);
        place["version"] = 2;
        await PutAsync($"{_campaign}/lore/{Id(place)}", place);
        JsonNode ambiance = await PostAsync($"{_campaign}/ambiances", new { name = "Glas" });
        ambiance["music"] = new JsonObject { ["mode"] = "jouer", ["mediaId"] = _media, ["volume"] = 40 };
        await PutAsync($"{_campaign}/ambiances/{Id(ambiance)}", ambiance);
        JsonNode map = await PostAsync($"{_campaign}/maps", new { name = "Plan" });
        string table = Id(await PostAsync($"{_campaign}/map-items", new { name = "Table", shape = new[] { "##" } }));
        map["items"] = new JsonArray(new JsonObject { ["id"] = "o1", ["itemId"] = table, ["x"] = 0, ["y"] = 0 });
        map["tokens"] = new JsonArray(new JsonObject { ["id"] = "t1", ["name"] = "Anselme", ["x"] = 0, ["y"] = 0, ["entryId"] = _curate });
        await PutAsync($"{_campaign}/maps/{Id(map)}", map);
        JsonNode session = await PostAsync($"{_campaign}/sessions", new { name = "Un", position = 1 });
        JsonNode scene = await PostAsync($"{_campaign}/scenes", new { name = "Descente", sessionId = Id(session), position = 1 });
        scene["ambianceId"] = Id(ambiance);
        scene["mapId"] = Id(map);
        scene["loreIds"] = new JsonArray(_curate);
        scene["nextIds"] = new JsonArray(Id(scene));
        await PutAsync($"{_campaign}/scenes/{Id(scene)}", scene);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_deleted_campaign_comes_back_whole_from_its_file()
    {
        HttpResponseMessage answer = await _client.GetAsync($"{_campaign}/export", Cancellation);
        Assert.Equal(_name.ToLowerInvariant().Replace('ê', 'e').Replace('é', 'e').Replace(' ', '-') + ".vcampaign", answer.Content.Headers.ContentDisposition!.FileName);
        byte[] file = await answer.Content.ReadAsByteArrayAsync(Cancellation);
        string before = await ContentAsync(_id);
        await _client.DeleteAsync(_campaign, Cancellation);

        JsonNode waiting = await SendAsync(file);
        Assert.Null(waiting["existing"]);
        Assert.Equal(_id, await AcceptAsync(waiting, asCopy: false));
        Assert.Equal(before, await ContentAsync(_id));
        Assert.Equal(HttpStatusCode.NotFound, (await AnswerAsync(waiting, false)).StatusCode);
    }

    [Fact]
    public async Task A_table_learns_what_has_changed_since_it_installed_a_campaign()
    {
        JsonNode before = await OfferedAsync();
        Assert.Equal((_name, 1, "Ars Magica 5e"), ((string)before["name"]!, (int)before["sessions"]!, (string)before["system"]!));
        await _client.DeleteAsync($"{_campaign}/lore/{_curate}", Cancellation);
        Assert.True((DateTime)(await OfferedAsync())["changedAt"]! > (DateTime)before["changedAt"]!);

        async Task<JsonNode> OfferedAsync() =>
            (await _client.GetFromJsonAsync<JsonArray>("/api/campaigns/offered", Cancellation))!.Single(one => Id(one!) == _id)!;
    }

    [Fact]
    public async Task The_cover_follows_the_campaign()
    {
        JsonNode campaign = (await CampaignsAsync(_name)).Single(one => Id(one) == _id);
        campaign["coverId"] = _media;
        await PutAsync(_campaign, campaign);

        string copy = await AcceptAsync(await SendAsync(await ExportAsync()), asCopy: true);
        Assert.Equal(_media, (string?)(await CampaignsAsync(_name)).Single(one => Id(one) == copy)["coverId"]);
    }

    [Fact]
    public async Task Replacing_keeps_the_former_version_as_a_backup()
    {
        byte[] file = await ExportAsync();
        JsonNode curate = (await ListAsync(_id, "lore")).First(entry => Id(entry!) == _curate)!;
        curate["text"] = "Écrit après l’export.";
        await PutAsync($"{_campaign}/lore/{_curate}", curate);
        await PostAsync($"{_campaign}/lore", new { type = "pnj", name = "Ajouté après" });

        JsonNode waiting = await SendAsync(file);
        Assert.Equal(_id, (string?)waiting["existing"]!["id"]);
        await AcceptAsync(waiting, asCopy: false);

        Assert.Equal(["Anselme", "Crypte"], await NamesAsync(_id, "lore"));
        JsonNode backup = Assert.Single(await CampaignsAsync($"{_name} (avant l’import du "));
        Assert.Equal(["Ajouté après", "Anselme", "Crypte"], await NamesAsync(Id(backup), "lore"));
        Assert.Contains(await ListAsync(Id(backup), "lore"), entry => (string?)entry!["text"] == "Écrit après l’export.");

        // A page still open on the former content must not win.
        curate["version"] = (int)curate["version"]! + 1;
        Assert.Equal(HttpStatusCode.Conflict, (await _client.PutAsJsonAsync($"{_campaign}/lore/{_curate}", curate, Cancellation)).StatusCode);
    }

    [Fact]
    public async Task A_copy_only_links_to_its_own_contents()
    {
        string before = await ContentAsync(_id);
        string copy = await AcceptAsync(await SendAsync(await ExportAsync()), asCopy: true);
        Assert.NotEqual(_id, copy);
        Assert.Equal(before, await ContentAsync(_id));

        JsonArray lore = await ListAsync(copy, "lore");
        Assert.Equal(_media, (string?)lore.First(entry => (string?)entry!["name"] == "Crypte")!["imageIds"]![0]);
        string curate = Id(lore.First(entry => (string?)entry!["name"] == "Anselme")!);
        Assert.NotEqual(_curate, curate);
        Assert.Contains(lore, entry => (string?)entry!["text"] == $"[@Anselme](fiche:{curate}) y prie.");
        JsonNode scene = (await ListAsync(copy, "scenes"))[0]!;
        Assert.Equal(curate, (string?)scene["loreIds"]![0]);
        Assert.Equal(Id(scene), (string?)scene["nextIds"]![0]);
        JsonNode map = (await ListAsync(copy, "maps"))[0]!;
        Assert.Equal(Id(map), (string?)scene["mapId"]);
        Assert.Equal(curate, (string?)map["tokens"]![0]!["entryId"]);
        Assert.Equal(Id((await ListAsync(copy, "map-items"))[0]!), (string?)map["items"]![0]!["itemId"]);
        Assert.Equal(Id((await ListAsync(copy, "sessions"))[0]!), (string?)scene["sessionId"]);
        Assert.Equal(_media, Id((await ListAsync(copy, "media"))[0]!));
        Assert.Single(await CampaignsAsync($"{_name} (copie)"), campaign => Id(campaign) == copy);
    }

    [Fact]
    public async Task A_missing_sound_comes_back_and_a_damaged_one_does_not()
    {
        byte[] file = await ExportAsync();
        string path = Path.Combine(atelier.LibraryRoot, (string)(await ListAsync(_id, "media"))[0]!["path"]!);
        File.Delete(path);
        await AcceptAsync(await SendAsync(Rewrite(file, $"medias/{_media}.mp3", _ => "abîmé"u8.ToArray())), asCopy: false);
        Assert.False(File.Exists(path));
        Assert.DoesNotContain(Directory.EnumerateFiles(Path.GetDirectoryName(path)!), name => name.Contains(".envoi-"));

        await AcceptAsync(await SendAsync(file), asCopy: false);
        Assert.Equal(_sound, await _client.GetByteArrayAsync($"/api/media/{_media}/file", Cancellation));
    }

    [Theory]
    [InlineData("\"format\":1", "\"format\":2", "plus récente")]
    [InlineData("\"lore\":[", "\"autre\":[", "abîmé")]
    [InlineData("\"tags\":[]", "\"tags\":null", "abîmé")]
    [InlineData("{media}", "../x", "abîmé")]
    public async Task A_file_that_cannot_be_read_is_refused(string text, string replacement, string reason)
    {
        byte[] file = Rewrite(await ExportAsync(), "campagne.json", json =>
        {
            string content = Encoding.UTF8.GetString(json);
            string found = text.Replace("{media}", _media);
            Assert.Contains(found, content);
            return Encoding.UTF8.GetBytes(content.Replace(found, replacement));
        });
        HttpResponseMessage answer = await _client.PostAsync("/api/imports", new ByteArrayContent(file), Cancellation);
        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Contains(reason, await answer.Content.ReadFromJsonAsync<string>(Cancellation));
    }

    [Fact]
    public async Task Something_else_than_a_campaign_is_refused()
    {
        HttpResponseMessage answer = await _client.PostAsync("/api/imports", new ByteArrayContent("bonjour"u8.ToArray()), Cancellation);
        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
    }

    private static byte[] Rewrite(byte[] file, string name, Func<byte[], byte[]> change)
    {
        using MemoryStream stream = new();
        stream.Write(file);
        using (ZipArchive archive = new(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            using Stream entry = archive.GetEntry(name)!.Open();
            using MemoryStream content = new();
            entry.CopyTo(content);
            entry.SetLength(0);
            entry.Write(change(content.ToArray()));
        }
        return stream.ToArray();
    }

    private static string Id(JsonNode document) => (string)document["id"]!;

    private Task<byte[]> ExportAsync() => _client.GetByteArrayAsync($"{_campaign}/export", Cancellation);

    private async Task<JsonNode> SendAsync(byte[] file) => await ReadAsync(await _client.PostAsync("/api/imports", new ByteArrayContent(file), Cancellation));

    private Task<HttpResponseMessage> AnswerAsync(JsonNode waiting, bool asCopy) =>
        _client.PutAsJsonAsync($"/api/imports/{waiting["id"]}", new { asCopy }, Cancellation);

    private async Task<string> AcceptAsync(JsonNode waiting, bool asCopy) => (string)(await ReadAsync(await AnswerAsync(waiting, asCopy)))["campaignId"]!;

    /// <summary>Everything that must survive the journey, in a form that compares.</summary>
    private async Task<string> ContentAsync(string id)
    {
        StringBuilder content = new();
        foreach (string list in (string[])["lore", "ambiances", "maps", "map-items", "sessions", "scenes", "media"])
        {
            foreach (JsonNode? document in (await ListAsync(id, list)).OrderBy(document => Id(document!)))
            {
                ((JsonObject)document!).Remove("version");
                content.AppendLine(document!.ToJsonString());
            }
        }
        return content.ToString();
    }

    private async Task<List<JsonNode>> CampaignsAsync(string prefix) =>
        [.. (await _client.GetFromJsonAsync<JsonArray>("/api/campaigns", Cancellation))!
            .Where(campaign => ((string)campaign!["name"]!).StartsWith(prefix, StringComparison.Ordinal))
            .Select(campaign => campaign!)];

    private async Task<string[]> NamesAsync(string id, string list) =>
        [.. (await ListAsync(id, list)).Select(document => (string)document!["name"]!).Order()];

    private async Task<JsonArray> ListAsync(string id, string list) =>
        (await _client.GetFromJsonAsync<JsonArray>($"/api/campaigns/{id}/{list}", Cancellation))!;

    private async Task<JsonNode> PostAsync(string address, object body) => await ReadAsync(await _client.PostAsJsonAsync(address, body, Cancellation));

    private async Task PutAsync(string address, JsonNode body) => await ReadAsync(await _client.PutAsJsonAsync(address, body, Cancellation));

    private static async Task<JsonNode> ReadAsync(HttpResponseMessage answer)
    {
        Assert.True(answer.IsSuccessStatusCode, await answer.Content.ReadAsStringAsync(Cancellation));
        return (await answer.Content.ReadFromJsonAsync<JsonNode>(Cancellation))!;
    }
}
