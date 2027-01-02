using System.Threading.Channels;
using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Lights;
using GameMaster.Server.Ambiance.Scenes;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Characters;
using GameMaster.Server.Extras;
using GameMaster.Server.Locks;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using Microsoft.AspNetCore.SignalR;

namespace GameMaster.Server.Ambiance.Remote;

/// <summary>Keeps every remote control up to date, grouping bursts of changes together.</summary>
public sealed class StateBroadcaster(
    AudioService audio,
    LightService lights,
    SoundLibrary library,
    SceneStore scenes,
    SettingsStore settings,
    TableService table,
    MapTable maps,
    CharacterTable characters,
    TableTools tools,
    ExtraLibrary extras,
    PeopleStore people,
    TableLocks locks,
    GameMasterConnections connections,
    IHubContext<RemoteHub, IRemoteClient> hub) : BackgroundService
{
    private static readonly TimeSpan MinimumInterval = TimeSpan.FromMilliseconds(50);

    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private int _libraryChanged;
    private int _scenesChanged;
    private int _tableChanged;
    private int _mapsChanged;
    private int _charactersChanged;
    private int _peopleChanged;
    private int _toolsChanged;
    private int _lightsChanged;
    private int _extrasChanged;
    private int _locksChanged;

    public IReadOnlyList<LibrarySound> CurrentLibrary() =>
        [.. library.All.Select(s =>
        {
            SoundPreferences preferences = settings.ReadSound(s.Id);
            return new LibrarySound(
                s.Id, s.Name, s.Group, s.Category, preferences.Volume ?? 1f, preferences.Favorite, s.Variants.Count);
        })];

    /// <summary>Each device has its own list, with or without the private games.</summary>
    public ExtrasState ExtrasFor(HttpContext? device) => locks.IsPrivateOpen(device) ? extras.State : extras.State.WithoutPrivate();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        audio.Changed += OnAudioChanged;
        library.Changed += SendLibrary;
        scenes.Changed += SendScenes;
        table.Changed += SendTable;
        maps.Changed += SendMaps;
        characters.Changed += SendCharacters;
        people.Changed += OnPeopleChanged;
        tools.Changed += SendTools;
        lights.Changed += SendLights;
        extras.Changed += SendExtras;
        locks.Changed += OnLocksChanged;
        try
        {
            await foreach (bool _ in _wake.Reader.ReadAllAsync(stoppingToken))
            {
                if (Interlocked.Exchange(ref _libraryChanged, 0) != 0)
                    await hub.Clients.All.Library(CurrentLibrary());
                if (Interlocked.Exchange(ref _scenesChanged, 0) != 0)
                    await hub.Clients.All.Scenes(scenes.All);
                if (Interlocked.Exchange(ref _tableChanged, 0) != 0)
                    await hub.Clients.All.Table(table.Status);
                if (Interlocked.Exchange(ref _mapsChanged, 0) != 0)
                    await hub.Clients.All.Maps(maps.State);
                if (Interlocked.Exchange(ref _charactersChanged, 0) != 0)
                    await hub.Clients.All.Characters(characters.State);
                if (Interlocked.Exchange(ref _peopleChanged, 0) != 0)
                    await hub.Clients.All.People(people.All);
                if (Interlocked.Exchange(ref _toolsChanged, 0) != 0)
                    await hub.Clients.All.Tools(tools.State);
                if (Interlocked.Exchange(ref _lightsChanged, 0) != 0)
                    await hub.Clients.All.Lights(lights.State);
                if (Interlocked.Exchange(ref _extrasChanged, 0) != 0)
                {
                    foreach (HubCallerContext device in connections.All)
                        await hub.Clients.Client(device.ConnectionId).Extras(ExtrasFor(device.GetHttpContext()));
                }
                if (Interlocked.Exchange(ref _locksChanged, 0) != 0)
                {
                    foreach (HubCallerContext device in connections.All)
                        await hub.Clients.Client(device.ConnectionId).Locks(locks.StateFor(device.GetHttpContext()));
                }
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
            table.Changed -= SendTable;
            maps.Changed -= SendMaps;
            characters.Changed -= SendCharacters;
            people.Changed -= OnPeopleChanged;
            tools.Changed -= SendTools;
            lights.Changed -= SendLights;
            extras.Changed -= SendExtras;
            locks.Changed -= OnLocksChanged;
        }
    }

    private void OnAudioChanged() => _wake.Writer.TryWrite(true);

    public void SendLibrary()
    {
        Interlocked.Exchange(ref _libraryChanged, 1);
        _wake.Writer.TryWrite(true);
    }

    private void OnPeopleChanged()
    {
        connections.CloseOthers();
        Interlocked.Exchange(ref _peopleChanged, 1);
        SendMaps(); // The players have their tokens and their sheets.
        SendCharacters();
    }

    private void OnLocksChanged()
    {
        if (locks.Closed)
        {
            audio.Silence();
            connections.CloseAll();
        }
        Interlocked.Exchange(ref _locksChanged, 1);
        SendExtras();
    }

    private void SendTable()
    {
        Interlocked.Exchange(ref _tableChanged, 1);
        SendMaps();
    }

    private void SendCharacters()
    {
        Interlocked.Exchange(ref _charactersChanged, 1);
        _wake.Writer.TryWrite(true);
    }

    private void SendTools()
    {
        Interlocked.Exchange(ref _toolsChanged, 1);
        _wake.Writer.TryWrite(true);
    }

    private void SendLights()
    {
        Interlocked.Exchange(ref _lightsChanged, 1);
        _wake.Writer.TryWrite(true);
    }

    private void SendExtras()
    {
        Interlocked.Exchange(ref _extrasChanged, 1);
        _wake.Writer.TryWrite(true);
    }

    private void SendMaps()
    {
        Interlocked.Exchange(ref _mapsChanged, 1);
        _wake.Writer.TryWrite(true);
    }

    private void SendScenes()
    {
        Interlocked.Exchange(ref _scenesChanged, 1);
        _wake.Writer.TryWrite(true);
    }
}
