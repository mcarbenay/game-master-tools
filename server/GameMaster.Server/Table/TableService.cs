using System.Net;
using System.Text.Json;
using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Lights;
using GameMaster.Server.Ambiance.Scenes;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Teams;
using GameMaster.Server.Yams;

namespace GameMaster.Server.Table;

/// <summary>Knows the installed campaigns and the one being played, and installs new ones.</summary>
public sealed class TableService(
    SettingsStore settings,
    CampaignFolder folder,
    SoundLibrary library,
    SceneStore scenes,
    AudioService audio,
    LightService lights,
    TeamStore teams,
    Journal journal,
    IHostApplicationLifetime lifetime,
    TimeProvider clock,
    ILogger<TableService> logger)
{
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Stalled = TimeSpan.FromSeconds(60);
    private const long ProgressStep = 2_000_000;

    private readonly HttpClient _http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private readonly SemaphoreSlim _installing = new(1);
    private readonly Lock _lock = new();
    private readonly Dictionary<string, CampaignContent> _campaigns = [];
    private Installing? _progress;

    public event Action? Changed;

    public TableStatus Status
    {
        get
        {
            (ActiveGame? active, string? workshop, Dictionary<string, DateTimeOffset> sent) =
                settings.Read(s => (s.Active, s.Workshop, new Dictionary<string, DateTimeOffset>(s.SentTeams)));
            TeamSummary[] known = teams.Read(all => all.Values
                .OrderBy(team => team.Name, StringComparer.OrdinalIgnoreCase)
                .Select(team => new TeamSummary(
                    team.Id,
                    team.Name,
                    team.Game,
                    [.. team.Characters.Select(one => new CharacterSummary(one.Id, one.Name, teams.PlayersOf(one), ShownMedia.Of(team, one)))],
                    [.. team.Campaigns.Select(run => new RunSummary(run.Key, run.Value.Name, run.Value.SessionId, run.Value.LastPlayed))],
                    team.Campaigns.Values.Max(run => run.LastPlayed),
                    sent.TryGetValue(team.Id, out DateTimeOffset at) && at == team.UpdatedAt ? at : null,
                    ShownMedia.Of(team)))
                .ToArray());
            lock (_lock)
            {
                return new TableStatus(
                    active,
                    [.. _campaigns.Values
                        .OrderBy(content => content.Campaign.Name, StringComparer.OrdinalIgnoreCase)
                        .Select(content => new InstalledCampaign(
                            content.Campaign.Id,
                            content.Campaign.Name,
                            GameOf(content),
                            content.ExportedAt,
                            [.. content.Sessions.OrderBy(s => s.Position).Select(s => new InstalledSession(s.Id, s.Name))],
                            content.System?.Name))],
                    _progress,
                    workshop,
                    known);
            }
        }
    }

    /// <summary>The texts of the campaign being played. Empty when the table plays on its own.</summary>
    public Story Story =>
        settings.Read(s => s.Active) is { CampaignId: { } id } active ? Story.Of(Require(id), active.SessionId) : Story.None;

    /// <summary>The campaign being played, or null when the table plays on its own.</summary>
    public CampaignContent? Playing => settings.Read(s => s.Active)?.CampaignId is { } id ? Require(id) : null;

    /// <summary>To call before anything plays: a table that restarts finds its game again.</summary>
    public async Task StartAsync()
    {
        foreach (CampaignContent content in await folder.LoadAllAsync())
            _campaigns[content.Campaign.Id] = content;
        if (settings.Read(s => s.Active) is { CampaignId: { } id } && !_campaigns.ContainsKey(id))
            settings.Update(s => s.Active = null);
        TeamMigration.Run(settings, teams, _campaigns);
        teams.Changed += () => Changed?.Invoke();
        ShowActive();
    }

    /// <param name="teamId">Null for the team that plays this campaign, or else this game. Without any, a first one is created.</param>
    public void Launch(string? campaignId, string? sessionId, string? teamId = null)
    {
        if (campaignId is not null)
        {
            CampaignContent content = Require(campaignId);
            if (sessionId is not null && content.Sessions.All(session => session.Id != sessionId))
                throw new CampaignException(Texts.Say($"Cette session n'existe plus."));
            if (teamId is not null && !teams.Read(all => all.ContainsKey(teamId)))
                throw TeamStore.Gone();
            teamId ??= TeamFor(content) ?? teams.Create("", GameOf(content));
        }
        audio.LeaveScenes();
        lights.LeaveScenes(playing: true);
        settings.Update(s =>
        {
            s.Active = new ActiveGame(campaignId, sessionId, campaignId is null ? null : teamId);
            s.Yams = null;
        });
        if (campaignId is not null)
        {
            CampaignContent content = Require(campaignId);
            teams.Update(teamId!, team =>
            {
                CampaignRun run = team.RunOf(content);
                run.SessionId = sessionId;
                run.LastPlayed = clock.GetUtcNow();
                if (team.Characters.Count == 0)
                    team.Game = GameOf(content);
            });
            journal.Begin(content, sessionId);
        }
        ShowActive();
    }

    public void LaunchYams(YamsMatch match)
    {
        audio.LeaveScenes();
        lights.LeaveScenes(playing: false);
        settings.Update(s =>
        {
            s.Active = new ActiveGame(null, null, BoardGame: ActiveGame.Yams);
            s.Yams = match;
        });
        ShowActive();
    }

    public void Close()
    {
        audio.LeaveScenes();
        lights.LeaveScenes(playing: false);
        settings.Update(s =>
        {
            s.Active = null;
            s.Yams = null;
        });
        ShowActive();
    }

    public void Delete(string campaignId)
    {
        Require(campaignId);
        if (settings.Read(s => s.Active)?.CampaignId == campaignId)
            throw new CampaignException(Texts.Say($"Cette campagne est en cours. Quitte-la d'abord."));
        folder.Delete(campaignId);
        lock (_lock)
            _campaigns.Remove(campaignId);
        Changed?.Invoke();
    }

    /// <summary>With its characters and its journal, for good.</summary>
    public void DeleteTeam(string teamId)
    {
        if (settings.Read(s => s.Active)?.TeamId == teamId)
            throw new CampaignException(Texts.Say($"Cette équipe est en train de jouer. Quitte d'abord la partie."));
        teams.Delete(teamId);
        settings.Update(s => s.SentTeams.Remove(teamId));
    }

    /// <summary>To call when the workshop has received a team.</summary>
    public void RefreshTeams() => Changed?.Invoke();

    public void SetWorkshop(string address)
    {
        string text = address.Trim().TrimEnd('/');
        if (text.Length > 0 && !text.Contains("://", StringComparison.Ordinal))
            text = $"http://{text}";
        if (text.Length > 0 && !(Uri.TryCreate(text, UriKind.Absolute, out Uri? uri) && uri.Scheme is "http" or "https"))
            throw new CampaignException(Texts.Say($"Cette adresse n'est pas valable. Exemple : 192.168.1.20:5090"));
        settings.Update(s => s.Workshop = text.Length > 0 ? text : null);
        Changed?.Invoke();
    }

    public async Task<IReadOnlyList<WorkshopCampaign>> ListWorkshopAsync()
    {
        using CancellationTokenSource timeout = new(AnswerTimeout);
        try
        {
            using HttpResponseMessage response = await AskWorkshopAsync("", timeout.Token);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<List<WorkshopCampaign>>(timeout.Token) ?? [];
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException)
        {
            logger.LogInformation("L'atelier ne répond pas : {Reason}", exception.Message);
            throw new CampaignException(Texts.Say($"L'atelier ne répond pas. Vérifie son adresse et qu'il est allumé."));
        }
    }

    /// <summary>Fetches the campaign from the workshop, then installs it.</summary>
    public Task<InstallResult> InstallFromWorkshopAsync(string campaignId, string name)
    {
        if (!CampaignContent.IsIdentifier(campaignId))
            throw new CampaignException(Texts.Say($"Cette campagne n'existe pas."));
        return InstallAsync(name, async (target, stalled) =>
        {
            using HttpResponseMessage response = await AskWorkshopAsync($"/{campaignId}/export", stalled.Token);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "application/zip")
                throw new CampaignException(Texts.Say($"L'atelier ne sait pas envoyer cette campagne. Il faut peut-être le mettre à jour."));
            await using Stream content = await response.Content.ReadAsStreamAsync(stalled.Token);
            await ReceiveAsync(content, target, name, stalled);
        }, lifetime.ApplicationStopping);
    }

    /// <summary>Installs a file sent by a screen or by the workshop.</summary>
    public Task<InstallResult> InstallAsync(Stream body, CancellationToken cancellation) =>
        InstallAsync(null, (target, stalled) => ReceiveAsync(body, target, null, stalled), cancellation);

    private async Task<InstallResult> InstallAsync(
        string? name, Func<string, CancellationTokenSource, Task> receive, CancellationToken cancellation)
    {
        if (!await _installing.WaitAsync(0, cancellation))
            throw new CampaignException(Texts.Say($"Une autre installation est en cours. Attends qu'elle se termine."));
        string file = folder.NewWorkPath();
        try
        {
            Report(new Installing(name, 0, Unpacking: false));
            using (CancellationTokenSource stalled = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                stalled.CancelAfter(Stalled);
                await receive(file, stalled);
            }
            Report(new Installing(name, new FileInfo(file).Length, Unpacking: true));
            // A screen that goes to sleep must not stop it halfway.
            (CampaignContent content, int missing) = await folder.InstallAsync(file, lifetime.ApplicationStopping);
            string id = content.Campaign.Id;
            lock (_lock)
                _campaigns[id] = content;
            if (settings.Read(s => s.Active)?.CampaignId == id)
                ShowActive();
            return new InstallResult(id, content.Campaign.Name, missing);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException
            or HttpIOException or BadHttpRequestException)
        {
            throw new CampaignException(Texts.Say($"Le transfert s'est arrêté en route. Réessaie."));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Installation impossible");
            throw new CampaignException(Texts.Say($"Impossible d'écrire la campagne. Vérifie qu'il reste de la place sur la table."));
        }
        finally
        {
            CampaignFolder.Remove(file);
            _installing.Release();
            Report(null);
        }
    }

    private async Task ReceiveAsync(Stream source, string target, string? name, CancellationTokenSource stalled)
    {
        await using FileStream file = File.Create(target);
        byte[] buffer = new byte[128 * 1024];
        long received = 0;
        long reported = 0;
        int count;
        while ((count = await source.ReadAsync(buffer, stalled.Token)) > 0)
        {
            stalled.CancelAfter(Stalled);
            await file.WriteAsync(buffer.AsMemory(0, count), stalled.Token);
            received += count;
            if (received - reported < ProgressStep)
                continue;
            reported = received;
            Report(new Installing(name, received, Unpacking: false));
        }
    }

    /// <summary>Gives the ambiance module the scenes and sounds of what is being played.</summary>
    private void ShowActive()
    {
        ActiveGame? active = settings.Read(s => s.Active);
        CampaignContent? content = active?.CampaignId is { } id ? Require(id) : null;
        library.ShowCampaign(content is null
            ? []
            : CampaignAmbiance.SoundsOf(content, media => folder.MediaPath(content.Campaign.Id, media)));
        scenes.ShowCampaign(content is null ? null : CampaignAmbiance.ScenesOf(content, active!.SessionId));
        Changed?.Invoke();
    }

    /// <summary>The pack decides. A campaign prepared before the packs only says its game.</summary>
    public static string GameOf(CampaignContent content) => content.System?.Id ?? content.Campaign.Game;

    private string? TeamFor(CampaignContent content) => teams.Read(all => all.Values
        .OrderByDescending(team => team.Campaigns.GetValueOrDefault(content.Campaign.Id)?.LastPlayed)
        .FirstOrDefault(team => team.Campaigns.ContainsKey(content.Campaign.Id) || team.Game == GameOf(content))?.Id);

    private CampaignContent Require(string campaignId)
    {
        lock (_lock)
        {
            return _campaigns.GetValueOrDefault(campaignId)
                ?? throw new CampaignException(Texts.Say($"Cette campagne n'est plus sur la table."));
        }
    }

    /// <summary>What a scene of the campaign being played shows to everyone, or null for a mere ambiance.</summary>
    public (string Title, string? ImagePath)? PictureOf(string sceneId)
    {
        if (Playing is not { } content || content.Scenes.FirstOrDefault(scene => scene.Id == sceneId) is not { } scene)
            return null;
        return (scene.Name, ImagePath(content, scene.ImageId));
    }

    /// <summary>A picture of an entry of the campaign being played. Its title is empty when the players do not know the name.</summary>
    public (string Title, string ImagePath)? PictureOfEntry(string entryId, string mediaId) =>
        Playing is { } content
        && content.Lore?.FirstOrDefault(entry => entry.Id == entryId) is { ImageIds: { } images } entry
        && images.Contains(mediaId)
        && ImagePath(content, mediaId) is { } path
            ? (entry.KnownToPlayers ? entry.Name : "", path)
            : null;

    /// <summary>The file of a picture of the campaign, or null when it is missing.</summary>
    public string? ImagePath(CampaignContent content, string? imageId)
    {
        string? path = content.Medias.FirstOrDefault(media => media.Id == imageId && media.Kind == "image") is { } image
            ? folder.MediaPath(content.Campaign.Id, image)
            : null;
        return File.Exists(path) ? path : null;
    }

    private async Task<HttpResponseMessage> AskWorkshopAsync(string path, CancellationToken cancellation)
    {
        string workshop = settings.Read(s => s.Workshop)
            ?? throw new CampaignException(Texts.Say($"Indique d'abord l'adresse de l'atelier."));
        HttpResponseMessage response = await GetAsync("campaigns");
        if (response.StatusCode != HttpStatusCode.NotFound)
            return response;
        response.Dispose();
        return await GetAsync("campagnes"); // A workshop not updated since its addresses were in French.

        Task<HttpResponseMessage> GetAsync(string list) =>
            _http.GetAsync($"{workshop}/api/{list}{path}", HttpCompletionOption.ResponseHeadersRead, cancellation);
    }

    private void Report(Installing? progress)
    {
        lock (_lock)
            _progress = progress;
        Changed?.Invoke();
    }
}
