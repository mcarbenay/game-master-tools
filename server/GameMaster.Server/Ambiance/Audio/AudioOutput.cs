using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Structs;

namespace GameMaster.Server.Ambiance.Audio;

public sealed record OutputState(string? Selected, string? Active, IReadOnlyList<string> Available);

/// <summary>Connects a zone to a sound card, and reconnects it when the card disappears and comes back.</summary>
public sealed class AudioOutput(MiniAudioEngine engine, AudioFormat format, ZoneMixer zone, ILogger logger) : IDisposable
{
    private AudioPlaybackDevice? _device;
    private string? _selected;
    private string? _active;
    private string[] _available = [];
    private long _lastBlocks = -1;

    public OutputState State => new(_selected, _active, _available);

    public void Select(string? name)
    {
        _selected = name;
        RefreshDevices();
        Open();
    }

    /// <summary>Called every few seconds. Returns true when something visible changed.</summary>
    public bool Check()
    {
        OutputState before = State;
        RefreshDevices();

        long blocks = zone.BlocksPlayed;
        bool frozen = _device is not null && blocks == _lastBlocks;
        _lastBlocks = blocks;

        bool chosenIsBack = _selected is not null && _active != _selected && _available.Contains(_selected);
        bool activeIsGone = _active is not null && !_available.Contains(_active);
        if (_device is null || frozen || chosenIsBack || activeIsGone)
            Open();

        OutputState after = State;
        return before.Selected != after.Selected
            || before.Active != after.Active
            || !before.Available.SequenceEqual(after.Available);
    }

    public void Dispose() => Close();

    private void Open()
    {
        Close();
        DeviceInfo[] devices = engine.PlaybackDevices;
        if (devices.Length == 0)
            return;

        // Without the chosen card, the default one keeps the game going.
        int index = Array.FindIndex(devices, d => d.Name == _selected);
        if (index < 0)
            index = Math.Max(0, Array.FindIndex(devices, d => d.IsDefault));
        try
        {
            AudioPlaybackDevice device = engine.InitializePlaybackDevice(devices[index], format);
            zone.AttachTo(device);
            _device = device;
            device.Start();
            _active = devices[index].Name;
            _lastBlocks = -1;
            logger.LogInformation("Sortie audio : {Output}", _active);
        }
        catch (Exception exception)
        {
            logger.LogWarning("Sortie audio {Output} indisponible : {Reason}", devices[index].Name, exception.Message);
            Close();
        }
    }

    private void Close()
    {
        if (_device is null)
            return;
        AudioPlaybackDevice device = _device;
        _device = null;
        _active = null;
        zone.DetachFrom(device);
        try
        {
            device.Dispose();
        }
        catch (Exception exception)
        {
            logger.LogWarning("Fermeture de la sortie audio : {Reason}", exception.Message);
        }
    }

    private void RefreshDevices()
    {
        engine.UpdateAudioDevicesInfo();
        _available = [.. engine.PlaybackDevices.Select(d => d.Name).Distinct()];
    }
}
