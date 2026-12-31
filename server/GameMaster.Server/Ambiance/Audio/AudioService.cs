using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Settings;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Codecs.FFMpeg;
using SoundFlow.Structs;

namespace GameMaster.Server.Ambiance.Audio;

/// <summary>Plays the sounds. Every command goes through here, whichever screen sent it.</summary>
public sealed class AudioService : BackgroundService
{
    private static readonly TimeSpan MusicFade = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan AmbienceFade = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan PauseFade = TimeSpan.FromSeconds(0.4);
    private static readonly TimeSpan SilenceFade = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Immediate = TimeSpan.FromMilliseconds(5);
    private static readonly TimeSpan OutputCheck = TimeSpan.FromSeconds(3);
    private const int MaxEffects = 16;

    private readonly Lock _lock = new();
    private readonly SettingsStore _settings;
    private readonly SoundLibrary _library;
    private readonly LocalCopies _copies;
    private readonly ILogger<AudioService> _logger;
    private readonly MiniAudioEngine _engine = new();
    private readonly AudioFormat _format = AudioFormat.DvdHq; // 48 kHz stereo, 32-bit float
    private readonly ZoneMixer _zone;
    private readonly AudioOutput _output;
    private readonly Dictionary<string, Voice> _ambiences = [];
    private readonly HashSet<string> _startingAmbiences = [];
    private readonly List<Voice> _effects = [];
    private Voice? _music;
    private int _musicRequest;
    private int _silenceRequest;

    public AudioService(SettingsStore settings, SoundLibrary library, LocalCopies copies, ILogger<AudioService> logger)
    {
        _settings = settings;
        _library = library;
        _copies = copies;
        _logger = logger;
        _engine.RegisterCodecFactory(new FFmpegCodecFactory());
        _zone = new ZoneMixer(_engine, _format, settings.Read(s => s.Volumes));
        _output = new AudioOutput(_engine, _format, _zone, logger);
    }

    public event Action? Changed;

    public AppState State
    {
        get
        {
            (BusVolumes volumes, bool loop) = _settings.Read(s => (s.Volumes, s.LoopMusic));
            lock (_lock)
            {
                return new AppState(
                    _music is null
                        ? null
                        : new MusicState(_music.Sound.Id, _music.IsPaused, _music.Position, _music.Duration),
                    loop,
                    [.. _ambiences.Keys],
                    [.. _effects.Select(v => v.Sound.Id).Distinct()],
                    volumes,
                    _output.State);
            }
        }
    }

    public async Task PlayMusicAsync(string soundId)
    {
        Sound sound = Require(soundId);
        int request = Interlocked.Increment(ref _musicRequest);
        string file = await _copies.PrepareAsync(sound);
        Voice next = Open(sound, file, SoundCategory.Music, _settings.Read(s => s.LoopMusic));
        next.Ended += OnMusicEnded;
        lock (_lock)
        {
            // Another music, or silence, was asked for while this file was being prepared.
            if (request != _musicRequest)
            {
                next.Release();
                return;
            }
            _music?.Stop(MusicFade);
            next.Start(_music is null ? PauseFade : MusicFade);
            _music = next;
        }
        Changed?.Invoke();
    }

    public void PauseMusic(bool paused)
    {
        lock (_lock)
        {
            if (_music is null || _music.IsPaused == paused)
                return;
            if (paused)
                _music.Pause(PauseFade);
            else
                _music.Resume(PauseFade);
        }
        Changed?.Invoke();
    }

    public void StopMusic()
    {
        lock (_lock)
        {
            _musicRequest++;
            _music?.Stop(AmbienceFade);
            _music = null;
        }
        Changed?.Invoke();
    }

    public void SetLoopMusic(bool loop)
    {
        _settings.Update(s => s.LoopMusic = loop);
        lock (_lock)
        {
            if (_music is not null)
                _music.IsLooping = loop;
        }
        Changed?.Invoke();
    }

