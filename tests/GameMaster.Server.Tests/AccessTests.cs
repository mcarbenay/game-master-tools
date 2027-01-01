using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace GameMaster.Server.Tests;

/// <summary>What each device may read, on the whole application.</summary>
public sealed class AccessTests : IAsyncDisposable
{
    private readonly TemporaryFolder _data = new();
    private readonly WebApplicationFactory<Program> _application;

    public AccessTests() => _application = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(host => host.UseSetting("donnees", _data.Path));

    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
        _data.Dispose();
    }

    [Fact]
    public async Task Only_the_game_master_reads_the_texts_of_the_campaign()
    {
        using HttpClient gameMaster = await ArriveAsync("game-master", "Ada");
        using HttpClient player = await ArriveAsync("players", "Bob");
        using HttpClient stranger = _application.CreateClient();

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(gameMaster));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(player));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(stranger));
    }

    /// <summary>What the launcher and the pages of a version 0.3 call right after an update.</summary>
    [Fact]
    public async Task Old_addresses_still_answer()
    {
        using HttpClient gameMaster = await ArriveAsync("game-master", "Ada");
        using HttpClient stranger = _application.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        CancellationToken cancellation = TestContext.Current.CancellationToken;

        Assert.Equal("ok", await stranger.GetStringAsync("/sante", cancellation));
        Assert.Contains("current", await gameMaster.GetStringAsync("/mise-a-jour", cancellation));
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/mise-a-jour", cancellation)).StatusCode);
        Assert.Contains(
            "connectionId", await (await stranger.PostAsync("/salle/direct/negotiate?negotiateVersion=1", null, cancellation)).Content.ReadAsStringAsync(cancellation));
        Assert.Equal("/screen", (await stranger.GetAsync("/ecran", cancellation)).Headers.Location?.ToString());
    }

    [Fact]
    public void Speaks_the_language_of_the_table()
    {
        const int limit = 40;
        Assert.Equal("Ce nom est trop long (40 lettres au plus).", Texts.Say($"Ce nom est trop long ({limit} lettres au plus).", "fr"));
        Assert.Equal("This name is too long (40 letters at most).", Texts.Say($"Ce nom est trop long ({limit} lettres au plus).", "en"));
    }

    private async Task<HttpClient> ArriveAsync(string role, string name)
    {
        HttpClient client = _application.CreateClient();
        HttpResponseMessage answer = await client.PostAsJsonAsync($"/accounts/{role}", new { name }, TestContext.Current.CancellationToken);
        answer.EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client) =>
        (await client.GetAsync("/table/story", TestContext.Current.CancellationToken)).StatusCode;
}
