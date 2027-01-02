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
using Viginti.Rules;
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
    [InlineData("vingt-faces")]
    public async Task Every_roll_of_every_pack_can_be_made(string pack)
    {
        Person bob = await PlayAsync(pack);
        SystemPack system = Characters.System!;
        foreach (Roll roll in system.Rolls)
        {
            string[] picks = [.. roll.Add.Select(part => system.Traits.FirstOrDefault(group => group.Id == part.From[0])?.Traits[^1].Id ?? part.From[0])];
            Assert.NotNull(Characters.Roll(bob, new RollRequest(roll.Id, picks, null, new Chosen(), null)).Entry);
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

        JournalEntry entry = Characters.Roll(bob, new RollRequest("perception", ["per", "awareness"], null, Chosen("bonus", 1), [6])).Entry!;
        Assert.Equal($"{2 + 20 - 10 + 1 + 6}", entry.Reading.Total);
        Assert.Throws<CampaignException>(() => Characters.Roll(bob, new RollRequest("perception", ["per", "int"], null, new Chosen(), null)));
    }

    [Fact]
    public async Task What_the_game_master_keeps_secret_does_not_leave()
    {
        Person bob = await PlayAsync("ars-magica");
        Characters.RollInSecret("stress", 4242, new Chosen());
        Characters.Ask([Characters.CharacterOf(bob)], "perception", 4243, hidden: true);

        Assert.Equal("perception", Characters.SheetFor(bob).Sheet!.Ask!.RollId);
        string sent = JsonSerializer.Serialize(Characters.SheetFor(bob), AppJson.File)
            + JsonSerializer.Serialize(_application.Services.GetRequiredService<Room>().State, AppJson.File);
        // Whole numbers only: a random identifier may contain these digits.
        Assert.DoesNotMatch(@"(?<![\w.])424[23](?!\w)", sent);
        Assert.Empty(Characters.LastRolls);
        Assert.True(Assert.Single(Characters.State.Journal).Secret);

        // The answer tells whether the difficulty was reached, and the request is over.
        RollRequest request = new("perception", ["per", "awareness"], null, new Chosen(), [6]);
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
        RollRequest request = new("stealth-test", ["agility", "stealth"], null, Chosen("risk", 4), [0, 0, 2]);
        RollRequest again = request with { Typed = [3, 1], Again = true };
        Assert.Throws<CampaignException>(() => Characters.Roll(bob, again)); // nothing was thrown yet

        // The player must know the difficulty to choose the risk, unless it is hidden.
        Characters.Ask([id], "stealth-test", 5, hidden: true);
        Assert.Null(Characters.SheetFor(bob).Sheet!.Ask!.Difficulty);
        Characters.Ask([id], "stealth-test", 5, hidden: false);
        Assert.Equal(5, Characters.SheetFor(bob).Sheet!.Ask!.Difficulty);

        Assert.Equal("Raté (0 succès). Complication critique", Characters.Roll(bob, request).Entry!.Reading.Verdict);
        Assert.NotNull(Characters.Roll(bob, again with { Typed = [3] }).Next);
        Assert.Equal(2, Characters.SheetFor(bob).Sheet!.Gauges["anarchy"].Value); // one more for the complication, and not finished yet
        Assert.Equal("Réussi (5 succès). Complication critique", Characters.Roll(bob, again).Entry!.Reading.Verdict);
        Assert.Equal(1, Characters.SheetFor(bob).Sheet!.Gauges["anarchy"].Value);
        Characters.Roll(bob, again);
        Assert.Throws<CampaignException>(() => Characters.Roll(bob, again));
    }

    [Fact]
    public async Task What_a_character_is_changes_its_limits_and_its_start()
    {
        Person bob = await PlayAsync("shadowrun-anarchy");
        string id = Characters.CharacterOf(bob);
        Characters.SetTrait(id, "strength", 6);
        Characters.SetTrait(id, "stealth", 9);
        CharacterSheet sheet = Characters.SheetFor(bob).Sheet!;
        Assert.Equal(("human", 4, 8), (sheet.Kind, sheet.Traits["strength"], sheet.Traits["stealth"]));
        Assert.Equal(new GaugeState(4), sheet.Gauges["anarchy"]);

        Characters.SetKind(id, "troll");
        Characters.SetTrait(id, "strength", 7);
        sheet = Characters.SheetFor(bob).Sheet!;
        Assert.Equal((6, 3), (sheet.Traits["strength"], sheet.Gauges["anarchy"].Value));
        Assert.Throws<CampaignException>(() => Characters.SetKind(id, "dragon"));
        Characters.SetGauge(id, "anarchy", new GaugeState(14, 10)); // the version before had a maximum
        Assert.Equal(new GaugeState(14), Characters.SheetFor(bob).Sheet!.Gauges["anarchy"]);
        Characters.SetGauge(id, "light", new GaugeState(0, 9));
        Assert.Equal(3, Characters.SheetFor(bob).Sheet!.Gauges["light"].Max);
    }

    [Theory]
    [InlineData(5, 0, 0, 0)]
    [InlineData(6, 1, 0, 0)]
    [InlineData(8, 1, 0, 0)]
    [InlineData(9, 0, 1, 0)]
    [InlineData(11, 0, 1, 0)]
    [InlineData(12, 0, 0, 1)]
    public async Task A_blow_ticks_the_wound_that_it_causes(int damage, int light, int severe, int incapacitated)
    {
        Person bob = await PlayAsync("shadowrun-anarchy");
        string id = Characters.CharacterOf(bob);
        Characters.SetTrait(id, "strength", 3);
        Characters.SetTrait(id, "armor", 2);
        Characters.TakeDamage(id, "physical", damage);
        Assert.Equal((light, severe, incapacitated), Wounds(bob));
    }

    [Fact]
    public async Task A_wound_that_no_longer_fits_is_worse_and_the_last_one_hinders_for_a_while()
    {
        Person bob = await PlayAsync("shadowrun-anarchy");
        string id = Characters.CharacterOf(bob);
        for (int i = 0; i < 5; i++)
            Characters.TakeDamage(id, "matrix", 1);
        Assert.Equal((2, 1, 1), Wounds(bob));

        GaugeState wounds = Characters.SheetFor(bob).Sheet!.Gauges["light"];
        Assert.True(wounds.Fresh);
        Characters.SetGauge(id, "light", wounds with { Fresh = false });
        Assert.Equal(new GaugeState(2, 2), Characters.SheetFor(bob).Sheet!.Gauges["light"]);
        Assert.False(Characters.SheetFor(bob).Sheet!.Gauges["severe"].Fresh);
    }

    [Theory]
    [InlineData("sorcery-test", "willpower", "sorcery", 1, "Drain : désavantage en magie jusqu’à la fin de ta prochaine narration.", 0, 0, 4)]
    [InlineData("sorcery-test", "willpower", "sorcery", 2, "Drain : blessure légère.", 1, 0, 5)]
    [InlineData("skill", "willpower", "sorcery", 3, "Drain : blessure incapacitante.", 0, 1, 6)]
    [InlineData("stealth-test", "agility", "stealth", 2, "Points d’Anarchy +1.", 0, 0, 5)]
    public async Task A_complication_has_its_consequences(
        string roll, string attribute, string skill, int ones, string told, int light, int incapacitated, int anarchy)
    {
        Person bob = await PlayAsync("shadowrun-anarchy");
        Characters.SetTrait(Characters.CharacterOf(bob), skill, 8);
        Reading reading = Characters.Roll(bob, new RollRequest(roll, [attribute, skill], null, Chosen("risk", 4), [3, 0, ones])).Entry!.Reading;
        Assert.Contains(told, reading.Note);
        Assert.Equal((light, 0, incapacitated), Wounds(bob));
        Assert.Equal(anarchy, Characters.SheetFor(bob).Sheet!.Gauges["anarchy"].Value);
    }

    [Fact]
    public async Task The_matrix_watches_a_hacker_more_and_more()
    {
        Person bob = await PlayAsync("shadowrun-anarchy");
        string id = Characters.CharacterOf(bob);
        Characters.SetTrait(id, "hacking", 8);
        RollRequest request = new("hacking-test", ["logic", "hacking"], null, Chosen("risk", 2), [2, 0, 1]);
        Characters.Roll(bob, request);
        Characters.Roll(bob, request);
        Characters.Roll(bob, request with { Chosen = Chosen("risk", 4), Typed = [2, 0, 2] });
        IReadOnlyDictionary<string, GaugeState> gauges = Characters.SheetFor(bob).Sheet!.Gauges;
        Assert.Equal((4, 1), (gauges["matrix-risk"].Value, gauges["matrix-threshold"].Value));

        Characters.Ask([id], "hacking-test", 2, hidden: false);
        Reading reading = Characters.Roll(bob, request with { Chosen = Chosen("risk", 0), Typed = [2, 0, 0] }).Entry!.Reading;
        Assert.Equal("Il fallait 3 succès.", reading.Expected);
        Assert.Contains("9 dés, dont 4 de risque.", reading.Note);
        // Fighting there is not held back.
        Assert.Contains("9 dés.", Characters.Roll(bob, new RollRequest("cybercombat", ["willpower", "hacking"], null, Chosen("risk", 0), [2])).Entry!.Reading.Note);
    }

    [Theory]
    [InlineData(6, "sorcery-test", "sorcery", "4")]
    [InlineData(5, "sorcery-test", "sorcery", "3")]
    [InlineData(3, "sorcery-test", "sorcery", "2")]
    [InlineData(3, "composure", "survival", "4")]
    [InlineData(5, "astral-combat", "close-combat", "3")]
    public async Task Implants_weaken_the_magic(int essence, string roll, string skill, string hits)
    {
        Person bob = await PlayAsync("shadowrun-anarchy");
        Characters.SetTrait(Characters.CharacterOf(bob), "essence", essence);
        Characters.SetTrait(Characters.CharacterOf(bob), skill, 8);
        Assert.Equal(hits, Characters.Roll(bob, new RollRequest(roll, ["willpower", skill], null, Chosen("risk", 0), [4])).Entry!.Reading.Total);
    }

    [Fact]
    public async Task A_plan_gives_points_that_the_team_spends()
    {
        Person bob = await PlayAsync("shadowrun-anarchy");
        string id = Characters.CharacterOf(bob);
        Characters.SetTrait(id, "perception", 8);
        int Shared() => Characters.SheetFor(bob).TeamGauges.GetValueOrDefault("planning");
        RollRequest plan = new("planning-test", ["logic", "perception"], null, Chosen("risk", 0), [3]);
        Characters.Roll(bob, plan);
        Assert.Equal(3, Shared());
        Characters.Roll(bob, plan with { Typed = [5], Again = true, Price = "planning" });
        Assert.Equal(3 - 1 + 2, Shared());
        Assert.Equal(4, Characters.SheetFor(bob).Sheet!.Gauges["anarchy"].Value); // untouched
        Characters.Roll(bob, plan with { Chosen = Chosen("risk", 4), Typed = [5, 0, 3] }); // a disaster
        Assert.Equal(4, Shared());

        Characters.ChangeTeamGauge("planning", -9);
        Assert.Equal(0, Shared());
        Assert.Throws<CampaignException>(() => Characters.Roll(bob, plan with { Typed = [5], Again = true, Price = "planning" }));
        Assert.Throws<CampaignException>(() => Characters.Roll(bob, plan with { Typed = [5], Again = true, Price = "light" }));
        Assert.Throws<CampaignException>(() => Characters.ChangeTeamGauge("anarchy", 1));
    }

    private (int Light, int Severe, int Incapacitated) Wounds(Person person)
    {
        IReadOnlyDictionary<string, GaugeState> gauges = Characters.SheetFor(person).Sheet!.Gauges;
        return (gauges["light"].Value, gauges["severe"].Value, gauges["incapacitated"].Value);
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

    [Fact]
    public async Task What_is_calculated_follows_the_sheet_and_keeps_what_the_player_adds()
    {
        Person bob = await PlayAsync("cthulhu");
        string id = Characters.CharacterOf(bob);
        CharacterSheet Sheet() => Characters.SheetFor(bob).Sheet!;
        Characters.SetTrait(id, "con", 60);
        Characters.SetTrait(id, "siz", 70);
        Assert.Equal(new GaugeState(13, 13), Sheet().Gauges["hit-points"]);
        Characters.SetGauge(id, "hit-points", new GaugeState(13, 15));
        Assert.Equal(new GaugeState(13, 15), Sheet().Gauges["hit-points"]);
        Characters.SetTrait(id, "con", 80);
        Assert.Equal(new GaugeState(13, 17), Sheet().Gauges["hit-points"]);

        await InstallAsync(_application, "vingt-faces");
        Characters.SetTrait(id, "dex", 17);
        Characters.SetTrait(id, "stealth-training", 2);
        Characters.SetTrait(id, "level", 5);
        Assert.Equal((3, 3, 9, 13), (Sheet().Traits["dex-mod"], Sheet().Traits["proficiency"], Sheet().Traits["stealth"], Sheet().Traits["armor"]));
        Characters.SetTrait(id, "armor", 15); // a shield
        Characters.SetTrait(id, "dex", 12);
        Assert.Equal((13, 7), (Sheet().Traits["armor"], Sheet().Traits["stealth"]));
    }

    [Fact]
    public async Task A_game_that_nobody_thought_of_only_needs_a_pack()
    {
        Person bob = await PlayAsync("vingt-faces");
        string id = Characters.CharacterOf(bob);
        Characters.SetTrait(id, "dex", 16);
        Characters.SetTrait(id, "con", 14);
        Characters.SetTrait(id, "level", 3);
        int Hp() => Characters.SheetFor(bob).Sheet!.Gauges["hp"].Value;
        RollRequest attack = new("attack", ["dex-mod", "proficiency"], null, new Chosen(), [12]);
        Assert.Equal(("17", ""), Read(attack));
        Assert.Equal(("25", "Réussite critique"), Read(attack with { Chosen = Chosen("advantage", 1), Typed = [4, 20] }));
        Assert.Equal(("6", "Échec critique"), Read(attack with { Chosen = Chosen("advantage", -1), Typed = [18, 1] }));
        Assert.Equal(("8", "Réussite partielle"), Read(new RollRequest("stunt", ["dex-mod"], null, new Chosen(), [1, 4])));

        Assert.Equal(24, Hp());
        Characters.TakeDamage(id, "hit", 15);
        Characters.TakeDamage(id, "halved", 7);
        Assert.Equal(6, Hp());
        // A quarter of them left: the dice follow.
        Prepared prepared = Characters.Prepare(bob, attack);
        Assert.Equal(("Mal en point : désavantage d’office", -1, 5), (Assert.Single(prepared.Rules), prepared.Choices[0].Value, prepared.Score));
        Assert.NotNull(Characters.Roll(bob, attack).Next);
        Characters.Roll(bob, new RollRequest("rest", ["con-mod"], null, new Chosen(), [5]));
        Assert.Equal(13, Hp());
        Characters.TakeDamage(id, "hit", 99);
        Assert.Equal(0, Hp());

        (string, string) Read(RollRequest request) => Characters.Roll(bob, request).Entry!.Reading is var reading ? (reading.Total, reading.Verdict) : default;
    }

    [Fact]
    public async Task The_phone_learns_what_the_choices_are_worth()
    {
        Person bob = await PlayAsync("shadowrun-anarchy");
        string id = Characters.CharacterOf(bob);
        Characters.SetTrait(id, "agility", 4);
        Characters.SetTrait(id, "stealth", 5);
        Characters.SetEntry(id, "assets", new SheetEntry("", "Cape", new Dictionary<string, string> { ["reduction"] = "1", ["applies"] = "stealth", ["only"] = "la nuit" }));
        Characters.SetEntry(id, "assets", new SheetEntry("", "Lunettes", new Dictionary<string, string> { ["reduction"] = "1", ["applies"] = "perception" }));
        Characters.Ask([id], "stealth-test", 3, hidden: false);
        RollRequest request = new("stealth-test", ["agility", "stealth"], null, new Chosen(), null);
        Prepared prepared = Characters.Prepare(bob, request);
        Assert.Equal((9, 3), (prepared.Score, prepared.Difficulty));
        PreparedLine cape = Assert.Single(prepared.Choices.Single(choice => choice.Id == "reduction").Lines);
        Assert.Equal(("Cape", 1, "la nuit", false), (cape.Name, cape.Value, cape.Only, cape.Ticked));
        PreparedChoice risk = prepared.Choices.Single(choice => choice.Id == "risk");
        Assert.Equal((2, 1, 9), (risk.Value, risk.Option, risk.Max));
        Assert.Equal([1, 2, 4, 6], risk.Options);

        // What helps makes the same risk worth more dice.
        Chosen helped = new(Lines: new Dictionary<string, IReadOnlyList<string>> { ["reduction"] = [cape.Id] });
        prepared = Characters.Prepare(bob, request with { Chosen = helped });
        Assert.Equal((1, 5), (prepared.Choices.Single(choice => choice.Id == "reduction").Value, prepared.Choices.Single(choice => choice.Id == "risk").Value));
        Characters.Ask([id], "stealth-test", 3, hidden: true);
        Assert.Null(Characters.Prepare(bob, request).Difficulty);
        for (int i = 0; i < 20; i++)
            Characters.RollInSecret("pool", 30, Chosen("risk", 30));
        Assert.DoesNotContain(Characters.State.Journal, entry => entry.Reading.Note.Contains("Anarchy")); // no sheet receives it
        Assert.DoesNotContain(Characters.PrepareInSecret("pool", 8, new Chosen()).Choices, choice => choice.Id == "specialty");
    }

    [Fact]
    public async Task A_campaign_with_rules_from_before_the_formulas_keeps_everything_but_its_rules()
    {
        Person bob = await PlayAsync("ars-magica");
        await InstallAsync(_application, "ars-magica", """{"format":3,"id":"ars-magica","version":2,"dice":{"stress":{"method":"sum"}}}""");
        Assert.Null(Characters.System);
        await Assert.ThrowsAsync<CampaignException>(() => InstallAsync(_application, "ars-magica", """{"format":99}"""));
        await InstallAsync(_application, "ars-magica");
        Assert.Equal("Gautier", Characters.SheetFor(bob).Sheet!.Name);
    }

    private static Chosen Chosen(string choice, int value) => new(new Dictionary<string, int> { [choice] = value });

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

    private static async Task InstallAsync(WebApplicationFactory<Program> application, string pack, string? system = null)
    {
        system ??= PackFile.Write(PackFile.Read(await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Packs", $"{pack}.json"), Cancellation)));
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
