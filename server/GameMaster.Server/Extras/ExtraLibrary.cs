using System.IO.Compression;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Characters;
using GameMaster.Server.Table;

namespace GameMaster.Server.Extras;

/// <summary>The packages on this table, sent to the game master.</summary>
/// <param name="Address">Of a game server being written on another machine, or null.</param>
public sealed record ExtrasState(IReadOnlyList<ShownPackage> Packages, string? Address)
{
    /// <summary>For a device that has not given the code: nothing says that something is missing.</summary>
    public ExtrasState WithoutPrivate() => this with
    {
        Packages = [.. Packages
            .Select(package => package with { Games = [.. package.Games.Where(game => !game.Private)] })
            .Where(package => package.Games.Count > 0)],
    };
}

/// <param name="Remote">It runs at the address above, not on the table.</param>
public sealed record ShownPackage(string Id, string Name, string? Version, bool Remote, IReadOnlyList<ShownGame> Games);

/// <param name="Thumbnail">Address of its small picture, or null. The same goes for the image and for the text.</param>
public sealed record ShownGame(
    string Id, string Name, int MinPlayers, int MaxPlayers, string? Note, IReadOnlyList<ShownOption> Options,
    string? Thumbnail, string? Image, string? Description, int? MinAge, string? Category, bool Private);

public sealed record ShownOption(string Id, string Name, string Start, IReadOnlyList<ShownChoice> Choices);

public sealed record ShownChoice(string Value, string Name);

/// <summary>A game server on another machine, kept with what it said of its games.</summary>
public sealed record ExtraSource(string Address, ExtraManifest Manifest);

/// <summary>Installs the packages of games, and runs the one being played. One folder each.</summary>
public sealed class ExtraLibrary : IDisposable
{
    /// <summary>Work in progress. Whatever is left there comes from an interrupted installation.</summary>
    private const string WorkPrefix = ".work-";
    private const long MostBytes = 2_000_000_000;

    private readonly SettingsStore _settings;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<ExtraLibrary> _logger;
    private readonly string _root;
    private readonly HttpClient _http = new(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(5),
        MaxResponseContentBufferSize = 10_000_000,
    };
    private readonly Lock _lock = new();
    private readonly Dictionary<string, ExtraManifest> _installed = [];
    private readonly SemaphoreSlim _installing = new(1);
    private readonly SemaphoreSlim _starting = new(1);
    private ExtraProcess? _running;

    public ExtraLibrary(SettingsStore settings, IHostApplicationLifetime lifetime, ILogger<ExtraLibrary> logger)
    {
        (_settings, _lifetime, _logger) = (settings, lifetime, logger);
        _root = Path.Combine(settings.DataDirectory, "extras");
        Directory.CreateDirectory(_root);
        foreach (string leftover in Directory.GetFileSystemEntries(_root, WorkPrefix + "*"))
            CampaignFolder.Remove(leftover);
        foreach (string folder in Directory.GetDirectories(_root))
        {
            try
            {
                ExtraManifest manifest = ReadManifest(folder);
                _installed[manifest.Id] = manifest;
            }
            catch (Exception exception) when (exception is CampaignException or IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning("Jeux illisibles, ignorés : {Folder} ({Reason})", folder, exception.Message);
            }
        }
    }

    public event Action? Changed;

    public ExtrasState State
    {
        get
        {
            ExtraSource? source = Source;
            List<ExtraManifest> installed;
            lock (_lock)
                installed = [.. _installed.Values.Where(manifest => manifest.Id != source?.Manifest.Id)];
            IEnumerable<ShownPackage> packages = installed.Select(manifest => Show(manifest, remote: false));
            if (source is not null)
                packages = packages.Append(Show(source.Manifest, remote: true));
            return new ExtrasState([.. packages.OrderBy(package => package.Name, StringComparer.OrdinalIgnoreCase)], source?.Address);
        }
    }

    private ExtraSource? Source => _settings.Read(s => s.ExtraSource);

    public static CampaignException Unknown() => new(Texts.Say($"Ce jeu n'est plus sur la table."));

