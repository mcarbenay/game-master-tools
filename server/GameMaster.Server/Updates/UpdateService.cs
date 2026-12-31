using System.Reflection;
using System.Text.Json;

namespace GameMaster.Server.Updates;

public enum UpdateStep { Idle, Checking, Downloading, Installing, Restarting }

public enum UpdateProblem { Unreachable, Damaged, Failed }

/// <param name="Current">The running version.</param>
/// <param name="Supported">False when the application was not installed by the installer.</param>
/// <param name="Available">A newer version, or null.</param>
/// <param name="Progress">Share of the download done, from 0 to 1.</param>
/// <param name="RolledBack">The version that did not start, replaced by the previous one.</param>
public sealed record UpdateStatus(
    string Current,
    bool Supported,
    string? Available,
    UpdateStep Step,
    float Progress,
    UpdateProblem? Problem,
    DateTimeOffset? CheckedAt,
    string? RolledBack);

/// <summary>Looks for new versions on GitHub. Installs one only when asked.</summary>
public sealed class UpdateService(
    IConfiguration configuration,
    IHostApplicationLifetime lifetime,
    ILogger<UpdateService> logger) : BackgroundService
{
    private const string LatestRelease = "https://api.github.com/repos/viginti-app/game-master-tools/releases/latest";
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(12);
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan StalledDownload = TimeSpan.FromSeconds(60);

    private readonly HttpClient _http = CreateClient();
    private readonly string _source = configuration["versions"] ?? LatestRelease;
    private readonly string? _root = configuration["installation"];
    private readonly Version _current = CurrentVersion();
    private readonly Lock _lock = new();

    private Release? _available;
    private UpdateStep _step = UpdateStep.Idle;
    private UpdateProblem? _problem;
    private DateTimeOffset? _checkedAt;
    private float _progress;

    public UpdateStatus Status
    {
        get
        {
            string? rolledBack = _root is null ? null : new Installation(_root).FailedVersion;
            lock (_lock)
            {
                return new UpdateStatus(_current.ToString(), _root is not null, _available?.Version.ToString(),
                    _step, _progress, _problem, _checkedAt, rolledBack);
            }
        }
    }

    public async Task CheckAsync(CancellationToken cancellation)
    {
        if (_root is null || !TryBegin(UpdateStep.Checking))
            return;
        UpdateProblem? problem = null;
        try
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(AnswerTimeout);
            using HttpResponseMessage response = await _http.GetAsync(_source, timeout.Token);
            Release? release = null;
            // No release published yet is not a problem.
            if (response.StatusCode != System.Net.HttpStatusCode.NotFound)
            {
                response.EnsureSuccessStatusCode();
                using JsonDocument answer = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
                release = Release.Parse(answer.RootElement);
            }
            lock (_lock)
            {
                _available = release?.Version > _current ? release : null;
                _checkedAt = DateTimeOffset.UtcNow;
            }
        }
        catch (Exception exception) when (!cancellation.IsCancellationRequested)
        {
            // Playing without Internet is normal.
            logger.LogInformation("Pas de réponse sur les nouvelles versions : {Message}", exception.Message);
            problem = UpdateProblem.Unreachable;
        }
        finally
        {
            End(problem);
        }
    }

    /// <summary>Starts the installation and returns at once: the status tells the rest.</summary>
    public bool TryInstall()
    {
        Release? release;
        lock (_lock)
            release = _available;
        if (_root is null || release is null || !TryBegin(UpdateStep.Downloading))
            return false;
        _ = Task.Run(() => InstallAsync(_root, release, lifetime.ApplicationStopping));
        return true;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(CheckInterval);
        do
            await CheckAsync(stoppingToken);
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task InstallAsync(string root, Release release, CancellationToken cancellation)
    {
        string archive = Path.Combine(root, "telechargement.tar.gz");
        try
        {
            await DownloadAsync(release, archive, cancellation);
            SetStep(UpdateStep.Installing);
            await new Installation(root).PrepareAsync(release, archive, cancellation);
            File.Delete(archive);

            logger.LogInformation("Version {Version} prête, redémarrage.", release.Version);
            SetStep(UpdateStep.Restarting);
            Environment.ExitCode = Installation.RestartExitCode;
            lifetime.StopApplication();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "La version {Version} n'a pas pu être installée.", release.Version);
            End(exception switch
            {
                HttpRequestException or OperationCanceledException => UpdateProblem.Unreachable,
                InvalidDataException => UpdateProblem.Damaged,
                _ => UpdateProblem.Failed,
            });
        }
    }

    private async Task DownloadAsync(Release release, string archive, CancellationToken cancellation)
    {
        using CancellationTokenSource stalled = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        stalled.CancelAfter(StalledDownload);
        using HttpResponseMessage response =
            await _http.GetAsync(release.Archive, HttpCompletionOption.ResponseHeadersRead, stalled.Token);
        response.EnsureSuccessStatusCode();

        await using Stream content = await response.Content.ReadAsStreamAsync(stalled.Token);
        await using FileStream file = File.Create(archive);
        byte[] buffer = new byte[128 * 1024];
        long received = 0;
        while (true)
        {
            int count;
            try
            {
                count = await content.ReadAsync(buffer, stalled.Token);
            }
            catch (IOException exception)
            {
                throw new HttpRequestException("The download was interrupted.", exception);
            }
            if (count == 0)
                return;
            stalled.CancelAfter(StalledDownload);
            await file.WriteAsync(buffer.AsMemory(0, count), cancellation);
            received += count;
            lock (_lock)
                _progress = release.Size > 0 ? Math.Min(1f, (float)received / release.Size) : 0;
        }
    }

    private bool TryBegin(UpdateStep step)
    {
        lock (_lock)
        {
            if (_step != UpdateStep.Idle)
                return false;
            _step = step;
            _progress = 0;
            _problem = null;
            return true;
        }
    }

    private void SetStep(UpdateStep step)
    {
        lock (_lock)
            _step = step;
    }

    private void End(UpdateProblem? problem)
    {
        lock (_lock)
        {
            _step = UpdateStep.Idle;
            _problem = problem;
        }
    }

    private static Version CurrentVersion()
    {
        string? text = typeof(UpdateService).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+', '-')[0];
        return Release.TryParseVersion(text, out Version? version) ? version : new Version(0, 0, 0);
    }

    private static HttpClient CreateClient()
    {
        // The timeouts are set for each step: a slow download must be able to finish.
        HttpClient client = new() { Timeout = Timeout.InfiniteTimeSpan };
        // GitHub refuses requests without a user agent.
        client.DefaultRequestHeaders.UserAgent.ParseAdd("game-master-tools");
        return client;
    }
}
