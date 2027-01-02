using System.Net;
using System.Text.Json;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.People;
using GameMaster.Server.Table;

namespace GameMaster.Server.Extras;

/// <summary>Plays a game whose rules are elsewhere. It is kept with the settings: a table that restarts finds it again.</summary>
public sealed class ExtraTable : IDisposable
{
    private const int LongestRefusal = 200;
    private static readonly JsonSerializerOptions Json = CreateJson();

    private readonly SettingsStore _settings;
    private readonly TableService _table;
    private readonly PeopleStore _people;
    private readonly ExtraLibrary _library;
    private readonly ILogger<ExtraTable> _logger;
    private readonly HttpClient _http = new(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(10),
        MaxResponseContentBufferSize = 4_000_000,
    };

    /// <summary>Each move starts from the state left by the one before.</summary>
    private readonly SemaphoreSlim _turn = new(1);

    public ExtraTable(SettingsStore settings, TableService table, PeopleStore people, ExtraLibrary library, ILogger<ExtraTable> logger)
    {
        (_settings, _table, _people, _library, _logger) = (settings, table, people, library, logger);
        _table.Changed += StopWhenOver;
    }

    public event Action? Changed;

    /// <summary>Null unless the table plays such a game.</summary>
    public ExtraState? State => Match is { } match ? ExtraState.Of(match) : null;

    private ExtraMatch? Match => _settings.Read(s => s.Extra);

    public ExtraView? ViewOf(Person? person) => Match is { } match
        ? new ExtraView(match.Id, match.Step, person is not null && match.Views?.TryGetValue(person.Id, out JsonElement view) == true ? view : null)
        : null;

    /// <param name="personIds">In the order around the table.</param>
    public async Task StartAsync(IReadOnlyList<string> personIds, string packageId, string gameId, IReadOnlyDictionary<string, string> options)
    {
        ExtraGame game = _library.Require(packageId, gameId);
        ExtraPlayer[] players = [.. _people.Among(personIds).Select(person => new ExtraPlayer(person.Id, person.Name))];
        if (players.Length < game.MinPlayers || players.Length > game.MaxPlayers)
            throw new CampaignException(Texts.Say($"Il faut de {game.MinPlayers} à {game.MaxPlayers} joueurs."));
        await _turn.WaitAsync();
        try
        {
            ExtraTurn first = await AskAsync(packageId, $"games/{gameId}/start", new ExtraStart(players, game.Complete(options), Texts.Language));
            ExtraMatch match = new(
                Guid.NewGuid().ToString("N"), packageId, gameId, game.Name, game.Page, players,
                0, first.State!.Value, first.Table, first.Views, first.Finished);
            _table.LaunchBoardGame(ActiveGame.Extra, s => s.Extra = match);
        }
        finally
        {
            _turn.Release();
        }
        Changed?.Invoke();
    }

    /// <param name="matchId">A page may still show the match before.</param>
    public async Task PlayAsync(Person person, string matchId, JsonElement move)
    {
        await _turn.WaitAsync();
        try
        {
            if (Match is not { } match || match.Id != matchId)
                throw new CampaignException(Texts.Say($"La partie est finie."));
            if (!person.GameMaster && match.Players.All(player => player.Id != person.Id))
                throw new CampaignException(Texts.Say($"Tu ne joues pas cette partie."));
            ExtraTurn turn = await AskAsync(match.PackageId, $"games/{match.GameId}/play",
                new ExtraMove(match.State, match.Players, person.Id, person.GameMaster, move, Texts.Language));
            _settings.Update(s =>
            {
                // The game master may have left meanwhile.
                if (s.Extra?.Id == matchId)
                    s.Extra = match.After(turn);
            });
        }
        finally
        {
            _turn.Release();
        }
        Changed?.Invoke();
    }

    /// <summary>A file of the page of the match, or null. Nothing of whoever asks reaches the game server.</summary>
    public async Task<HttpResponseMessage?> PageAsync(string matchId, string path, CancellationToken cancellation)
    {
        string[] parts = path.Split('/');
        if (Match is not { } match || match.Id != matchId || parts.Any(part => part is "" or "." or ".." || part.Contains('\\')))
            return null;
        Uri server = await _library.ReachAsync(match.PackageId, cancellation);
        return await _http.GetAsync(new Uri(server, $"pages/{string.Join('/', parts.Select(Uri.EscapeDataString))}"), cancellation);
    }

    public void Dispose()
    {
        _table.Changed -= StopWhenOver;
        _http.Dispose();
    }

    private void StopWhenOver()
    {
        if (Match is null)
            _ = StopAsync();

        async Task StopAsync()
        {
            await _turn.WaitAsync(); // A match may be starting.
            try
            {
                if (Match is null)
                    await _library.StopAsync();
            }
            finally
            {
                _turn.Release();
            }
        }
    }

    private async Task<ExtraTurn> AskAsync<T>(string packageId, string path, T question)
    {
        Uri server = await _library.ReachAsync(packageId, CancellationToken.None);
        try
        {
            using HttpResponseMessage answer = await _http.PostAsJsonAsync(new Uri(server, path), question, Json);
            if (answer.StatusCode == HttpStatusCode.BadRequest)
            {
                string reason = (await answer.Content.ReadAsStringAsync()).Trim();
                throw new CampaignException(reason.Length is > 0 and <= LongestRefusal ? reason : Texts.Say($"Ce coup n'est pas possible."));
            }
            answer.EnsureSuccessStatusCode();
            if (await answer.Content.ReadFromJsonAsync<ExtraTurn>(Json) is { State: not null } turn)
                return turn;
            _logger.LogWarning("Le serveur de jeu {Id} a répondu sans état.", packageId);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException)
        {
            _logger.LogWarning("Le serveur de jeu {Id} a mal répondu : {Reason}", packageId, exception.Message);
        }
        throw new CampaignException(Texts.Say($"Le jeu n'a pas répondu comme prévu. Réessaie."));
    }

    private static JsonSerializerOptions CreateJson()
    {
        JsonSerializerOptions options = new(JsonSerializerDefaults.Web);
        AppJson.Configure(options);
        return options;
    }
}
