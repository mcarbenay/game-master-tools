using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Scenes;
using GameMaster.Server.Ambiance.Settings;
using Microsoft.AspNetCore.SignalR;

namespace GameMaster.Server.Ambiance.Remote;

/// <summary>Messages sent to the remote controls.</summary>
public interface IRemoteClient
{
    Task State(AppState state);
    Task Library(IReadOnlyList<LibrarySound> sounds);
    Task Scenes(IReadOnlyList<Scene> scenes);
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
    StateBroadcaster broadcaster,
    ILogger<RemoteHub> logger) : Hub<IRemoteClient>
{
    public override async Task OnConnectedAsync()
    {
        await Clients.Caller.Library(broadcaster.CurrentLibrary());
        await Clients.Caller.Scenes(scenes.All);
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
            throw new HubException(exception is KeyNotFoundException or FileNotFoundException or ArgumentException
                ? exception.Message
                : "Ce fichier est illisible ou son format n'est pas reconnu.");
        }
    }
}
