using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Lights;
using GameMaster.Server.Ambiance.Scenes;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Belote;
using GameMaster.Server.Characters;
using GameMaster.Server.Extras;
using GameMaster.Server.Horses;
using GameMaster.Server.Locks;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Poker;
using GameMaster.Server.Table;
using GameMaster.Server.Tarot;
using GameMaster.Server.Teams;
using GameMaster.Server.Yams;
using Microsoft.AspNetCore.SignalR;
using Viginti.Rules;

namespace GameMaster.Server.Ambiance.Remote;

/// <summary>Messages sent to the remote controls.</summary>
public interface IRemoteClient
{
    Task State(AppState state);
    Task Library(IReadOnlyList<LibrarySound> sounds);
    Task Scenes(IReadOnlyList<Scene> scenes);
    Task Table(TableStatus table);
    Task Maps(MapsState maps);
    Task Characters(CharactersState characters);
    Task People(IReadOnlyList<Person> people);
    Task Tools(ToolsState tools);
    Task Lights(LightsState lights);
    Task Extras(ExtrasState extras);
    Task Locks(LocksState locks);
}

public sealed record LibrarySound(
    string Id,
    string Name,
    string? Group,
    SoundCategory Category,
    float Volume,
    bool Favorite,
    int Variants);

/// <summary>Commands received from the remote controls.</summary>
public sealed class RemoteHub(
    AudioService audio,
    LightService lights,
    SoundLibrary library,
    SceneStore scenes,
    SettingsStore settings,
    TableService table,
    MapTable maps,
    CharacterTable characters,
    TeamStore teams,
    TeamSender sender,
    TeamMedias medias,
    Voices voices,
    Journal journal,
    PeopleStore people,
    TableTools tools,
    YamsTable yams,
    PokerTable poker,
    BeloteTable belote,
    TarotTable tarot,
    HorseTable horses,
    ExtraTable extra,
    ExtraLibrary extras,
    TableLocks locks,
    Room room,
    GameMasterConnections connections,
    StateBroadcaster broadcaster,
    ILogger<RemoteHub> logger) : Hub<IRemoteClient>
{
    public const string Path = "/ambiance/live";

    public override async Task OnConnectedAsync()
    {
        connections.Add(Context);
        await Clients.Caller.People(people.All);
        await Clients.Caller.Library(broadcaster.CurrentLibrary());
        await Clients.Caller.Scenes(scenes.All);
        await Clients.Caller.Table(table.Status);
        await Clients.Caller.Maps(maps.State);
        await Clients.Caller.Characters(characters.State);
        await Clients.Caller.Tools(tools.State);
        await Clients.Caller.Lights(lights.State);
        await Clients.Caller.Extras(broadcaster.ExtrasFor(Http));
        await Clients.Caller.Locks(locks.StateFor(Http));
        await Clients.Caller.State(audio.State);
    }

    public Task PlayMusic(string soundId) => TellErrors(() => audio.PlayMusicAsync(soundId));
    public Task PlayEffect(string soundId) => TellErrors(() => audio.PlayEffectAsync(soundId));
    public Task SetAmbience(string soundId, bool playing) => TellErrors(() => audio.SetAmbienceAsync(soundId, playing));

    public Task ActivateScene(string sceneId) => TellErrors(() =>
    {
        Scene scene = scenes.Require(sceneId);
        lights.Show(scene.Light);
        Task activation = audio.ActivateSceneAsync(scene);
        broadcaster.SendLibrary(); // The scene has set the volume of its sounds.
        return activation;
    });

    public Task<string> SaveScene(Scene scene) => TellErrors(() => Task.FromResult(scenes.Save(scene).Id));
    public void DeleteScene(string sceneId) => scenes.Delete(sceneId);
    public void PauseMusic(bool paused) => audio.PauseMusic(paused);
    public void StopMusic() => audio.StopMusic();
    public void SetLoopMusic(bool loop) => audio.SetLoopMusic(loop);
    public void Silence() => audio.Silence();
    public void SetVolume(VolumeControl control, float volume) => audio.SetVolume(control, volume);
    
    public void SetSoundVolume(string soundId, float volume)
    {
        audio.SetSoundVolume(soundId, volume);
        broadcaster.SendLibrary();
    }

    public void SwitchLights(bool on) => lights.Switch(on);
    public void SetLightBrightness(float brightness) => lights.SetBrightness(brightness);
    public Task<IReadOnlyList<FoundLamp>> FindLamps() => TellErrors(() => lights.SearchAsync(Context.ConnectionAborted));
    public Task AddLamp(string address) => TellErrors(() => lights.AddAsync(address, Context.ConnectionAborted));
    public Task RemoveLamp(string lampId) => TellErrors(() => lights.RemoveAsync(lampId));
    public Task SetLampUses(string lampId, LampUse[] uses) => TellErrors(() => lights.SetUsesAsync(lampId, uses));
    public Task TryLamp(string lampId, int? segment) => TellErrors(() => lights.BlinkAsync(lampId, segment));

    public void SelectOutput(string? name) => audio.SelectOutput(name);
    public void SetCategory(string soundId, SoundCategory category) => library.SetCategory(soundId, category);
    public void Rescan() => library.Rescan();

    public void SetFavorite(string soundId, bool favorite)
    {
        settings.UpdateSound(soundId, p => p.Favorite = favorite);
        broadcaster.SendLibrary();
    }

    public Task Launch(string? campaignId, string? sessionId, string? teamId) =>
        TellErrors(() => Do(() => table.Launch(campaignId, sessionId, teamId)));

    public Task StartYams(string[] personIds) => TellErrors(() => Do(() => yams.Start(personIds)));

    public Task StartPoker(string[] personIds, int stack, int doubleEvery) => TellErrors(() => Do(() => poker.Start(personIds, stack, doubleEvery)));

    public Task StartBelote(string[] personIds, bool announces, int target) => TellErrors(() => Do(() => belote.Start(personIds, announces, target)));

    public Task StartTarot(string[] personIds, int rounds) => TellErrors(() => Do(() => tarot.Start(personIds, rounds)));

    public Task StartHorses(string[] personIds, int count, bool quick) => TellErrors(() => Do(() => horses.Start(personIds, count, quick)));

    public Task StartExtra(string[] personIds, string packageId, string gameId, Dictionary<string, string> options) =>
        TellErrors(() =>
        {
            // The same answer as for a game that is not there.
            if (extras.Require(packageId, gameId).Private && !locks.IsPrivateOpen(Http))
                throw ExtraLibrary.Unknown();
            return extra.StartAsync(personIds, packageId, gameId, options);
        });

    public Task RemoveExtras(string packageId) => TellErrors(() => Do(() => extras.Remove(packageId)));
    public Task SetExtrasAddress(string address) => TellErrors(() => extras.SetAddressAsync(address));

    public Task<string> CreateTeam(string name, string game) => TellErrors(() => Task.FromResult(teams.Create(name, game)));
    public Task RenameTeam(string teamId, string name) => TellErrors(() => Do(() => teams.Rename(teamId, name)));
    public Task DeleteTeam(string teamId) => TellErrors(() => Do(() => table.DeleteTeam(teamId)));
    public Task SendTeam(string teamId) => TellErrors(() => sender.SendAsync(teamId, Context.ConnectionAborted));
    public Task<string> AddCharacter(string teamId, string name, string role, string? group, string[] personIds) =>
        TellErrors(() => Task.FromResult(teams.AddCharacter(teamId, name, personIds, role, group)));

    public Task SetRole(string characterId, string role) => TellErrors(() => Do(() => teams.SetRole(characterId, role)));
    public Task SetGroup(string characterId, string? group) => TellErrors(() => Do(() => teams.SetGroup(characterId, group)));
    public Task SetEveryone(string characterId, bool everyone) => TellErrors(() => Do(() => teams.SetEveryone(characterId, everyone)));
    public Task AddPlayer(string teamId, string personId) => TellErrors(() => Do(() => teams.AddPlayer(teamId, personId)));
    public Task RemovePlayer(string teamId, string personId) => TellErrors(() => Do(() => teams.RemovePlayer(teamId, personId)));
    public Task SetPlaying(string teamId, string personId, string characterId) => TellErrors(() => Do(() => characters.SetPlaying(teamId, personId, characterId)));
    public Task SetInPlay(string characterId, bool inPlay) => TellErrors(() => Do(() => characters.SetInPlay(characterId, inPlay)));
    public Task SetPlayers(string characterId, string[] personIds) => TellErrors(() => Do(() => teams.SetPlayers(characterId, personIds)));
    public Task RemoveCharacter(string characterId) => TellErrors(() => Do(() => teams.RemoveCharacter(characterId)));
    public Task RenameMedia(string teamId, string mediaId, string name) => TellErrors(() => Do(() => medias.Rename(teamId, mediaId, name)));
    public Task RemoveMedia(string teamId, string mediaId) => TellErrors(() => Do(() => medias.Remove(teamId, mediaId)));
    public Task SetPortrait(string teamId, string mediaId) => TellErrors(() => Do(() => medias.SetPortrait(teamId, mediaId)));
    public Task SetPawn(string teamId, string mediaId, bool chosen) => TellErrors(() => Do(() => medias.SetPawn(teamId, mediaId, chosen)));
    public Task ShowPicture(string mediaId) => TellErrors(() => Do(() => room.ShowPicture(mediaId)));
    public Task ShowEntryPicture(string entryId, string mediaId) => TellErrors(() => Do(() => room.ShowPicture(mediaId, entryId)));
    public void FocusPicture(string? mediaId) => room.FocusPicture(mediaId);
    public void HidePicture(string? mediaId) => room.HidePicture(mediaId);
    public void StartTimer(int seconds, bool shown) => tools.StartTimer(seconds, shown);
    public void PauseTimer(bool paused) => tools.PauseTimer(paused);
    public void AddTime(int seconds) => tools.AddTime(seconds);
    public void ShowTimer(bool shown) => tools.ShowTimer(shown);
    public void StopTimer() => tools.StopTimer();
    public Task AddCounter(string name) => TellErrors(() => Do(() => tools.AddCounter(name)));
    public Task SetCounter(string id, int value) => TellErrors(() => Do(() => tools.SetCounter(id, value)));
    public Task ShowCounter(string id, bool shown) => TellErrors(() => Do(() => tools.ShowCounter(id, shown)));
    public Task RemoveCounter(string id) => TellErrors(() => Do(() => tools.RemoveCounter(id)));
    public Task PlayTeamSound(string teamId, string mediaId) => TellErrors(() => Do(() => voices.Play(teamId, mediaId)));
    public void StopTeamSound() => audio.StopVoice();

    /// <param name="personIds">Null for every player.</param>
    public void MuteSounds(string[]? personIds, bool muted) => voices.Mute(personIds, muted);

    public void SetSoundCooldown(int seconds) => voices.SetCooldown(seconds);
    public Task WriteNote(string text, bool secret) => TellErrors(() => Do(() => journal.Note(Me, text, secret)));
    public Task ChangeNote(string lineId, string text) => TellErrors(() => Do(() => journal.ChangeNote(Me, lineId, text)));
    public Task RemoveNote(string lineId) => TellErrors(() => Do(() => journal.RemoveNote(Me, lineId)));

    public void CloseGame() => table.Close();
    public Task DeleteCampaign(string campaignId) => TellErrors(() => Do(() => table.Delete(campaignId)));
    public Task SetWorkshop(string address) => TellErrors(() => Do(() => table.SetWorkshop(address)));

    public Task SetLanguage(string language)
    {
        Texts.Language = language;
        settings.Update(s => s.Language = Texts.Language);
        return room.SendAsync();
    }

    public void SetScreen(ScreenMode mode) => room.Screen = mode;
    public Task OpenMap(string mapId) => TellErrors(() => Do(() => maps.Open(mapId)));
    public Task ShowRoom(string mapId, string roomId, bool visible) => TellErrors(() => Do(() => maps.ShowRoom(mapId, roomId, visible)));

    /// <param name="anyway">Even where an item leaves no room.</param>
    public Task MoveToken(string mapId, string tokenId, double x, double y, bool anyway) =>
        TellErrors(() => Do(() => maps.MoveToken(mapId, tokenId, x, y, anyway)));

    public Task HideOnMap(string mapId, string id, bool hidden) => TellErrors(() => Do(() => maps.Hide(mapId, id, hidden)));
    public Task LayItem(string mapId, string itemId, double x, double y) => TellErrors(() => Do(() => maps.LayItem(mapId, itemId, x, y)));
    public Task MoveItem(string mapId, string id, double x, double y) => TellErrors(() => Do(() => maps.MoveItem(mapId, id, x, y)));
    public Task TurnItem(string mapId, string id) => TellErrors(() => Do(() => maps.TurnItem(mapId, id)));
    public Task RemoveItem(string mapId, string id) => TellErrors(() => Do(() => maps.RemoveItem(mapId, id)));
    public Task SetState(string mapId, string tokenId, string stateId, bool on) => TellErrors(() => Do(() => maps.SetState(mapId, tokenId, stateId, on)));
    public Task AddState(string mapId, string tokenId, string name, bool good) => TellErrors(() => Do(() => maps.AddState(mapId, tokenId, name, good)));
    public Task RemoveState(string stateId) => TellErrors(() => Do(() => maps.RemoveState(stateId)));
    public Task SetCharacterState(string characterId, string stateId, bool on) => TellErrors(() => Do(() => maps.SetCharacterState(characterId, stateId, on)));
    public Task AddCharacterState(string characterId, string name, bool good) => TellErrors(() => Do(() => maps.AddCharacterState(characterId, name, good)));
    public Task CountState(string characterId, string stateId, int? count) => TellErrors(() => Do(() => maps.CountState(characterId, stateId, count)));
    public Task StartFight(string mapId, string[] tokenIds) => TellErrors(() => Do(() => maps.StartFight(mapId, tokenIds)));
    public Task AddFighter(string mapId, string tokenId) => TellErrors(() => Do(() => maps.AddFighter(mapId, tokenId)));
    public Task RemoveFighter(string mapId, string tokenId) => TellErrors(() => Do(() => maps.RemoveFighter(mapId, tokenId)));
    public Task SetInitiative(string mapId, string tokenId, int? value) => TellErrors(() => Do(() => maps.SetInitiative(mapId, tokenId, value)));
    public Task SetInitiativeBonus(string mapId, string tokenId, int bonus) => TellErrors(() => Do(() => maps.SetInitiativeBonus(mapId, tokenId, bonus)));
    public Task AskInitiative(string mapId) => TellErrors(() => Do(() => maps.AskInitiative(mapId)));
    public Task RollInitiative(string mapId) => TellErrors(() => Do(() => maps.RollInitiative(mapId)));
    public Task NextTurn(string mapId) => TellErrors(() => Do(() => maps.NextTurn(mapId)));
    public Task PreviousTurn(string mapId) => TellErrors(() => Do(() => maps.PreviousTurn(mapId)));
    public Task EndFight(string mapId) => TellErrors(() => Do(() => maps.EndFight(mapId)));

    /// <param name="rounds">Null for as long as the game master wants.</param>
    public Task LimitState(string mapId, string tokenId, string stateId, int? rounds) => TellErrors(() => Do(() => maps.LimitState(mapId, tokenId, stateId, rounds)));

    /// <param name="points">x, y, x, y… from 0 to 1 across the map.</param>
    /// <param name="thickness">In cells, or 0 to fill what the points surround.</param>
    public Task PaintMap(string mapId, double[] points, double thickness, bool visible) =>
        TellErrors(() => Do(() => maps.Paint(mapId, points, thickness, visible)));

    public Task PaintWholeMap(string mapId, bool visible) => TellErrors(() => Do(() => maps.PaintAll(mapId, visible)));
    public Task UndoPaint(string mapId) => TellErrors(() => Do(() => maps.UndoPaint(mapId)));
    public Task FrameMap(string mapId, MapArea? area) => TellErrors(() => Do(() => maps.Frame(mapId, area)));

    /// <summary>Many times a second while a finger moves: it goes to the screens alone, and is not kept.</summary>
    public Task MarkMap(string mapId, MapMarks marks) => room.MarkAsync(mapId, marks);
    public Task RenameCharacter(string characterId, string name) => TellErrors(() => Do(() => teams.RenameCharacter(characterId, name)));
    public Task SetTrait(string characterId, string traitId, int value) => TellErrors(() => Do(() => characters.SetTrait(characterId, traitId, value)));
    public Task SetGauge(string characterId, string gaugeId, GaugeState state) => TellErrors(() => Do(() => characters.SetGauge(characterId, gaugeId, state)));
    public Task SetKind(string characterId, string kindId) => TellErrors(() => Do(() => characters.SetKind(characterId, kindId)));
    public Task TakeDamage(string characterId, string damageId, int value) => TellErrors(() => Do(() => characters.TakeDamage(characterId, damageId, value)));
    public Task ChangeTeamGauge(string gaugeId, int change) => TellErrors(() => Do(() => characters.ChangeTeamGauge(gaugeId, change)));
    public Task SetEntry(string characterId, string listId, SheetEntry entry) => TellErrors(() => Do(() => characters.SetEntry(characterId, listId, entry)));
    public Task RemoveEntry(string characterId, string listId, string entryId) => TellErrors(() => Do(() => characters.RemoveEntry(characterId, listId, entryId)));
    public Task AskRoll(string[] characterIds, string rollId, int difficulty, bool hidden) =>
        TellErrors(() => Do(() => characters.Ask(characterIds, rollId, difficulty, hidden)));
    public void CancelAsk(string characterId) => characters.CancelAsk(characterId);
    public Prepared PrepareInSecret(string diceId, int score, Chosen chosen) => characters.PrepareInSecret(diceId, score, chosen);
    public Task RollInSecret(string diceId, int score, Chosen chosen) =>
        TellErrors(() => Do(() => characters.RollInSecret(diceId, score, chosen)));
    public Task HandOver(string personId) => TellErrors(() => Do(() => people.HandOver(personId)));
    public Task RemovePerson(string personId) => TellErrors(() => Do(() => people.Remove(personId)));

    /// <summary>The address to show as a QR code, to add a device to the game master.</summary>
    public string InviteDevice() => $"{room.JoinAddress}?invite={people.Invite().Code}";

    public Task LockTable() => TellErrors(() => Do(locks.Close));
    public Task SetTableCode(string current, string next) => TellErrors(() => Do(() => locks.SetTableCode(current, next)));
    public Task SetPrivateCode(string current, string next) => TellErrors(() => Do(() => locks.SetPrivateCode(Http, current, next)));
    public Task OpenPrivate(string code) => TellErrors(() => Do(() => locks.OpenPrivate(Http, code)));
    public void ClosePrivate() => locks.ClosePrivate(Http);

    private HttpContext Http => Context.GetHttpContext()!;

    private Person Me => Http.Person() ?? throw new PeopleException(Texts.Say($"Cette personne n'est plus sur la table."));

    private static Task Do(Action action)
    {
        action();
        return Task.CompletedTask;
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Context);
        return Task.CompletedTask;
    }

    /// <summary>SignalR hides exceptions from clients, except this type.</summary>
    private Task TellErrors(Func<Task> action) => TellErrors(async () =>
    {
        await action();
        return true;
    });

    private async Task<T> TellErrors<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (Exception exception)
        {
            logger.LogWarning("Commande refusée : {Reason}", exception.Message);
            throw new HubException(exception is KeyNotFoundException or FileNotFoundException or ArgumentException or CampaignException or PeopleException
                ? exception.Message
                : Texts.Say($"Ce fichier est illisible ou son format n'est pas reconnu."));
        }
    }
}