    public async Task SetAmbienceAsync(string soundId, bool playing)
    {
        if (!playing)
        {
            lock (_lock)
            {
                _startingAmbiences.Remove(soundId);
                if (_ambiences.Remove(soundId, out Voice? voice))
                    voice.Stop(AmbienceFade);
            }
            Changed?.Invoke();
            return;
        }

        Sound sound = Require(soundId);
        lock (_lock)
        {
            if (_ambiences.ContainsKey(soundId) || !_startingAmbiences.Add(soundId))
                return;
        }
        try
        {
            string file = await _copies.PrepareAsync(sound);
            Voice voice = Open(sound, file, SoundCategory.Ambience, loop: true);
            lock (_lock)
            {
                if (_startingAmbiences.Contains(soundId) && _ambiences.TryAdd(soundId, voice))
                    voice.Start(AmbienceFade);
                else
                    voice.Release();
            }
        }
        finally
        {
            lock (_lock)
                _startingAmbiences.Remove(soundId);
        }
        Changed?.Invoke();
    }

    public async Task PlayEffectAsync(string soundId)
    {
        Sound sound = Require(soundId);
        int silence = Volatile.Read(ref _silenceRequest);
        string file = await _copies.PrepareAsync(sound);
        Voice voice = Open(sound, file, SoundCategory.Effect, loop: false);
        voice.Ended += OnEffectEnded;
        lock (_lock)
        {
            if (silence != _silenceRequest)
            {
                voice.Release();
                return;
            }
            if (_effects.Count >= MaxEffects)
            {
                _effects[0].Stop(PauseFade);
                _effects.RemoveAt(0);
            }
            _effects.Add(voice);
            voice.Start(Immediate);
        }
        Changed?.Invoke();
    }

    /// <summary>Fades everything out.</summary>
    public void Silence()
    {
        lock (_lock)
        {
            _musicRequest++;
            _silenceRequest++;
            _startingAmbiences.Clear();
            _music?.Stop(SilenceFade);
            _music = null;
            foreach (Voice voice in _ambiences.Values.Concat(_effects))
                voice.Stop(SilenceFade);
            _ambiences.Clear();
            _effects.Clear();
        }
        Changed?.Invoke();
    }

    public void SetVolume(VolumeControl control, float volume)
    {
        // One control at a time: two people moving two sliders do not undo each other.
        _settings.Update(s => s.Volumes = s.Volumes.With(control, Clamp(volume)));
        _zone.SetVolumes(_settings.Read(s => s.Volumes));
        Changed?.Invoke();
    }

    public void SetSoundVolume(string soundId, float volume)
    {
        Require(soundId);
        float safe = Clamp(volume);
        _settings.UpdateSound(soundId, p => p.Volume = safe);
        lock (_lock)
        {
            IEnumerable<Voice> voices = _ambiences.Values.Concat(_effects);
            if (_music is not null)
                voices = voices.Append(_music);
            foreach (Voice voice in voices.Where(v => v.Sound.Id == soundId))
                voice.SetVolume(safe);
        }
        Changed?.Invoke();
    }

    /// <param name="name">Name of the output, or null to follow the system default.</param>
    public void SelectOutput(string? name)
    {
        lock (_lock)
            _output.Select(name);
        _settings.Update(s => s.OutputName = name);
        Changed?.Invoke();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        SelectOutput(_settings.Read(s => s.OutputName));
        using PeriodicTimer timer = new(OutputCheck);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
                CheckOutput();
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    public override void Dispose()
    {
        lock (_lock)
            _output.Dispose();
        _engine.Dispose();
        base.Dispose();
    }

    private void CheckOutput()
    {
        try
        {
            bool changed;
            lock (_lock)
                changed = _output.Check();
            if (changed)
                Changed?.Invoke();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Vérification de la sortie audio");
        }
    }

    private Voice Open(Sound sound, string file, SoundCategory bus, bool loop)
    {
        float volume = _settings.ReadSound(sound.Id).Volume ?? 1f;
        return new Voice(_engine, _format, _zone.Bus(bus), sound, file, volume, loop);
    }

    private Sound Require(string soundId) =>
        _library.Find(soundId) ?? throw new KeyNotFoundException("Ce son n'est plus dans la bibliothèque.");

    // The end of a sound is announced on the audio thread, which must never wait for a lock.
    private void OnMusicEnded(Voice voice) => Task.Run(() =>
    {
        lock (_lock)
        {
            if (_music == voice)
                _music = null;
        }
        voice.Release();
        Changed?.Invoke();
    });

    private void OnEffectEnded(Voice voice) => Task.Run(() =>
    {
        lock (_lock)
            _effects.Remove(voice);
        voice.Release();
        Changed?.Invoke();
    });

    private static float Clamp(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}
