using System.Net;
using System.Net.Http.Headers;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Table;

namespace GameMaster.Server.Teams;

/// <summary>Gives the workshop a copy of each team, once what happens to it has settled.</summary>
public sealed class TeamSender(
    SettingsStore settings, TeamStore teams, TableService table, TimeProvider clock, ILogger<TeamSender> logger) : BackgroundService
{
    private static readonly TimeSpan Check = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(30);

    /// <summary>The workshop may be switched off for days.</summary>
    private static readonly TimeSpan AfterFailure = TimeSpan.FromMinutes(5);

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>Sends a team now.</summary>
    public async Task SendAsync(string teamId, CancellationToken cancellation)
    {
        string workshop = settings.Read(s => s.Workshop)
            ?? throw new CampaignException(Texts.Say($"Indique d'abord l'adresse de l'atelier."));
        DateTimeOffset version = teams.Read(all => (all.GetValueOrDefault(teamId) ?? throw TeamStore.Gone()).UpdatedAt);
        using ByteArrayContent content = new(teams.Export(teamId).Content);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        try
        {
            using HttpResponseMessage response = await _http.PostAsync($"{workshop}/api/teams", content, cancellation);
            if (response.StatusCode == HttpStatusCode.Conflict)
                throw new CampaignException(Texts.Say($"L'atelier a une copie plus récente de cette équipe, venue d'une autre table. Il l'a gardée."));
            if (!response.IsSuccessStatusCode)
                throw new CampaignException(Texts.Say($"L'atelier ne sait pas recevoir les équipes. Il faut peut-être le mettre à jour."));
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellation.IsCancellationRequested)
        {
            throw new CampaignException(Texts.Say($"L'atelier ne répond pas. Vérifie son adresse et qu'il est allumé."));
        }
        settings.Update(s => s.SentTeams[teamId] = version);
        table.RefreshTeams();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(Check, clock);
        DateTimeOffset notBefore = default;
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                DateTimeOffset now = clock.GetUtcNow();
                if (now < notBefore || settings.Read(s => s.Workshop) is null)
                    continue;
                Dictionary<string, DateTimeOffset> sent = settings.Read(s => new Dictionary<string, DateTimeOffset>(s.SentTeams));
                string[] waiting = teams.Read(all => all.Values
                    .Where(team => now - team.UpdatedAt > Quiet && (!sent.TryGetValue(team.Id, out DateTimeOffset at) || at != team.UpdatedAt))
                    .Select(team => team.Id).ToArray());
                foreach (string id in waiting)
                {
                    try
                    {
                        await SendAsync(id, stoppingToken);
                    }
                    catch (CampaignException refusal)
                    {
                        logger.LogInformation("Équipe pas envoyée à l'atelier : {Reason}", refusal.Message);
                        notBefore = now + AfterFailure;
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    public override void Dispose()
    {
        _http.Dispose();
        base.Dispose();
    }
}
