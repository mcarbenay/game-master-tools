using System.IO.Compression;
using System.Text.Json;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Characters;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using GameMaster.Server.Teams;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameMaster.Server.Tests;

/// <summary>A campaign with the real Ars Magica pack, as the workshop sends it.</summary>
public sealed class CharacterTests : IAsyncDisposable
{
    private const string Campaign = "01a2cd87-347f-77f8-91be-7e2c1b53da97";

    private readonly TemporaryFolder _data = new();
    private readonly WebApplicationFactory<Program> _application;

    public CharacterTests() => _application = Start();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;
    private CharacterTable Characters => _application.Services.GetRequiredService<CharacterTable>();

    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
        _data.Dispose();
    }

    [Theory]
    [InlineData("ars-magica")]
    [InlineData("cthulhu")]
    [InlineData("shadowrun")]
    [InlineData("shadowrun-anarchy")]
    public async Task Every_roll_of_every_pack_can_be_made(string pack)
    {
        Person bob = await PlayAsync(pack);
        SystemPack system = Characters.System!;
        foreach (Roll roll in system.Rolls)
        {
            string[] picks = [.. roll.Add.Select(part => system.Traits.FirstOrDefault(group => group.Id == part.From[0])?.Traits[^1].Id ?? part.From[0])];
            Assert.NotNull(Characters.Roll(bob, new RollRequest(roll.Id, picks, null, new RollOptions(), null)).Entry);
        }
    }

    [Fact]
    public async Task The_sheet_counts_in_the_roll()
    {
        Person bob = await PlayAsync("ars-magica");
        Characters.SetTrait(Characters.CharacterOf(bob), "per", 2);
        Characters.SetTrait(Characters.CharacterOf(bob), "awareness", 99); // at most 20
        Characters.SetGauge(Characters.CharacterOf(bob), "fatigue", new GaugeState(3));
        Characters.SetGauge(Characters.CharacterOf(bob), "wounds", new GaugeState(0, null, [2, 0, 1]));
        Assert.Equal(-3 - 2 - 5, Characters.SheetFor(bob).Sheet!.Penalty);

        JournalEntry entry = Characters.Roll(bob, new RollRequest("perception", ["per", "awareness"], null, new RollOptions(Bonus: 1), [6])).Entry!;
        Assert.Equal($"{2 + 20 - 10 + 1 + 6}", entry.Reading.Total);
        Assert.Throws<CampaignException>(() => Characters.Roll(bob, new RollRequest("perception", ["per", "int"], null, new RollOptions(), null)));
    }

    [Fact]
    public async Task What_the_game_master_keeps_secret_does_not_leave()
    {
        Person bob = await PlayAsync("ars-magica");
        Characters.RollInSecret("stress", 4242);
        Characters.Ask([Characters.CharacterOf(bob)], "perception", 4243, hidden: true);

        Assert.Equal("perception", Characters.SheetFor(bob).Sheet!.Ask!.RollId);
        string sent = JsonSerializer.Serialize(Characters.SheetFor(bob), AppJson.File)
            + JsonSerializer.Serialize(_application.Services.GetRequiredService<Room>().State, AppJson.File);
        // Whole numbers only: a random identifier may contain these digits.
        Assert.DoesNotMatch(@"(?<![\w.])424[23](?!\w)", sent);
        Assert.Empty(Characters.LastRolls);
        Assert.True(Assert.Single(Characters.State.Journal).Secret);

        // The answer tells whether the difficulty was reached, and the request is over.
        RollRequest request = new("perception", ["per", "awareness"], null, new RollOptions(), [6]);
        Reading reading = Characters.Roll(bob, request).Entry!.Reading;
        Assert.Equal(("Raté", null), (reading.Verdict, reading.Expected));
        Assert.Null(Characters.SheetFor(bob).Sheet!.Ask);
        Assert.Null(Assert.Single(Characters.LastRolls).Expected);
        Journal journal = _application.Services.GetRequiredService<Journal>();
        Assert.Null(Assert.Single(journal.ForPlayers(50).Lines, line => line.Kind == LineKind.Roll).Reading!.Expected);
        Assert.Equal("Il fallait atteindre 4243.", Characters.State.Journal[0].Reading.Expected);

        // Unless it is hidden, everyone learns what was needed.
        Characters.Ask([Characters.CharacterOf(bob)], "perception", 9, hidden: false);
        Assert.Equal("Il fallait atteindre 9.", Characters.Roll(bob, request).Entry!.Reading.Expected);
        Assert.Equal("Il fallait atteindre 9.", Characters.LastRolls[0].Expected);
    }

    [Fact]
    public async Task The_dice_are_thrown_again_against_a_point_and_the_complications_stay()
    {
        Person bob = await PlayAsync("shadowrun-anarchy");
        string id = Characters.CharacterOf(bob);
        Characters.SetTrait(id, "agility", 4);
        Characters.SetTrait(id, "stealth", 5);
        Characters.SetGauge(id, "anarchy", new GaugeState(1));
        RollRequest request = new("stealth-test", ["agility", "stealth"], null, new RollOptions(Risk: 4), [0, 0, 2]);
        RollRequest again = request with { Typed = [3, 1], Again = true };
        Assert.Throws<CampaignException>(() => Characters.Roll(bob, again)); // nothing was thrown yet

        // The player must know the difficulty to choose the risk, unless it is hidden.
        Characters.Ask([id], "stealth-test", 5, hidden: true);
        Assert.Null(Characters.SheetFor(bob).Sheet!.Ask!.Difficulty);
        Characters.Ask([id], "stealth-test", 5, hidden: false);
        Assert.Equal(5, Characters.SheetFor(bob).Sheet!.Ask!.Difficulty);

        Assert.Equal("Raté (0 succès). Complication critique", Characters.Roll(bob, request).Entry!.Reading.Verdict);
        Assert.NotNull(Characters.Roll(bob, again with { Typed = [3] }).Next);
        Assert.Equal(1, Characters.SheetFor(bob).Sheet!.Gauges["anarchy"].Value); // not finished yet
        Assert.Equal("Réussi (5 succès). Complication critique", Characters.Roll(bob, again).Entry!.Reading.Verdict);
        Assert.Equal(0, Characters.SheetFor(bob).Sheet!.Gauges["anarchy"].Value);
        Assert.Throws<CampaignException>(() => Characters.Roll(bob, again));
    }

    [Fact]
    public async Task Lines_are_written_changed_and_removed_on_a_sheet()
    {
        Person bob = await PlayAsync("shadowrun-anarchy");
        string id = Characters.CharacterOf(bob);
        IReadOnlyList<SheetEntry> Assets() => Characters.SheetFor(bob).Sheet!.Lists["assets"];
        Characters.SetEntry(id, "assets", new SheetEntry("", " Smartlink ", new Dictionary<string, string>
        {
            ["reduction"] = "9", ["applies"] = "ranged-weapons", ["level"] = "beaucoup", ["inconnu"] = "x",
        }));
        SheetEntry entry = Assert.Single(Assets());
        Assert.Equal("Smartlink", entry.Name);
        Assert.Equal(new Dictionary<string, string> { ["reduction"] = "3", ["applies"] = "ranged-weapons" }, entry.Values);

        Characters.SetEntry(id, "assets", entry with { Name = "Yeux", Values = new Dictionary<string, string> { ["applies"] = "armor" } });
        Assert.Equal("Yeux", Assert.Single(Assets()).Name);
        Assert.Empty(Assets()[0].Values); // an armor is no skill
        Assert.Throws<CampaignException>(() => Characters.SetEntry(id, "assets", entry with { Name = " " }));
        Assert.Throws<CampaignException>(() => Characters.SetEntry(id, "assets", entry with { Id = "parti" }));
        Assert.Throws<CampaignException>(() => Characters.SetEntry(id, "sorts", entry));

        _application.Services.GetRequiredService<SettingsStore>().Dispose(); // Writes at once.
        _application.Services.GetRequiredService<TeamStore>().Dispose();
        await using WebApplicationFactory<Program> restarted = Start();
        CharacterTable characters = restarted.Services.GetRequiredService<CharacterTable>();
        Assert.Equal("Yeux", Assert.Single(characters.SheetFor(bob).Sheet!.Lists["assets"]).Name);
        characters.RemoveEntry(id, "assets", entry.Id);
        Assert.Empty(characters.SheetFor(bob).Sheet!.Lists["assets"]);
    }

    [Fact]
    public async Task The_game_master_has_no_sheet()
    {
        await PlayAsync("ars-magica");
        Person ada = _application.Services.GetRequiredService<PeopleStore>().All.Single(person => person.GameMaster);
        Assert.Null(Characters.SheetFor(ada).Sheet);
        Assert.Throws<CampaignException>(() => Characters.CharacterOf(ada));
    }

    [Fact]
    public async Task Sheets_survive_a_restart_and_a_change_of_system()
    {
        Person bob = await PlayAsync("ars-magica");
        _application.Services.GetRequiredService<TeamStore>().RenameCharacter(Characters.CharacterOf(bob), " Gautier  le Roux ");
        Characters.SetTrait(Characters.CharacterOf(bob), "str", 3);
        await InstallAsync(_application, "shadowrun");
        Assert.Equal(1, Characters.SheetFor(bob).Sheet!.Traits["body"]);
        await InstallAsync(_application, "ars-magica");

        _application.Services.GetRequiredService<SettingsStore>().Dispose(); // Writes at once.
        _application.Services.GetRequiredService<TeamStore>().Dispose();
        await using WebApplicationFactory<Program> restarted = Start();
        CharacterSheet sheet = restarted.Services.GetRequiredService<CharacterTable>().SheetFor(bob).Sheet!;
        Assert.Equal(("Gautier le Roux", 3), (sheet.Name, sheet.Traits["str"]));
    }

    private WebApplicationFactory<Program> Start() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host => host.UseSetting("donnees", _data.Path));

    private async Task<Person> PlayAsync(string pack)
    {
        PeopleStore people = _application.Services.GetRequiredService<PeopleStore>();
        people.BecomeGameMaster("Ada");
        people.Join("Bob");
        await InstallAsync(_application, pack);
        _application.Services.GetRequiredService<TableService>().Launch(Campaign, null);
        Person bob = people.All.Single(person => person.Name == "Bob");
        Characters.Create(bob, "Gautier");
        return bob;
    }

    private static async Task InstallAsync(WebApplicationFactory<Program> application, string pack)
    {
        string system = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Packs", $"{pack}.json"), Cancellation);
        using MemoryStream file = new();
        await using (ZipArchive archive = new(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            await using StreamWriter writer = new(archive.CreateEntry("campagne.json").Open());
            await writer.WriteAsync($$"""
                {"format":1,"exportedAt":"2026-12-31T19:00:00Z","lore":[],"sessions":[],"ambiances":[],"scenes":[],"medias":[],
                 "campaign":{"id":"{{Campaign}}","name":"La cloche","game":"{{pack}}"},"system":{{system}}}
                """);
        }
        file.Position = 0;
        await application.Services.GetRequiredService<TableService>().InstallAsync(file, Cancellation);
    }
}
