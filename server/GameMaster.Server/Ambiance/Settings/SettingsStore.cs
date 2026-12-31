using System.Text.Json;

namespace GameMaster.Server.Ambiance.Settings;

/// <summary>Loads the settings once, then saves them shortly after each change.</summary>
public sealed class SettingsStore : IDisposable
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(500);

    private readonly Lock _lock = new();
    private readonly string _file;
    private readonly ILogger<SettingsStore> _logger;
    private readonly AppSettings _settings;
    private readonly Timer _timer;
    private bool _dirty;

    public SettingsStore(string dataDirectory, ILogger<SettingsStore> logger)
    {
        _logger = logger;
        DataDirectory = Path.GetFullPath(dataDirectory);
        Directory.CreateDirectory(DataDirectory);
        _file = Path.Combine(DataDirectory, "reglages.json");
        _timer = new Timer(_ => Save());

        if (File.Exists(_file))
        {
            // A broken file must stop the start-up: replacing it would lose the user's choices.
            _settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_file), AppJson.File)
                ?? new AppSettings();
        }
        else
        {
            _settings = CreateDefaults();
            _dirty = true;
            Save();
        }
    }

    public string DataDirectory { get; }

    public T Read<T>(Func<AppSettings, T> read)
    {
        lock (_lock)
            return read(_settings);
    }

    public void Update(Action<AppSettings> update)
    {
        lock (_lock)
        {
            update(_settings);
            _dirty = true;
            _timer.Change(SaveDelay, Timeout.InfiniteTimeSpan);
        }
    }

    public SoundPreferences ReadSound(string soundId) =>
        Read(s => s.Sounds.TryGetValue(soundId, out SoundPreferences? p)
            ? new SoundPreferences { Category = p.Category, Volume = p.Volume, Favorite = p.Favorite }
            : new SoundPreferences());

    public void UpdateSound(string soundId, Action<SoundPreferences> update) => Update(s =>
    {
        if (!s.Sounds.TryGetValue(soundId, out SoundPreferences? preferences))
            s.Sounds[soundId] = preferences = new SoundPreferences();
        update(preferences);
    });

    public void Dispose()
    {
        _timer.Dispose();
        Save();
    }

    private void Save()
    {
        lock (_lock)
        {
            if (!_dirty)
                return;
            try
            {
                // Write aside then rename: a power cut cannot leave a half-written file.
                string temporary = _file + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(_settings, AppJson.File));
                File.Move(temporary, _file, overwrite: true);
                _dirty = false;
            }
            catch (IOException exception)
            {
                _logger.LogError(exception, "Impossible d'enregistrer {File}", _file);
            }
        }
    }

    private AppSettings CreateDefaults()
    {
        string sounds = Path.Combine(DataDirectory, "sons");
        foreach (string name in new[] { "musiques", "ambiances", "effets" })
            Directory.CreateDirectory(Path.Combine(sounds, name));
        return new AppSettings { Folders = [new SoundFolder { Path = sounds }] };
    }
}
