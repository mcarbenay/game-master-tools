using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Scenes;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Characters;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using Microsoft.AspNetCore.SignalR;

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
    SoundLibrary library,
    SceneStore scenes,
    SettingsStore settings,
    TableService table,
    MapTable maps,
    CharacterTable characters,
    PeopleStore people,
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
        await Clients.Caller.State(audio.State);
    }

    public Task PlayMusic(string soundId) => TellErrors(() => audio.PlayMusicAsync(soundId));
    public Task PlayEffect(string soundId) => TellErrors(() => audio.PlayEffectAsync(soundId));
    public Task SetAmbience(string soundId, bool playing) => TellErrors(() => audio.SetAmbienceAsync(soundId, playing));

    public Task ActivateScene(string sceneId) => TellErrors(() =>
    {
        Task activation = audio.ActivateSceneAsync(scenes.Require(sceneId));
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

    public void SelectOutput(string? name) => audio.SelectOutput(name);
    public void SetCategory(string soundId, SoundCategory category) => library.SetCategory(soundId, category);
    public void Rescan() => library.Rescan();

    public void SetFavorite(string soundId, bool favorite)
    {
        settings.UpdateSound(soundId, p => p.Favorite = favorite);
        broadcaster.SendLibrary();
    }

    public Task Launch(string? campaignId, string? sessionId) => TellErrors(() => Do(() => table.Launch(campaignId, sessionId)));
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
    public Task MoveToken(string mapId, string tokenId, double x, double y) => TellErrors(() => Do(() => maps.MoveToken(mapId, tokenId, x, y)));
    public Task RenameCharacter(string personId, string name) => TellErrors(() => Do(() => characters.Rename(personId, name)));
    public Task SetTrait(string personId, string traitId, int value) => TellErrors(() => Do(() => characters.SetTrait(personId, traitId, value)));
    public Task SetGauge(string personId, string gaugeId, GaugeState state) => TellErrors(() => Do(() => characters.SetGauge(personId, gaugeId, state)));
    public Task AskRoll(string[] personIds, string rollId, int difficulty) => TellErrors(() => Do(() => characters.Ask(personIds, rollId, difficulty)));
    public void CancelAsk(string personId) => characters.CancelAsk(personId);
    public Task RollInSecret(string diceId, int score) => TellErrors(() => Do(() => characters.RollInSecret(diceId, score)));
    public Task HandOver(string personId) => TellErrors(() => Do(() => people.HandOver(personId)));
    public Task RemovePerson(string personId) => TellErrors(() => Do(() => people.Remove(personId)));

    /// <summary>The address to show as a QR code, to add a device to the game master.</summary>
    public string InviteDevice() => $"{room.JoinAddress}?invite={people.Invite().Code}";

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
