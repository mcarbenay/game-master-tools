using GameMaster.Server.Ambiance.Settings;

namespace GameMaster.Server.Ambiance.Library;

/// <summary>Known sounds, refreshed when a local folder changes or on request.</summary>
public sealed class SoundLibrary : IDisposable
{
    private static readonly TimeSpan QuietTime = TimeSpan.FromSeconds(2);

    private readonly Lock _scanLock = new();
    private readonly SettingsStore _settings;
    private readonly ILogger<SoundLibrary> _logger;
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly Timer _rescan;
    private readonly Dictionary<string, List<Sound>> _byFolder = [];
    private IReadOnlyList<Sound> _campaign = [];
    private volatile IReadOnlyDictionary<string, Sound> _sounds = new Dictionary<string, Sound>();

    public SoundLibrary(SettingsStore settings, ILogger<SoundLibrary> logger)
    {
        _settings = settings;
        _logger = logger;
        _rescan = new Timer(_ => Rescan());
    }

    public event Action? Changed;

    public IReadOnlyList<Sound> All =>
        [.. _sounds.Values
            .OrderBy(s => s.Group is not null)
            .ThenBy(s => s.Group, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)];

    public Sound? Find(string id) => _sounds.GetValueOrDefault(id);

    public void Start()
    {
        Rescan();
        foreach (SoundFolder folder in Folders().Where(f => Directory.Exists(f.Path)))
            Watch(folder.Path);
    }

    /// <summary>Adds the sounds of the campaign being played to those of the folders.</summary>
    public void ShowCampaign(IReadOnlyList<Sound> sounds)
    {
        lock (_scanLock)
        {
            _campaign = sounds;
            Combine();
        }
        Changed?.Invoke();
    }

    public void Rescan()
    {
        lock (_scanLock)
        {
            foreach (SoundFolder folder in Folders())
            {
                try
                {
                    _byFolder[folder.Path] = SoundScanner.Scan(folder, id => _settings.ReadSound(id).Category);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // An unreachable share keeps its last known sounds: copies may still be playable.
                    _logger.LogWarning("Dossier inaccessible {Folder} : {Reason}", folder.Path, exception.Message);
                }
            }
            Combine();
            _logger.LogInformation("{Count} son(s) dans la bibliothèque", _sounds.Count);
        }
        Changed?.Invoke();
    }

    public void SetCategory(string id, SoundCategory category)
    {
        if (Find(id) is not { } sound)
            return;
        IEnumerable<string> files = sound.Variants.Count > 0 ? sound.Variants.Select(v => v.Id) : [sound.Id];
        foreach (string file in files)
            _settings.UpdateSound(file, p => p.Category = category);
        Rescan();
    }

    public void Dispose()
    {
        foreach (FileSystemWatcher watcher in _watchers)
            watcher.Dispose();
        _rescan.Dispose();
    }

    private void Combine() =>
        _sounds = _byFolder.Values.SelectMany(s => s)
            .Concat(_campaign.Select(s => s with { Category = _settings.ReadSound(s.Id).Category ?? s.Category }))
            .DistinctBy(s => s.Id)
            .ToDictionary(s => s.Id);

    private List<SoundFolder> Folders() => _settings.Read(s => s.Folders.ToList());

    private void Watch(string path)
    {
        try
        {
            FileSystemWatcher watcher = new(path) { IncludeSubdirectories = true };
            // Copying an album raises many events: wait for a quiet moment.
            FileSystemEventHandler later = (_, _) => _rescan.Change(QuietTime, Timeout.InfiniteTimeSpan);
            watcher.Created += later;
            watcher.Deleted += later;
            watcher.Renamed += (_, _) => _rescan.Change(QuietTime, Timeout.InfiniteTimeSpan);
            watcher.EnableRaisingEvents = true;
            _watchers.Add(watcher);
        }
        catch (Exception exception) when (exception is IOException or ArgumentException)
        {
            _logger.LogWarning("Pas de surveillance automatique pour {Folder} : {Reason}", path, exception.Message);
        }
    }
}
