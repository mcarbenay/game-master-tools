using System.Net;
using System.Net.Http.Json;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Extras;
using GameMaster.Server.Locks;
using GameMaster.Server.People;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameMaster.Server.Tests;

/// <summary>The two codes of the table, on the whole application.</summary>
public sealed class LockTests : IAsyncDisposable
{
    private readonly TemporaryFolder _data = new();
    private readonly Clock _clock = new();
    private WebApplicationFactory<Program> _application;

    public LockTests() => _application = Start();

    private TableLocks Locks => Get<TableLocks>();

    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
        _data.Dispose();
    }

    [Fact]
    public async Task A_table_with_a_code_says_nothing_after_a_restart()
    {
        Get<PeopleStore>().BecomeGameMaster("Ada");
        Assert.False(Get<Room>().State.Locked);
        Locks.SetTableCode("", "1234");
        Assert.False(Locks.Closed); // Whoever chose it goes on.
        Assert.DoesNotContain("1234", SettingsText(), StringComparison.Ordinal);

        await RestartAsync();
        Assert.True(Get<Room>().State.Locked);
        Assert.Empty(Get<Room>().State.Present);
        using HttpClient client = _application.CreateClient();
        foreach (string path in new[] { "/accounts/players", "/room/journal?count=1", "/table/story", "/updates", "/ambiance/live", "/extras/pages/a/b" })
            Assert.Equal(HttpStatusCode.Locked, (await client.GetAsync(path, TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health", TestContext.Current.CancellationToken)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, await OpenAsync(client, "4321"));
        Assert.True(Locks.Closed);
        Assert.Equal(HttpStatusCode.NoContent, await OpenAsync(client, "1234"));
        Assert.False(Get<Room>().State.Locked);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/accounts/players", TestContext.Current.CancellationToken)).StatusCode);

        Locks.Close();
        Assert.Equal(HttpStatusCode.Locked, (await client.GetAsync("/accounts/players", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public void Guessing_soon_takes_too_long()
    {
        Locks.SetTableCode("", "1234");
        Locks.Close();
        foreach (int _ in Enumerable.Range(0, 5))
            Assert.Equal("Ce n'est pas le bon code.", Refusal(() => Locks.Open("0000")));
        Assert.StartsWith("Trop d'essais.", Refusal(() => Locks.Open("1234")), StringComparison.Ordinal);
        _clock.Now += TimeSpan.FromMinutes(1);
        Refusal(() => Locks.Open("0000"));
        Assert.StartsWith("Trop d'essais.", Refusal(() => Locks.Open("1234")), StringComparison.Ordinal); // One try a minute from now on.
        _clock.Now += TimeSpan.FromMinutes(1);
        Locks.Open("1234");
        Assert.False(Locks.Closed);
    }

    [Fact]
    public void A_code_is_only_changed_by_who_knows_it()
    {
        Assert.Throws<PeopleException>(Locks.Close); // Nobody could open it again.
        Assert.Throws<PeopleException>(() => Locks.SetTableCode("", "123"));
        Assert.Throws<PeopleException>(() => Locks.SetTableCode("", "12a4"));
        Locks.SetTableCode("", "1234");
        Assert.Throws<PeopleException>(() => Locks.SetTableCode("", "5678"));
        Assert.Throws<PeopleException>(() => Locks.SetTableCode("", ""));
        Locks.SetTableCode("1234", "5678");
        Assert.Throws<PeopleException>(() => Locks.SetPrivateCode(Device("Ada"), "", "5678"));
        Locks.SetTableCode("5678", "");
        Assert.False(Locks.StateFor(null).TableCode);
    }

    [Fact]
    public void The_private_content_opens_on_one_device_for_a_while()
    {
        HttpContext tablet = Device("Ada");
        HttpContext other = Device("Bob");
        Assert.Throws<PeopleException>(() => Locks.OpenPrivate(tablet, "1234"));
        Locks.SetPrivateCode(tablet, "", "1234");
        Assert.True(Locks.IsPrivateOpen(tablet));
        Assert.False(Locks.IsPrivateOpen(other));
        Assert.False(Locks.IsPrivateOpen(null));

        Locks.ClosePrivate(tablet);
        Assert.False(Locks.IsPrivateOpen(tablet));
        Assert.Throws<PeopleException>(() => Locks.OpenPrivate(tablet, "0000"));
        Locks.OpenPrivate(tablet, "1234");
        Assert.True(Locks.IsPrivateOpen(tablet));
        _clock.Ring();
        Assert.False(Locks.IsPrivateOpen(tablet));

        Locks.OpenPrivate(tablet, "1234");
        Locks.SetTableCode("", "9999");
        Locks.Close();
        Locks.Open("9999");
        Assert.False(Locks.IsPrivateOpen(tablet));
    }

    [Fact]
    public void Without_the_code_nothing_tells_that_a_private_game_exists()
    {
        ShownGame open = new("open", "Ouvert", 1, 2, null, [], null, null, null, null, null, Private: false);
        ShownGame hidden = new("hidden", "Caché", 1, 2, null, [], null, null, null, null, null, Private: true);
        ExtrasState all = new([new("mixed", "Mélangés", null, false, [open, hidden]), new("adults", "Adultes", null, false, [hidden])], null);
        ShownPackage left = Assert.Single(all.WithoutPrivate().Packages);
        Assert.Equal("open", Assert.Single(left.Games).Id);
    }

    [Fact]
    public async Task A_forgotten_code_is_erased_from_the_machine()
    {
        Locks.SetTableCode("", "1234");
        Locks.SetPrivateCode(Device("Ada"), "", "5678");
        string file = Path.Combine(_data.Path, "reset-codes");
        await File.WriteAllTextAsync(file, "", TestContext.Current.CancellationToken);
        await RestartAsync();
        Assert.False(Locks.Closed);
        Assert.Equal(new LocksState(false, false, false), Locks.StateFor(null));
        Assert.False(File.Exists(file));
    }

    private static string Refusal(Action action) => Assert.Throws<PeopleException>(action).Message;

    private static async Task<HttpStatusCode> OpenAsync(HttpClient client, string code) =>
        (await client.PostAsJsonAsync("/lock/open", new { code }, TestContext.Current.CancellationToken)).StatusCode;

    private DefaultHttpContext Device(string name)
    {
        DefaultHttpContext device = new() { RequestServices = _application.Services };
        device.Request.Headers.Cookie = $"table={Get<PeopleStore>().Join(name)}";
        return device;
    }

    private string SettingsText() => System.Text.Json.JsonSerializer.Serialize(Get<SettingsStore>().Read(s => s.TableCode));

    private async Task RestartAsync()
    {
        await _application.DisposeAsync();
        _application = Start();
    }

    private WebApplicationFactory<Program> Start() => new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
        .UseSetting("donnees", _data.Path)
        .ConfigureServices(services => services.AddSingleton<TimeProvider>(_clock)));

    private T Get<T>() where T : notnull => _application.Services.GetRequiredService<T>();

    private sealed class Clock : TimeProvider
    {
        private Action? _ring;

        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;

        /// <summary>Only the long ones wait for <see cref="Ring"/>: those of the other services go on.</summary>
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            if (dueTime != TableLocks.PrivateLifetime)
                return base.CreateTimer(callback, state, dueTime, period);
            _ring = () => callback(state);
            return base.CreateTimer(_ => { }, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        public void Ring() => _ring!();
    }
}
