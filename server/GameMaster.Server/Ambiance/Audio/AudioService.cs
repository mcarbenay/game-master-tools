using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Scenes;
using GameMaster.Server.Ambiance.Settings;
using SoundFlow.Backends.MiniAudio;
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
    private readonly Dictionary<string, string> _lastVariants = [];
    private Voice? _music;
    private Voice? _voice;
    private string? _sceneId;
    private string? _storySceneId;
    private int _musicRequest;
    private int _silenceRequest;

    public AudioService(SettingsStore settings, SoundLibrary library, LocalCopies copies, ILogger<AudioService> logger)
    {
        _settings = settings;
        _library = library;
        _copies = copies;
        _logger = logger;
        _engine.RegisterCodecFactory(new FallbackCodecFactory());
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
                    _sceneId,
                    _storySceneId,
                    _music is null
                        ? null
                        : new MusicState(_music.Sound.Id, _music.IsPaused, _music.Position, _music.Duration),
                    loop,
                    [.. _ambiences.Keys],
                    [.. _effects.Select(v => v.Sound.Id).Distinct()],
                    _voice?.Sound.Id,
                    volumes,
                    _output.State);
            }
        }
    }

    /// <summary>
    /// Moves to a scene. What it shares with the current one keeps playing without a break.
    /// Sounds deleted since the scene was made are skipped, then reported by an exception.
    /// </summary>
    public async Task ActivateSceneAsync(Scene scene)
    {
        SceneAmbience[] ambiences = [.. scene.Ambiences.Where(a => _library.Find(a.SoundId) is not null)];
        bool musicIsKnown = scene.Music.SoundId is { } id && _library.Find(id) is not null;

        foreach (SceneAmbience ambience in ambiences)
            SetSoundVolume(ambience.SoundId, ambience.Volume);
        if (musicIsKnown)
            SetSoundVolume(scene.Music.SoundId!, scene.Music.Volume);

        string[] leaving;
        bool alreadyPlaying;
        lock (_lock)
        {
            _sceneId = scene.Id;
            // A general scene interrupts the story: this is the one to come back to.
            if (scene.Scenario is not null)
                _storySceneId = scene.Id;
            leaving = scene.KeepSound ? [] : [.. _ambiences.Keys.Union(_startingAmbiences).Except(ambiences.Select(a => a.SoundId))];
            alreadyPlaying = musicIsKnown && _music?.Sound.Id == scene.Music.SoundId;
        }

        List<Task> starting = [.. leaving.Select(sound => SetAmbienceAsync(sound, false))];
        starting.AddRange(ambiences.Select(a => SetAmbienceAsync(a.SoundId, true)));
        if (scene.Music.Mode == SceneMusicMode.Silence)
            StopMusic();
        else if (alreadyPlaying)
            PauseMusic(false);
        else if (musicIsKnown)
            starting.Add(PlayMusicAsync(scene.Music.SoundId!));
        Changed?.Invoke();
        await Task.WhenAll(starting);

        int missing = scene.Ambiences.Count - ambiences.Length
            + (scene.Music.Mode == SceneMusicMode.Play && !musicIsKnown ? 1 : 0);
        if (missing > 0)
        {
            throw new KeyNotFoundException(missing == 1
                ? Texts.Say($"Un son de la scène « {scene.Name} » n'est plus dans la bibliothèque.")
                : Texts.Say($"{missing} sons de la scène « {scene.Name} » ne sont plus dans la bibliothèque."));
        }
    }

    /// <summary>Another game begins, or none: everything stops and no scene is current.</summary>
    public void LeaveScenes()
    {
        lock (_lock)
        {
            _sceneId = null;
            _storySceneId = null;
        }
        Silence();
        Changed?.Invoke();
    }

    public async Task PlayMusicAsync(string soundId)
    {
        Sound sound = Require(soundId);
        int request = Interlocked.Increment(ref _musicRequest);
        string file = await _copies.PrepareAsync(sound);
        Voice next = Open(sound, file, VolumeControl.Music, _settings.Read(s => s.LoopMusic));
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
            Voice voice = Open(sound, file, VolumeControl.Ambience, loop: true);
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
        string file = await _copies.PrepareAsync(PickVariant(sound));
        Voice voice = Open(sound, file, VolumeControl.Effects, loop: false);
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

    /// <summary>A short sound of a character. One at a time.</summary>
    /// <param name="replace">Whether it may interrupt another one.</param>
    /// <returns>Whether it plays.</returns>
    public bool PlayVoice(string mediaId, string file, bool replace)
    {
        lock (_lock)
        {
            if (_voice is not null && !replace)
                return false;
            Voice voice = new(
                _engine, _format, _zone.Bus(VolumeControl.Voices), new Sound(mediaId, "", null, SoundCategory.Effect), file, 1f, loop: false);
            voice.Ended += OnVoiceEnded;
            _voice?.Stop(PauseFade);
            _voice = voice;
            voice.Start(Immediate);
        }
        Changed?.Invoke();
        return true;
    }

    public void StopVoice()
    {
        lock (_lock)
        {
            _voice?.Stop(PauseFade);
            _voice = null;
        }
        Changed?.Invoke();
    }

    /// <summary>The first seconds of a file, ready to be played by <see cref="PlayVoice"/>.</summary>
    public (byte[] Wav, float Seconds) ReadClip(string file, int maxSeconds) => SoundClip.Read(_engine, _format, file, maxSeconds);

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
            _voice?.Stop(SilenceFade);
            _voice = null;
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

    private Voice Open(Sound sound, string file, VolumeControl bus, bool loop)
    {
        float volume = _settings.ReadSound(sound.Id).Volume ?? 1f;
        return new Voice(_engine, _format, _zone.Bus(bus), sound, file, volume, loop);
    }

    /// <summary>A random variant, never the same twice in a row.</summary>
    private Sound PickVariant(Sound sound)
    {
        if (sound.Variants.Count == 0)
            return sound;
        lock (_lock)
        {
            string? last = _lastVariants.GetValueOrDefault(sound.Id);
            Sound[] choices = [.. sound.Variants.Where(v => v.Id != last)];
            Sound picked = choices.Length > 0 ? choices[Random.Shared.Next(choices.Length)] : sound.Variants[0];
            _lastVariants[sound.Id] = picked.Id;
            return picked;
        }
    }

    private Sound Require(string soundId) =>
        _library.Find(soundId) ?? throw new KeyNotFoundException(Texts.Say($"Ce son n'est plus dans la bibliothèque."));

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

    private void OnVoiceEnded(Voice voice) => Task.Run(() =>
    {
        lock (_lock)
        {
            if (_voice == voice)
                _voice = null;
        }
        voice.Release();
        Changed?.Invoke();
    });

    private static float Clamp(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}
