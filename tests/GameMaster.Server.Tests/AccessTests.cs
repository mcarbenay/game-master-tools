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
        using HttpClient gameMaster = await ArriveAsync("mj", "Ada");
        using HttpClient player = await ArriveAsync("joueurs", "Bob");
        using HttpClient stranger = _application.CreateClient();

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(gameMaster));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(player));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(stranger));
    }

    private async Task<HttpClient> ArriveAsync(string role, string name)
    {
        HttpClient client = _application.CreateClient();
        HttpResponseMessage answer = await client.PostAsJsonAsync($"/comptes/{role}", new { name }, TestContext.Current.CancellationToken);
        answer.EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client) =>
        (await client.GetAsync("/table/recit", TestContext.Current.CancellationToken)).StatusCode;
}
