using System.Threading.Channels;
using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Scenes;
using GameMaster.Server.Ambiance.Settings;
using Microsoft.AspNetCore.SignalR;

namespace GameMaster.Server.Ambiance.Remote;

/// <summary>Keeps every remote control up to date, grouping bursts of changes together.</summary>
public sealed class StateBroadcaster(
    AudioService audio,
    SoundLibrary library,
    SceneStore scenes,
    SettingsStore settings,
    IHubContext<RemoteHub, IRemoteClient> hub) : BackgroundService
{
    private static readonly TimeSpan MinimumInterval = TimeSpan.FromMilliseconds(50);

    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private int _libraryChanged;
    private int _scenesChanged;

    public IReadOnlyList<LibrarySound> CurrentLibrary() =>
        [.. library.All.Select(s =>
        {
            SoundPreferences preferences = settings.ReadSound(s.Id);
            return new LibrarySound(
                s.Id, s.Name, s.Group, s.Category, preferences.Volume ?? 1f, preferences.Favorite, s.Variants.Count);
        })];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        audio.Changed += OnAudioChanged;
        library.Changed += SendLibrary;
        scenes.Changed += SendScenes;
        try
        {
            await foreach (bool _ in _wake.Reader.ReadAllAsync(stoppingToken))
            {
                if (Interlocked.Exchange(ref _libraryChanged, 0) != 0)
                    await hub.Clients.All.Library(CurrentLibrary());
                if (Interlocked.Exchange(ref _scenesChanged, 0) != 0)
                    await hub.Clients.All.Scenes(scenes.All);
                await hub.Clients.All.State(audio.State);
                await Task.Delay(MinimumInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
        finally
        {
            audio.Changed -= OnAudioChanged;
            library.Changed -= SendLibrary;
            scenes.Changed -= SendScenes;
        }
    }

    private void OnAudioChanged() => _wake.Writer.TryWrite(true);

    public void SendLibrary()
    {
        Interlocked.Exchange(ref _libraryChanged, 1);
        _wake.Writer.TryWrite(true);
    }

    private void SendScenes()
    {
        Interlocked.Exchange(ref _scenesChanged, 1);
        _wake.Writer.TryWrite(true);
    }
}
