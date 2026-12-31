using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Settings;
using Microsoft.AspNetCore.SignalR;

namespace GameMaster.Server.Ambiance.Remote;

/// <summary>Messages sent to the remote controls.</summary>
public interface IRemoteClient
{
    Task State(AppState state);
    Task Library(IReadOnlyList<LibrarySound> sounds);
}

public sealed record LibrarySound(string Id, string Name, string? Group, SoundCategory Category, float Volume);

/// <summary>Commands received from the remote controls.</summary>
public sealed class RemoteHub(AudioService audio, SoundLibrary library, StateBroadcaster broadcaster, ILogger<RemoteHub> logger)
    : Hub<IRemoteClient>
{
    public override async Task OnConnectedAsync()
    {
        await Clients.Caller.Library(broadcaster.CurrentLibrary());
        await Clients.Caller.State(audio.State);
    }

    public Task PlayMusic(string soundId) => TellErrors(() => audio.PlayMusicAsync(soundId));
    public Task PlayEffect(string soundId) => TellErrors(() => audio.PlayEffectAsync(soundId));
    public Task SetAmbience(string soundId, bool playing) => TellErrors(() => audio.SetAmbienceAsync(soundId, playing));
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

    /// <summary>SignalR hides exceptions from clients, except this type.</summary>
    private async Task TellErrors(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            logger.LogWarning("Lecture impossible : {Reason}", exception.Message);
            throw new HubException(exception is KeyNotFoundException or FileNotFoundException
                ? exception.Message
                : "Ce fichier est illisible ou son format n'est pas reconnu.");
        }
    }
}
