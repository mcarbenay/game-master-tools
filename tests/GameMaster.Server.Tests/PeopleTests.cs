using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.People;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class PeopleTests : IDisposable
{
    private readonly TemporaryFolder _data = new();
    private readonly SettingsStore _settings;
    private readonly Clock _clock = new();
    private readonly PeopleStore _people;

    public PeopleTests()
    {
        _settings = new SettingsStore(_data.Path, NullLogger<SettingsStore>.Instance);
        _people = new PeopleStore(_settings, _clock);
    }

    public void Dispose()
    {
        _settings.Dispose();
        _data.Dispose();
    }

    [Fact]
    public void Only_the_first_one_takes_the_role()
    {
        string token = _people.BecomeGameMaster("Ada");
        Assert.True(_people.Find(token)!.GameMaster);
        Assert.Throws<PeopleException>(() => _people.BecomeGameMaster("Bob"));
        Assert.False(_people.Find(_people.Join("Bob"))!.GameMaster);
    }

    [Fact]
    public void A_player_cannot_come_back_as_the_game_master()
    {
        _people.BecomeGameMaster("Ada");
        Assert.Throws<PeopleException>(() => _people.Join(" ada "));
    }

    [Fact]
    public void A_name_already_here_is_the_same_person()
    {
        Person first = _people.Find(_people.Join("Bob"))!;
        Person second = _people.Find(_people.Join("  bob"))!;
        Assert.Equal(first, second);
    }

    [Fact]
    public void An_invitation_works_once_and_not_for_long()
    {
        string token = _people.BecomeGameMaster("Ada");
        string code = _people.Invite().Code;
        Assert.Equal(_people.Find(token), _people.Find(_people.AcceptInvitation(code)));
        Assert.Throws<PeopleException>(() => _people.AcceptInvitation(code));

        code = _people.Invite().Code;
        _clock.Now += TimeSpan.FromMinutes(6);
        Assert.Throws<PeopleException>(() => _people.AcceptInvitation(code));
    }

    [Fact]
    public void Handing_over_moves_the_role_and_cancels_the_invitation()
    {
        string ada = _people.BecomeGameMaster("Ada");
        string bob = _people.Join("Bob");
        string code = _people.Invite().Code;
        _people.HandOver(_people.Find(bob)!.Id);

        Assert.False(_people.Find(ada)!.GameMaster);
        Assert.True(_people.Find(bob)!.GameMaster);
        Assert.Throws<PeopleException>(() => _people.AcceptInvitation(code));
    }

    [Fact]
    public void Removing_someone_forgets_their_devices()
    {
        string ada = _people.BecomeGameMaster("Ada");
        string bob = _people.Join("Bob");
        _people.Remove(_people.Find(bob)!.Id);
        Assert.Null(_people.Find(bob));
        Assert.Throws<PeopleException>(() => _people.Remove(_people.Find(ada)!.Id));
    }

    [Fact]
    public void A_file_on_the_machine_frees_the_role_once()
    {
        _people.BecomeGameMaster("Ada");
        File.WriteAllText(Path.Combine(_data.Path, "nouveau-mj"), "");
        Assert.True(_people.NeedsGameMaster);
        Assert.True(_people.Find(_people.BecomeGameMaster("Ada"))!.GameMaster);
        Assert.False(_people.NeedsGameMaster);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