    public ExtraGame Require(string packageId, string gameId) =>
        Find(packageId)?.Find(gameId) ?? throw Unknown();

    public bool IsPrivate(string packageId, string gameId) => Find(packageId)?.Find(gameId)?.Private == true;

    /// <summary>What a game shows of itself before it is played, without starting its server. Null when there is none.</summary>
    /// <param name="what">One of those of <see cref="ExtraAbout"/>.</param>
    public async Task<(string Name, byte[] Content)?> AboutAsync(string packageId, string gameId, string what, CancellationToken cancellation)
    {
        if (Find(packageId)?.Find(gameId) is not { } game || ExtraAbout.FileOf(game, what) is not { } path)
            return null;
        try
        {
            return Source is { } source && source.Manifest.Id == packageId
                ? (path, await _http.GetByteArrayAsync($"{source.Address}/{path}", cancellation))
                : (path, await File.ReadAllBytesAsync(Path.Combine(FolderOf(packageId), path), cancellation));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or HttpRequestException or OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>The address of the game server, started if it has to be.</summary>
    public async Task<Uri> ReachAsync(string packageId, CancellationToken cancellation)
    {
        if (Source is { } source && source.Manifest.Id == packageId)
            return new Uri(source.Address + "/");
        ExtraManifest manifest = Find(packageId) ?? throw Unknown();
        string folder = FolderOf(packageId);
        await _starting.WaitAsync(cancellation);
        try
        {
            if (_running is not { Alive: true } || _running.Folder != folder)
            {
                _running?.Dispose();
                _running = null;
                // Whoever asked may leave: the others are waiting for it too.
                _running = await ExtraProcess.StartAsync(folder, manifest, _http, _logger, _lifetime.ApplicationStopping);
            }
            return _running.Address;
        }
        finally
        {
            _starting.Release();
        }
    }

    /// <summary>Nobody plays any more: the table has better uses for its memory.</summary>
    public async Task StopAsync()
    {
        await _starting.WaitAsync();
        try
        {
            _running?.Dispose();
            _running = null;
        }
        finally
        {
            _starting.Release();
        }
    }

    /// <summary>Tries the new games before they replace those already here.</summary>
    /// <returns>The name of the package.</returns>
    public async Task<string> InstallAsync(Stream body, CancellationToken cancellation)
    {
        if (!await _installing.WaitAsync(0, cancellation))
            throw new CampaignException(Texts.Say($"Une autre installation est en cours. Attends qu'elle se termine."));
        string file = NewWorkPath();
        string work = NewWorkPath();
        try
        {
            await using (FileStream target = File.Create(file))
                await body.CopyToAsync(target, cancellation);
            await UnpackAsync(file, work, _lifetime.ApplicationStopping);
            ExtraManifest manifest = ReadManifest(work);
            RequireUnused(manifest.Id);
            (await ExtraProcess.StartAsync(work, manifest, _http, _logger, _lifetime.ApplicationStopping)).Dispose();

            await _starting.WaitAsync(_lifetime.ApplicationStopping);
            try
            {
                RequireUnused(manifest.Id); // The trial took a while.
                string target = FolderOf(manifest.Id);
                string old = NewWorkPath();
                if (Directory.Exists(target))
                    Directory.Move(target, old);
                Directory.Move(work, target);
                CampaignFolder.Remove(old);
                lock (_lock)
                    _installed[manifest.Id] = manifest;
            }
            finally
            {
                _starting.Release();
            }
            Changed?.Invoke();
            return manifest.Name.ToString();
        }
        catch (Exception exception) when (exception is BadHttpRequestException or OperationCanceledException)
        {
            throw new CampaignException(Texts.Say($"Le transfert s'est arrêté en route. Réessaie."));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(exception, "Installation de jeux impossible");
            throw new CampaignException(Texts.Say($"Impossible d'écrire ces jeux. Vérifie qu'il reste de la place sur la table."));
        }
        finally
        {
            CampaignFolder.Remove(file);
            CampaignFolder.Remove(work);
            _installing.Release();
        }
    }

    public void Remove(string packageId)
    {
        RequireUnused(packageId);
        lock (_lock)
        {
            if (!_installed.Remove(packageId))
                return;
        }
        CampaignFolder.Remove(FolderOf(packageId));
        Changed?.Invoke();
    }

    /// <summary>To try games while they are being written on a computer. It hides the same package installed here.</summary>
    /// <param name="address">Empty to forget it.</param>
    public async Task SetAddressAsync(string address)
    {
        if (Source is { } before)
            RequireUnused(before.Manifest.Id);
        string text = address.Trim().TrimEnd('/');
        ExtraSource? source = null;
        if (text.Length > 0)
        {
            if (!text.Contains("://", StringComparison.Ordinal))
                text = $"http://{text}";
            if (!(Uri.TryCreate(text, UriKind.Absolute, out Uri? uri) && uri.Scheme is "http" or "https"))
                throw new CampaignException(Texts.Say($"Cette adresse n'est pas valable. Exemple : 192.168.1.20:5090"));
            try
            {
                source = new ExtraSource(text, ExtraManifest.Read(await _http.GetStringAsync($"{text}/{ExtraManifest.FileName}")));
            }
            catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
            {
                throw new CampaignException(Texts.Say($"Aucun serveur de jeux ne répond à cette adresse."));
            }
            RequireUnused(source.Manifest.Id);
        }
        _settings.Update(s => s.ExtraSource = source);
        Changed?.Invoke();
    }

    public void Dispose()
    {
        _running?.Dispose();
        _http.Dispose();
    }

    private ExtraManifest? Find(string packageId)
    {
        if (Source is { } source && source.Manifest.Id == packageId)
            return source.Manifest;
        lock (_lock)
            return _installed.GetValueOrDefault(packageId);
    }

    private void RequireUnused(string packageId)
    {
        if (_settings.Read(s => s.Extra?.PackageId) == packageId)
            throw new CampaignException(Texts.Say($"Un de ces jeux est en cours. Quitte d'abord la partie."));
    }

    private string FolderOf(string packageId) => Path.Combine(_root, packageId);
    private string NewWorkPath() => Path.Combine(_root, WorkPrefix + Guid.NewGuid().ToString("N"));

    private static ExtraManifest ReadManifest(string folder)
    {
        string file = Path.Combine(folder, ExtraManifest.FileName);
        ExtraManifest manifest = File.Exists(file) ? ExtraManifest.Read(File.ReadAllText(file)) : throw ExtraManifest.Unreadable();
        return File.Exists(Path.Combine(folder, manifest.Run)) ? manifest : throw ExtraManifest.Unreadable();
    }

    private static async Task UnpackAsync(string file, string target, CancellationToken cancellation)
    {
        try
        {
            await using ZipArchive archive = await ZipFile.OpenReadAsync(file, cancellation);
            if (archive.GetEntry(ExtraManifest.FileName) is null || archive.Entries.Sum(entry => entry.Length) > MostBytes)
                throw ExtraManifest.Unreadable();
            await archive.ExtractToDirectoryAsync(target, cancellation); // It refuses to write outside the target.
        }
        catch (InvalidDataException)
        {
            throw ExtraManifest.Unreadable();
        }
    }

    private static ShownPackage Show(ExtraManifest manifest, bool remote) => new(
        manifest.Id, manifest.Name.ToString(), manifest.Version, remote,
        [.. manifest.Games.Select(game => new ShownGame(
            game.Id, game.Name.ToString(), game.MinPlayers, game.MaxPlayers, game.Note?.ToString(),
            [.. (game.Options ?? []).Select(option => new ShownOption(
                option.Id, option.Name.ToString(), option.Start,
                [.. option.Choices.Select(choice => new ShownChoice(choice.Value, choice.Name.ToString()))]))],
            ExtraAbout.AddressOf(manifest, game, ExtraAbout.Thumbnail),
            ExtraAbout.AddressOf(manifest, game, ExtraAbout.Image),
            ExtraAbout.AddressOf(manifest, game, ExtraAbout.Description),
            game.MinAge, game.Category, game.Private))]);
}
