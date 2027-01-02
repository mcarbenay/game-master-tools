using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Characters;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using GameMaster.Server.Teams;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Viginti.Rules;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class TeamTests : IAsyncDisposable
{
    private const string Campaign = "01a2cd87-347f-77f8-91be-7e2c1b53da97";
    private const string Session = "01a2cd87-347f-77f8-91be-7e2c1b53da01";

    private readonly TemporaryFolder _data = new();
    private readonly TemporaryFolder _elsewhere = new();
    private readonly Clock _clock = new();
    private readonly WebApplicationFactory<Program> _application;

    public TeamTests() => _application = Start(_data);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;
    private TeamStore Teams => Get<TeamStore>();
    private CharacterTable Characters => Get<CharacterTable>();
    private Journal Journal => Get<Journal>();
    private TableService Table => Get<TableService>();
    private string TeamId => Get<SettingsStore>().Read(s => s.Active)!.TeamId!;
    private Person Ada => Get<PeopleStore>().All.Single(person => person.Name == "Ada");
    private Person Bob => Get<PeopleStore>().All.Single(person => person.Name == "Bob");

    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
        _data.Dispose();
        _elsewhere.Dispose();
    }

    [Fact]
    public async Task Two_teams_play_the_same_campaign_apart()
    {
        await PlayAsync();
        string first = TeamId;
        Characters.Create(Bob, "Gautier");
        string second = Teams.Create("  Les   autres ", "ars-magica");
        Table.Launch(Campaign, null, second);

        Assert.Null(Characters.SheetFor(Bob).Sheet);
        Assert.Equal("Les autres", Characters.SheetFor(Bob).Team);
        Assert.Null(Table.Status.Teams.Single(team => team.Id == second).Campaigns.Single().SessionId);
        Assert.Equal(Session, Table.Status.Teams.Single(team => team.Id == first).Campaigns.Single().SessionId);

        Table.Launch(Campaign, Session, first);
        Assert.Equal("Gautier", Characters.SheetFor(Bob).Sheet!.Name);
    }

    [Fact]
    public async Task A_player_has_several_characters_and_a_character_several_players()
    {
        await PlayAsync();
        Get<PeopleStore>().Join("Cléo");
        Person cleo = Get<PeopleStore>().All.Single(person => person.Name == "Cléo");
        Characters.Create(Bob, "Mage");
        Teams.AddCharacter(TeamId, "Servant", [Bob.Id, cleo.Id]);
        Assert.Equal("Mage", Characters.SheetFor(Bob).Sheet!.Name);
        Assert.Equal(["Mage", "Servant"], Characters.SheetFor(Bob).Characters.Select(one => one.Name));
        Assert.Equal("Servant", Characters.SheetFor(cleo).Sheet!.Name);

        string mage = Characters.CharacterOf(Bob);
        Characters.Play(Bob, Characters.CharacterOf(cleo));
        Assert.Equal("Servant", Characters.SheetFor(Bob).Sheet!.Name);
        Assert.Throws<CampaignException>(() => Characters.Play(cleo, mage));
    }

    [Fact]
    public async Task Only_the_characters_of_this_evening_are_in_play()
    {
        await PlayAsync();
        string mage = Characters.Create(Bob, "Mage");
        string guard = Teams.AddCharacter(TeamId, "Garde", [], "garde", "grogs");
        string cook = Teams.AddCharacter(TeamId, "Cuisinière", []);
        Table.Close();
        _clock.Forward(TimeSpan.FromDays(7));
        Table.Launch(Campaign, Session, null);
        Assert.Equal(["Mage"], InPlay());

        // Anybody's: a player takes it, without leaving their own.
        Assert.Throws<CampaignException>(() => Characters.Play(Bob, guard));
        Teams.SetEveryone(guard, true);
        Characters.Play(Bob, guard);
        Assert.Equal("garde", Characters.SheetFor(Bob).Sheet!.Role);
        Assert.Equal([mage], Characters.SheetFor(Bob).Mine.Select(one => one.Id));
        Assert.Equal(["Mage", "Garde"], InPlay());

        Characters.SetInPlay(cook, true);
        Characters.SetInPlay(mage, false);
        Assert.Equal(["Garde", "Cuisinière"], InPlay());
        Table.Close();
        Table.Launch(Campaign, Session, null);
        Assert.Equal(["Garde", "Cuisinière"], InPlay());
        _clock.Forward(TimeSpan.FromDays(7));
        Table.Launch(Campaign, Session, null);
        Assert.Equal(["Garde"], InPlay());

        string[] InPlay() => [.. Characters.State.Sheets.Select(sheet => sheet.Name)];
    }

    [Fact]
    public async Task A_team_knows_its_players_and_its_groups()
    {
        await PlayAsync();
        string team = TeamId;
        Teams.AddPlayer(team, Bob.Id);
        Journal.Arrive(["Bob"]);
        string guard = Teams.AddCharacter(team, "Garde", [Bob.Id], "garde", "grogs");
        TeamSummary known = Table.Status.Teams.Single();
        Assert.Equal(["magi", "companions", "grogs"], known.Groups.Select(group => group.Id));
        MemberSummary bob = Assert.Single(known.Players);
        Assert.Equal(("Bob", guard), (bob.Name, bob.CharacterId));
        Assert.NotNull(bob.SeenAt);
        CharacterSummary character = Assert.Single(known.Characters);
        Assert.Equal(("garde", "grogs", false), (character.Role, character.Group, character.Everyone));

        Teams.RemovePlayer(team, Bob.Id);
        Assert.Empty(Table.Status.Teams.Single().Players);
        Assert.Empty(Table.Status.Teams.Single().Characters.Single().Players);

        // A newcomer joins the team with one of those that anyone plays, and only that way.
        Assert.Throws<CampaignException>(() => Characters.Play(Bob, guard));
        Assert.Empty(Table.Status.Teams.Single().Players);
        Teams.SetEveryone(guard, true);
        Characters.Play(Bob, guard);
        Assert.Equal(guard, Assert.Single(Table.Status.Teams.Single().Players).CharacterId);
    }

    [Fact]
    public async Task A_sheet_is_filled_in_between_two_games()
    {
        await PlayAsync();
        string guard = Teams.AddCharacter(TeamId, "Garde", []);
        Table.Close();
        using HttpClient master = await GameMasterAsync(_application);
        Characters.SetTrait(guard, "str", 2);
        Characters.SetGauge(guard, "fatigue", new GaugeState(1));
        JsonElement open = await master.GetFromJsonAsync<JsonElement>($"/table/characters/{guard}", Cancellation);
        Assert.Equal(2, open.GetProperty("sheet").GetProperty("traits").GetProperty("str").GetInt32());
        Assert.Equal(HttpStatusCode.OK, (await master.GetAsync(open.GetProperty("system").GetString(), Cancellation)).StatusCode);
        Assert.DoesNotContain(Journal.Page(Table.Status.Teams.Single().Id, 200, true).Lines, line => line.Kind == LineKind.Gauge);

        Table.Delete(Campaign);
        Assert.Throws<CampaignException>(() => Characters.SetTrait(guard, "str", 1));
    }

    [Fact]
    public async Task The_journal_tells_what_happened()
    {
        await PlayAsync();
        Journal.Arrive(["Bob"]);
        Journal.Arrive(["Bob", "Cléo"]);
        Journal.Scene("s1", "Le parvis");
        Journal.Scene("s1", "Le parvis");
        Characters.Create(Bob, "Gautier");
        string gautier = Characters.CharacterOf(Bob);
        Characters.SetGauge(gautier, "wounds", new GaugeState(0, null, [1, 0, 0]));
        Characters.SetGauge(gautier, "wounds", new GaugeState(0, null, [2, 0, 0]));
        Characters.Roll(Bob, new RollRequest("perception", ["per", "awareness"], null, new Chosen(), [6]));
        Characters.RollInSecret("stress", 3);
        Journal.Note(Ada, "Le curé ment.", secret: true);
        Journal.Note(Bob, " On a trouvé la cloche. ", secret: false);

        JournalLine[] lines = [.. Journal.Page(TeamId, 200, withSecrets: true).Lines.Reverse()];
        Assert.Equal(
            [LineKind.Game, LineKind.Scene, LineKind.Gauge, LineKind.Roll, LineKind.Roll, LineKind.Note, LineKind.Note],
            lines.Select(line => line.Kind));
        Assert.Equal(("La cloche muette", "Première soirée"), (lines[0].Text, lines[0].Session));
        Assert.Equal(["Bob", "Cléo"], lines[0].Present);
        Assert.Equal(("Gautier", "0", "2 Légère"), (lines[2].Who, lines[2].Before, lines[2].After));
        Assert.Equal(["s1"], Journal.PlayedScenes());

        string seen = JsonSerializer.Serialize(Journal.ForPlayers(200), AppJson.File);
        Assert.Contains("On a trouvé la cloche.", seen);
        Assert.DoesNotContain("curé", seen);
        Assert.DoesNotContain("secret\": true", seen);
        Assert.Equal(5, Journal.ForPlayers(200).Lines.Count);
    }

    [Fact]
    public async Task A_change_undone_at_once_is_not_told_but_a_later_one_is()
    {
        await PlayAsync();
        Characters.Create(Bob, "Gautier");
        string gautier = Characters.CharacterOf(Bob);
        Characters.SetGauge(gautier, "fatigue", new GaugeState(2));
        Characters.SetGauge(gautier, "fatigue", new GaugeState(0));
        Assert.DoesNotContain(Journal.Page(TeamId, 200, true).Lines, line => line.Kind == LineKind.Gauge);
        Characters.SetGauge(gautier, "fatigue", new GaugeState(1));
        _clock.Forward(TimeSpan.FromMinutes(5));
        Characters.SetGauge(gautier, "fatigue", new GaugeState(2));
        Assert.Equal(2, Journal.Page(TeamId, 200, true).Lines.Count(line => line.Kind == LineKind.Gauge));
    }

    [Fact]
    public async Task A_screen_learns_how_old_a_roll_is()
    {
        await PlayAsync();
        Characters.Create(Bob, "Gautier");
        Characters.Roll(Bob, new RollRequest("perception", ["per", "awareness"], null, new Chosen(), [6]));
        _clock.Forward(TimeSpan.FromSeconds(20));
        Assert.InRange(Assert.Single(Characters.LastRolls).Age, 20, 25); // the clock of the test keeps running
    }

    [Fact]
    public async Task Everyone_changes_their_own_notes_only()
    {
        await PlayAsync();
        Journal.Note(Bob, "Un", secret: false);
        Journal.Note(Ada, "Deux", secret: false);
        JournalLine[] notes = [.. Journal.ForPlayers(200).Lines.Where(line => line.Kind == LineKind.Note)];
        Assert.Throws<CampaignException>(() => Journal.ChangeNote(Bob, notes[0].Id, "Non"));
        Assert.Throws<CampaignException>(() => Journal.RemoveNote(Bob, notes[0].Id));
        Assert.Throws<CampaignException>(() => Journal.ChangeNote(Ada, notes[1].Id, "Non"));
        Assert.Throws<CampaignException>(() => Journal.Note(Bob, "  ", secret: false));
        Journal.ChangeNote(Bob, notes[1].Id, "Trois");
        Journal.RemoveNote(Ada, notes[0].Id);
        Assert.Equal(["Trois"], Journal.ForPlayers(200).Lines.Where(line => line.Kind == LineKind.Note).Select(line => line.Text));
    }

    [Fact]
    public async Task Coming_back_the_same_evening_is_the_same_game()
    {
        await PlayAsync();
        Table.Close();
        _clock.Forward(TimeSpan.FromHours(1));
        Table.Launch(Campaign, Session, null);
        Assert.Single(Journal.Page(TeamId, 200, true).Lines);
        _clock.Forward(TimeSpan.FromDays(7));
        Table.Launch(Campaign, Session, null);
        Assert.Equal(2, Journal.Page(TeamId, 200, true).Lines.Count);
    }

    [Fact]
    public async Task A_long_journal_comes_page_by_page()
    {
        await PlayAsync();
        for (int i = 0; i < 250; i++)
            Journal.Note(Ada, $"{i}", secret: i % 2 == 0);
        JournalPage page = Journal.Page(TeamId, 200, true);
        Assert.Equal((200, true, "249"), (page.Lines.Count, page.More, page.Lines[0].Text));
        Assert.Equal((251, false), (Journal.Page(TeamId, 400, true).Lines.Count, Journal.Page(TeamId, 400, true).More));
        Assert.Equal((126, false), (Journal.ForPlayers(200).Lines.Count, Journal.ForPlayers(200).More));
    }

    [Fact]
    public async Task Removing_a_campaign_keeps_the_team_and_a_playing_team_stays()
    {
        await PlayAsync();
        string team = TeamId;
        Characters.Create(Bob, "Gautier");
        Assert.Throws<CampaignException>(() => Table.DeleteTeam(team));
        Table.Close();
        Table.Delete(Campaign);
        Assert.Equal("Gautier", Table.Status.Teams.Single().Characters.Single().Name);
        Table.DeleteTeam(team);
        Assert.Empty(Table.Status.Teams);
        Assert.Empty(Directory.GetFiles(Path.Combine(_data.Path, "equipes"), "*.json"));
    }

    [Fact]
    public async Task A_team_travels_to_another_table_where_its_players_are_known_by_name()
    {
        await PlayAsync();
        Characters.Create(Bob, "Gautier");
        Characters.SetTrait(Characters.CharacterOf(Bob), "str", 3);
        using HttpClient ada = await GameMasterAsync(_application);
        byte[] file = await ada.GetByteArrayAsync($"/table/teams/{TeamId}/file", Cancellation);

        await using WebApplicationFactory<Program> other = Start(_elsewhere);
        using HttpClient zoe = await GameMasterAsync(other, "Zoé");
        using HttpResponseMessage added = await zoe.PostAsync("/table/teams", new ByteArrayContent(file), Cancellation);
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        other.Services.GetRequiredService<PeopleStore>().Join("bob");
        await InstallAsync(other);
        other.Services.GetRequiredService<TableService>().Launch(Campaign, null, null);
        Person bob = other.Services.GetRequiredService<PeopleStore>().All.Single(person => person.Name == "bob");
        Assert.Equal(3, other.Services.GetRequiredService<CharacterTable>().SheetFor(bob).Sheet!.Traits["str"]);

        // A second time, only with a yes.
        other.Services.GetRequiredService<TeamStore>().Rename(TeamId, "Changée");
        JsonElement asked = await (await zoe.PostAsync("/table/teams", new ByteArrayContent(file), Cancellation)).Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.NotEqual(JsonValueKind.Null, asked.GetProperty("known").ValueKind);
        Assert.Equal("Changée", other.Services.GetRequiredService<TableService>().Status.Teams.Single().Name);
        await zoe.PostAsync("/table/teams?replace=true", new ByteArrayContent(file), Cancellation);
        Assert.Equal("Première équipe", other.Services.GetRequiredService<TableService>().Status.Teams.Single().Name);
    }

    [Theory]
    [InlineData("bonjour")]
    [InlineData("{}")]
    [InlineData("""{"format":1,"team":{"id":"../../reglages","name":"x"}}""")]
    [InlineData("""{"format":1,"team":{"id":"0123456789abcdef0123456789abcdef","characters":null}}""")]
    [InlineData("""{"format":2,"team":{"id":"0123456789abcdef0123456789abcdef"}}""")]
    public async Task A_file_that_is_not_a_team_is_refused(string content)
    {
        using HttpClient ada = await GameMasterAsync(_application);
        using HttpResponseMessage response = await ada.PostAsync("/table/teams", new StringContent(content), Cancellation);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(Table.Status.Teams);
    }

    [Fact]
    public async Task The_whole_journal_is_for_the_game_master()
    {
        await PlayAsync();
        Journal.Note(Ada, "Le curé ment.", secret: true);
        using HttpClient stranger = _application.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync($"/table/teams/{TeamId}/journal?count=200", Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync($"/table/teams/{TeamId}/file", Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/room/journal?count=200", Cancellation)).StatusCode);
        await stranger.PostAsJsonAsync("/accounts/players", new { Name = "Bob" }, Cancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync($"/table/teams/{TeamId}/journal?count=200", Cancellation)).StatusCode);
        Assert.DoesNotContain("curé", await stranger.GetStringAsync("/room/journal?count=200", Cancellation));
    }

    [Fact]
    public async Task What_was_played_before_the_teams_goes_to_a_first_one()
    {
        await PlayAsync();
        string team = TeamId;
        string bob = Bob.Id;
        Get<SettingsStore>().Update(s =>
        {
            s.Active = new ActiveGame(Campaign, Session);
            s.LastSessions[Campaign] = Session;
            s.Progress[Campaign] = new CampaignProgress
            {
                MapId = "m1",
                Characters = { [bob] = new Character { Traits = { ["str"] = 2 } } },
            };
        });
        Get<SettingsStore>().Dispose();
        Teams.Delete(team);
        Teams.Dispose();

        await using WebApplicationFactory<Program> restarted = Start(_data);
        SettingsStore settings = restarted.Services.GetRequiredService<SettingsStore>();
        TeamSummary only = Assert.Single(restarted.Services.GetRequiredService<TableService>().Status.Teams);
        Assert.Equal(("ars-magica", only.Id), (only.Game, settings.Read(s => s.Active)!.TeamId));
        Assert.Equal(Session, Assert.Single(only.Campaigns).SessionId);
        CharacterSheet sheet = restarted.Services.GetRequiredService<CharacterTable>().SheetFor(Bob).Sheet!;
        Assert.Equal(("Bob", 2), (sheet.Name, sheet.Traits["str"]));
        Assert.Empty(settings.Read(s => s.Progress));
        Assert.True(File.Exists(Path.Combine(_data.Path, "equipes", $"{only.Id}.json")));
    }

    [Fact]
    public async Task The_workshop_receives_the_team()
    {
        ConcurrentQueue<string> received = [];
        ConcurrentQueue<string> files = [];
        string[] missing = [];
        int answer = 204;
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using WebApplication workshop = builder.Build();
        workshop.MapPost("/api/teams", async (HttpRequest request) =>
        {
            received.Enqueue(await new StreamReader(request.Body, Encoding.UTF8).ReadToEndAsync());
            return answer == 0 ? Results.Ok(new { missing }) : Results.StatusCode(answer);
        });
        workshop.MapPut("/api/teams/{id}/files/{name}", (string id, string name) => files.Enqueue($"{id}/{name}"));
        await workshop.StartAsync(Cancellation);
        string address = workshop.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();

        await PlayAsync();
        TeamSender sender = Get<TeamSender>();
        await Assert.ThrowsAsync<CampaignException>(() => sender.SendAsync(TeamId, Cancellation));
        Table.SetWorkshop(address);
        await sender.SendAsync(TeamId, Cancellation);
        Assert.Contains("La cloche muette", Assert.Single(received));
        Assert.NotNull(Table.Status.Teams.Single().SentAt);
        Journal.Note(Ada, "Suite", secret: false);
        Assert.Null(Table.Status.Teams.Single().SentAt);

        await Get<TeamMedias>().AddAsync(TeamId, null, "Cri.wav", new MemoryStream(Tone(1)), Cancellation);
        string sound = Path.GetFileName(Table.Status.Teams.Single().Medias.Single().Address);
        answer = 0;
        missing = [sound];
        await sender.SendAsync(TeamId, Cancellation);
        Assert.Equal($"{TeamId}/{sound}", Assert.Single(files));
        Journal.Note(Ada, "Fin", secret: false);
        answer = 409;
        await Assert.ThrowsAsync<CampaignException>(() => sender.SendAsync(TeamId, Cancellation));
        Assert.Null(Table.Status.Teams.Single().SentAt);
    }

    [Fact]
    public async Task Players_add_their_medias_and_only_touch_their_own()
    {
        await PlayAsync();
        Get<PeopleStore>().Join("Cléo");
        Person cleo = Get<PeopleStore>().All.Single(person => person.Name == "Cléo");
        string aude = Characters.Create(cleo, "Sœur Aude");
        using HttpClient phone = _application.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await phone.PostAsync($"/room/media?character={aude}&name=x.png", new ByteArrayContent(Picture()), Cancellation)).StatusCode);
        await phone.PostAsJsonAsync("/accounts/players", new { Name = "Bob" }, Cancellation);
        Assert.Equal(HttpStatusCode.BadRequest, (await phone.PostAsync($"/room/media?character={aude}&name=x.png", new ByteArrayContent(Picture()), Cancellation)).StatusCode);
        string gautier = Characters.Create(Bob, "Gautier");
        string team = TeamId;
        // Prepared at home, before the next game.
        Table.Close();

        Assert.Equal(HttpStatusCode.OK, (await phone.PostAsync($"/room/media?character={gautier}&name=mon_portrait.png", new ByteArrayContent(Picture()), Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await phone.PostAsync($"/room/media?character={gautier}&name=Cri.wav", new ByteArrayContent(Tone(12)), Cancellation)).StatusCode);
        using (HttpResponseMessage refused = await phone.PostAsync($"/room/media?character={gautier}&name=notes.txt", new StringContent("bonjour à tous"), Cancellation))
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.PostAsync($"/table/teams/{team}/media?name=x.png", new ByteArrayContent(Picture()), Cancellation)).StatusCode);

        OwnMedias mine = Assert.Single(Characters.SheetFor(Bob).Mine);
        Assert.Equal(("Gautier", "Première équipe"), (mine.Name, mine.Team));
        IReadOnlyList<ShownMedia> own = mine.Medias;
        Assert.Equal(("mon portrait", MediaKind.Image, true), (own[0].Name, own[0].Kind, own[0].Portrait));
        Assert.Equal(("Cri", MediaKind.Sound, 10f), (own[1].Name, own[1].Kind, own[1].Seconds));
        using (SKBitmap image = SKBitmap.Decode(await phone.GetByteArrayAsync(own[0].Address, Cancellation)))
            Assert.Equal((1600, 800), (image.Width, image.Height));

        TeamMedias medias = Get<TeamMedias>();
        Assert.Throws<CampaignException>(() => medias.Remove(team, own[0].Id, cleo));
        Assert.Throws<CampaignException>(() => medias.SetPortrait(team, own[1].Id, Bob));
        medias.Rename(team, own[1].Id, "  Montjoie ! ", Bob);
        Assert.Equal("Montjoie !", Characters.SheetFor(Bob).Mine.Single().Medias[1].Name);
        medias.Remove(team, own[0].Id, Bob);
        Assert.Equal(HttpStatusCode.NotFound, (await phone.GetAsync(own[0].Address, Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await phone.GetAsync($"/room/media/{team}/..%2F{team}.json", Cancellation)).StatusCode);
    }

    [Fact]
    public async Task A_player_waits_between_two_sounds_and_the_game_master_can_mute()
    {
        await PlayAsync();
        Get<PeopleStore>().Join("Cléo");
        Person cleo = Get<PeopleStore>().All.Single(person => person.Name == "Cléo");
        Characters.Create(Bob, "Gautier");
        Characters.Create(cleo, "Sœur Aude");
        TeamMedias medias = Get<TeamMedias>();
        await medias.AddAsync(TeamId, Characters.CharacterOf(Bob), "Cri.wav", new MemoryStream(Tone(1)), Cancellation);
        await medias.AddAsync(TeamId, null, "Tous.wav", new MemoryStream(Tone(2)), Cancellation);
        string cry = Characters.SheetFor(Bob).Sheet!.Medias.Single().Id;
        string shared = Characters.SheetFor(Bob).TeamMedias.Single().Id;
        Voices voices = Get<Voices>();
        AudioService audio = Get<AudioService>();

        Assert.Throws<CampaignException>(() => voices.Play(cleo, cry));
        voices.Play(Bob, cry);
        Assert.Equal(cry, audio.State.Voice);
        Assert.Throws<CampaignException>(() => voices.Play(cleo, shared));
        audio.StopVoice();
        Assert.InRange(Characters.SheetFor(Bob).Voices.Wait, 28, 30);
        Assert.Throws<CampaignException>(() => voices.Play(Bob, shared));
        voices.Play(cleo, shared);

        // The one who is heard is cut at once. The others go on.
        voices.Mute([Bob.Id], true);
        Assert.Equal(shared, audio.State.Voice);
        voices.Mute([cleo.Id], true);
        Assert.Null(audio.State.Voice);
        _clock.Forward(TimeSpan.FromSeconds(31));
        Assert.True(Characters.SheetFor(Bob).Voices.Muted);
        Assert.Throws<CampaignException>(() => voices.Play(Bob, cry));
        voices.Mute([Bob.Id], false);
        voices.Mute(null, true);
        Assert.Throws<CampaignException>(() => voices.Play(Bob, cry));
        voices.Play(TeamId, shared);
        voices.Play(TeamId, cry);
        Assert.Equal(cry, audio.State.Voice);

        // A new game starts with everyone able to speak.
        Table.Close();
        Table.Launch(Campaign, Session, null);
        Assert.Equal(new PlayerVoices(false, 0), Characters.SheetFor(cleo).Voices);
        voices.SetCooldown(0);
        voices.Play(Bob, cry);
        audio.StopVoice();
        voices.Play(Bob, cry);
    }

    [Fact]
    public async Task A_picture_goes_on_the_common_screen_until_the_next_scene_or_its_removal()
    {
        await PlayAsync();
        Characters.Create(Bob, "Gautier");
        await Get<TeamMedias>().AddAsync(TeamId, Characters.CharacterOf(Bob), "a.png", new MemoryStream(Picture()), Cancellation);
        ShownMedia picture = Characters.SheetFor(Bob).Sheet!.Medias.Single();
        await Get<TeamMedias>().AddAsync(TeamId, null, "b.png", new MemoryStream(Picture()), Cancellation);
        string other = Characters.State.TeamMedias.Single().Id;
        Room room = Get<Room>();
        Assert.Empty(room.State.Pictures);
        room.Screen = ScreenMode.Join;
        room.ShowPicture(picture.Id);
        Assert.Equal(ScreenMode.Scene, room.State.Screen);
        Assert.Equal(new ShownPicture(picture.Id, "Gautier", picture.Address, false), Assert.Single(room.State.Pictures));
        room.ShowPicture(other);
        room.FocusPicture(picture.Id);
        Assert.Equal([(picture.Id, true), (other, false)], room.State.Pictures.Select(card => (card.Id, card.Focused)));
        room.FocusPicture(other);
        Assert.Equal([false, true], room.State.Pictures.Select(card => card.Focused));
        room.HidePicture(other);
        Assert.Equal([(picture.Id, false)], room.State.Pictures.Select(card => (card.Id, card.Focused)));
        room.ShowPicture(other);
        Get<TeamMedias>().Remove(TeamId, picture.Id);
        Assert.Equal(other, Assert.Single(room.State.Pictures).Id);
        room.HidePicture(null);
        Assert.Empty(room.State.Pictures);
    }

    [Fact]
    public async Task The_timer_counts_down_with_a_pause_and_goes_away_with_the_game()
    {
        await PlayAsync();
        TableTools tools = Get<TableTools>();
        Room room = Get<Room>();
        tools.AddTime(60);
        Assert.Null(tools.Timer);
        tools.StartTimer(120, shown: false);
        Assert.Null(room.State.Timer);
        tools.ShowTimer(true);
        _clock.Forward(TimeSpan.FromSeconds(50));
        Assert.InRange(room.State.Timer!.Left, 60, 70);

        tools.PauseTimer(true);
        _clock.Forward(TimeSpan.FromMinutes(5));
        tools.PauseTimer(true);
        Assert.InRange(tools.Timer!.Left, 60, 70);
        tools.AddTime(60);
        tools.PauseTimer(false);
        Assert.InRange(tools.Timer!.Left, 120, 130);
        Assert.Equal(130, tools.Timer.Total, 1.0);

        _clock.Forward(TimeSpan.FromMinutes(10));
        Assert.True(tools.Timer.Left < 0);
        tools.AddTime(30);
        Assert.InRange(tools.Timer.Left, 20, 30);
        Table.Close();
        Assert.Null(tools.Timer);
    }

    [Fact]
    public async Task Counters_stay_with_the_team_and_the_players_only_see_those_shown()
    {
        Assert.Null(Get<TableTools>().Counters);
        await PlayAsync();
        TableTools tools = Get<TableTools>();
        Room room = Get<Room>();
        string teamId = TeamId;
        tools.AddCounter(" Alarme ");
        tools.AddCounter("Jours");
        Counter alarm = tools.Counters![0];
        Assert.Equal(("Alarme", 0, false), (alarm.Name, alarm.Value, alarm.Shown));
        Assert.Empty(room.State.Counters);
        tools.SetCounter(alarm.Id, 3);
        tools.ShowCounter(alarm.Id, true);
        Assert.Equal(new ShownCounter(alarm.Id, "Alarme", 3), Assert.Single(room.State.Counters));
        tools.SetCounter(alarm.Id, -1);
        Assert.Equal(0, tools.Counters[0].Value);
        Assert.Throws<CampaignException>(() => tools.AddCounter("  "));
        Assert.Throws<CampaignException>(() => tools.SetCounter("unknown", 1));

        Table.Close();
        Assert.Empty(room.State.Counters);
        Table.Launch(Campaign, Session, teamId);
        Assert.Equal(["Alarme", "Jours"], tools.Counters!.Select(counter => counter.Name));
        tools.RemoveCounter(alarm.Id);
        Assert.Equal("Jours", Assert.Single(tools.Counters!).Name);
    }

    [Fact]
    public async Task The_medias_travel_inside_the_file_of_the_team()
    {
        await PlayAsync();
        Characters.Create(Bob, "Gautier");
        await Get<TeamMedias>().AddAsync(TeamId, Characters.CharacterOf(Bob), "a.png", new MemoryStream(Picture()), Cancellation);
        using HttpClient ada = await GameMasterAsync(_application);
        byte[] file = await ada.GetByteArrayAsync($"/table/teams/{TeamId}/file", Cancellation);

        await using WebApplicationFactory<Program> other = Start(_elsewhere);
        using HttpClient zoe = await GameMasterAsync(other, "Zoé");
        string text = Encoding.UTF8.GetString(file);
        string name = Path.GetFileName(Characters.SheetFor(Bob).Sheet!.Medias.Single().Address);
        foreach (string broken in new[] { text.Replace(name, "../../reglages.webp"), text.Replace(name, $"{new string('0', 32)}.webp") })
            Assert.Equal(HttpStatusCode.BadRequest, (await zoe.PostAsync("/table/teams", new StringContent(broken), Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await zoe.PostAsync("/table/teams", new ByteArrayContent(file), Cancellation)).StatusCode);
        ShownMedia media = other.Services.GetRequiredService<TableService>().Status.Teams.Single().Characters.Single().Medias.Single();
        Assert.Equal(await ada.GetByteArrayAsync(media.Address, Cancellation), await zoe.GetByteArrayAsync(media.Address, Cancellation));
        // The file of every day stays light.
        other.Services.GetRequiredService<TeamStore>().SaveNow();
        Assert.DoesNotContain("\"files\"", await File.ReadAllTextAsync(Path.Combine(_elsewhere.Path, "equipes", $"{TeamId}.json"), Cancellation));
        other.Services.GetRequiredService<TableService>().DeleteTeam(TeamId);
        Assert.Empty(Directory.GetDirectories(Path.Combine(_elsewhere.Path, "equipes")));
    }

    private static byte[] Picture()
    {
        using SKBitmap bitmap = new(2000, 1000);
        bitmap.Erase(SKColors.Teal);
        using SKData data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>A WAV file of one channel, 8 bits, 8 kHz.</summary>
    private static byte[] Tone(int seconds)
    {
        using MemoryStream file = new();
        using BinaryWriter writer = new(file);
        int length = seconds * 8000;
        writer.Write("RIFF"u8);
        writer.Write(36 + length);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(8000);
        writer.Write(8000);
        writer.Write((short)1);
        writer.Write((short)8);
        writer.Write("data"u8);
        writer.Write(length);
        for (int i = 0; i < length; i++)
            writer.Write((byte)(128 + 40 * Math.Sin(i * 0.3)));
        return file.ToArray();
    }

    private T Get<T>() where T : notnull => _application.Services.GetRequiredService<T>();

    private WebApplicationFactory<Program> Start(TemporaryFolder data) => new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
        .UseSetting("donnees", data.Path)
        .ConfigureServices(services => services.AddSingleton<TimeProvider>(_clock)));

    private async Task PlayAsync()
    {
        Get<PeopleStore>().BecomeGameMaster("Ada");
        Get<PeopleStore>().Join("Bob");
        await InstallAsync(_application);
        Table.Launch(Campaign, Session, null);
    }

    private static async Task<HttpClient> GameMasterAsync(WebApplicationFactory<Program> application, string name = "Ada")
    {
        HttpClient client = application.CreateClient();
        PeopleStore people = application.Services.GetRequiredService<PeopleStore>();
        using HttpResponseMessage response = people.NeedsGameMaster
            ? await client.PostAsJsonAsync("/accounts/game-master", new { Name = name }, Cancellation)
            : await client.PostAsJsonAsync("/accounts/game-master/devices", new { people.Invite().Code }, Cancellation);
        response.EnsureSuccessStatusCode();
        return client;
    }

    private static async Task InstallAsync(WebApplicationFactory<Program> application)
    {
        string system = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Packs", "ars-magica.json"), Cancellation);
        using MemoryStream file = new();
        await using (ZipArchive archive = new(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            await using StreamWriter writer = new(archive.CreateEntry("campagne.json").Open());
            await writer.WriteAsync($$"""
                {"format":1,"exportedAt":"2026-12-31T19:00:00Z","lore":[],"ambiances":[],"scenes":[],"medias":[],
                 "sessions":[{"id":"{{Session}}","name":"Première soirée","position":1}],
                 "campaign":{"id":"{{Campaign}}","name":"La cloche muette","game":"ars-magica"},"system":{{system}}}
                """);
        }
        file.Position = 0;
        await application.Services.GetRequiredService<TableService>().InstallAsync(file, Cancellation);
    }

    private sealed class Clock : TimeProvider
    {
        private TimeSpan _ahead;

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _ahead;

        public void Forward(TimeSpan time) => _ahead += time;
    }
}
