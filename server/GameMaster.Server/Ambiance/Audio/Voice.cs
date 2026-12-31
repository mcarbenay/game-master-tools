using GameMaster.Server.Ambiance.Library;
using SoundFlow.Abstracts;
using SoundFlow.Components;
using SoundFlow.Enums;
using SoundFlow.Metadata;
using SoundFlow.Metadata.Models;
using SoundFlow.Providers;
using SoundFlow.Structs;

namespace GameMaster.Server.Ambiance.Audio;

/// <summary>One sound being played on a bus, with its own volume and fade.</summary>
public sealed class Voice
{
    private static readonly TimeSpan VolumeGlide = TimeSpan.FromMilliseconds(80);

    private readonly Mixer _bus;
    private readonly StreamDataProvider _source;
    private readonly SoundPlayer _player;
    private readonly GainModifier _fade;
    private readonly GainModifier _level;
    private int _released;
    private int _fadeVersion;

    public Voice(AudioEngine engine, AudioFormat format, Mixer bus, Sound sound, string file, float volume, bool loop)
    {
        Sound = sound;
        _bus = bus;
        FileStream stream = File.OpenRead(file);
        try
        {
            _source = new StreamDataProvider(engine, format, stream);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
        Duration = ReadDuration(file) ?? _source.Length / (float)(format.Channels * format.SampleRate);
        _player = new SoundPlayer(engine, format, _source) { IsLooping = loop, Volume = ZoneMixer.UnityVolume };
        _fade = new GainModifier(format.SampleRate, 0f);
        _level = new GainModifier(format.SampleRate, Loudness.ToGain(volume));
        _player.AddModifier(_fade);
        _player.AddModifier(_level);
        _player.PlaybackEnded += (_, _) => Ended?.Invoke(this);
    }

    /// <summary>Raised on the audio thread when a sound that does not loop reaches its end.</summary>
    public event Action<Voice>? Ended;

    public Sound Sound { get; }
    public bool IsPaused { get; private set; }
    public float Position => _player.Time;
    public float Duration { get; }

    public bool IsLooping
    {
        get => _player.IsLooping;
        set => _player.IsLooping = value;
    }

    public void Start(TimeSpan fadeIn)
    {
        _bus.AddComponent(_player);
        _player.Play();
        _fade.GlideTo(1f, fadeIn);
    }

    public void SetVolume(float volume)
    {
        _level.GlideTo(Loudness.ToGain(volume), VolumeGlide);
    }

    public void Pause(TimeSpan fadeOut)
    {
        IsPaused = true;
        int version = Interlocked.Increment(ref _fadeVersion);
        _fade.GlideTo(0f, fadeOut);
        _ = AfterAsync(fadeOut, () =>
        {
            // Resuming during the fade cancels the pause.
            if (version == Volatile.Read(ref _fadeVersion) && Volatile.Read(ref _released) == 0)
                _player.Pause();
        });
    }

    public void Resume(TimeSpan fadeIn)
    {
        IsPaused = false;
        Interlocked.Increment(ref _fadeVersion);
        if (_player.State != PlaybackState.Playing)
            _player.Play();
        _fade.GlideTo(1f, fadeIn);
    }

    /// <summary>Fades out, then frees the file.</summary>
    public void Stop(TimeSpan fadeOut)
    {
        Interlocked.Increment(ref _fadeVersion);
        _fade.GlideTo(0f, fadeOut);
        _ = AfterAsync(fadeOut, Release);
    }

    public void Release()
    {
        if (Interlocked.Exchange(ref _released, 1) != 0)
            return;
        _bus.RemoveComponent(_player);
        // The audio thread may still be finishing a block with this player.
        _ = AfterAsync(TimeSpan.FromMilliseconds(500), () =>
        {
            _player.Dispose();
            _source.Dispose();
        });
    }

    /// <summary>The decoder's own length is wrong when it converts the sample rate or channels.</summary>
    private static float? ReadDuration(string file)
    {
        var result = SoundMetadataReader.Read(file, new ReadOptions
        {
            ReadTags = false,
            DurationAccuracy = DurationAccuracy.AccurateScan,
        });
        return result.IsSuccess && result.Value is { Duration.TotalSeconds: > 0 } info
            ? (float)info.Duration.TotalSeconds
            : null;
    }

    private static async Task AfterAsync(TimeSpan delay, Action action)
    {
        await Task.Delay(delay + TimeSpan.FromMilliseconds(150));
        action();
    }
}
