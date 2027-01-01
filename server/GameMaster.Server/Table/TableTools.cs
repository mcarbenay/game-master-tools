using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Teams;

namespace GameMaster.Server.Table;

/// <param name="Total">Seconds it was given.</param>
/// <param name="Left">Seconds, negative once the time is up. Screens count from there: they do not all have the right time.</param>
/// <param name="Shown">Whether the players see it.</param>
public sealed record TimerState(int Total, double Left, bool Running, bool Shown);

/// <summary>For the game master.</summary>
/// <param name="Counters">Null when no team plays: there is nowhere to keep them.</param>
public sealed record ToolsState(TimerState? Timer, IReadOnlyList<Counter>? Counters);

/// <summary>A timer, and counters of anything: an alarm that rises, days that pass.</summary>
public sealed class TableTools : IDisposable
{
    public const int MaxSeconds = 24 * 60 * 60;
    public const int MaxCounters = 12;
    public const int MaxValue = 9999;
    public const int MaxName = 40;

    private readonly SettingsStore _settings;
    private readonly TeamStore _teams;
    private readonly TableService _table;
    private readonly TimeProvider _clock;
    private readonly Lock _lock = new();
    private ActiveGame? _game;
    private Countdown? _timer;

    public TableTools(SettingsStore settings, TeamStore teams, TableService table, TimeProvider clock)
    {
        _settings = settings;
        _teams = teams;
        _table = table;
        _clock = clock;
        _game = table.Status.Active;
        _table.Changed += OnTableChanged;
    }

    public event Action? Changed;

    public ToolsState State => new(Timer, Counters);

    public TimerState? Timer
    {
        get
        {
            lock (_lock)
                return _timer is { } timer ? new TimerState(timer.Total, LeftOf(timer), timer.Since is not null, timer.Shown) : null;
        }
    }

    public IReadOnlyList<Counter>? Counters => TeamId is { } id && _table.Playing is { } content
        ? _teams.Read(all => all.GetValueOrDefault(id) is { } team
            ? team.Campaigns.GetValueOrDefault(content.Campaign.Id)?.Counters.ToArray() ?? []
            : null)
        : null;

    private string? TeamId => _settings.Read(s => s.Active)?.TeamId;

    public void StartTimer(int seconds, bool shown)
    {
        int total = Math.Clamp(seconds, 1, MaxSeconds);
        ChangeTimer(_ => new Countdown(total, total, _clock.GetUtcNow(), shown));
    }

    public void PauseTimer(bool paused) => ChangeTimer(timer =>
        timer is null || paused == timer.Since is null ? timer : timer with { Left = LeftOf(timer), Since = paused ? null : _clock.GetUtcNow() });

    /// <summary>Once the time is up, it starts again with these seconds.</summary>
    public void AddTime(int seconds) => ChangeTimer(timer =>
    {
        if (timer is null)
            return null;
        double left = Math.Clamp(Math.Max(0, LeftOf(timer)) + seconds, 0, MaxSeconds);
        return timer with { Left = left, Total = Math.Max(timer.Total, (int)Math.Ceiling(left)), Since = timer.Since is null ? null : _clock.GetUtcNow() };
    });

    public void ShowTimer(bool shown) => ChangeTimer(timer => timer is null ? null : timer with { Shown = shown });

    public void StopTimer() => ChangeTimer(_ => null);

    /// <summary>Hidden from the players until the game master decides otherwise.</summary>
    public void AddCounter(string name)
    {
        string kept = NameOf(name);
        ChangeCounters(counters =>
        {
            if (counters.Count >= MaxCounters)
                throw new CampaignException(Texts.Say($"Il y a déjà {MaxCounters} compteurs. Retires-en un d'abord."));
            counters.Add(new Counter(Guid.NewGuid().ToString("N"), kept, 0, false));
        });
    }

    public void SetCounter(string id, int value) => ChangeCounter(id, counter => counter with { Value = Math.Clamp(value, 0, MaxValue) });

    public void ShowCounter(string id, bool shown) => ChangeCounter(id, counter => counter with { Shown = shown });

    public void RemoveCounter(string id) => ChangeCounters(counters => counters.RemoveAll(counter => counter.Id == id));

    public void Dispose() => _table.Changed -= OnTableChanged;

    private static string NameOf(string name) => name.Trim() is { Length: > 0 and <= MaxName } kept
        ? kept
        : throw new CampaignException(Texts.Say($"Le nom d'un compteur a entre 1 et {MaxName} caractères."));

    private double LeftOf(Countdown timer) => timer.Left - (timer.Since is { } since ? (_clock.GetUtcNow() - since).TotalSeconds : 0);

    private void ChangeTimer(Func<Countdown?, Countdown?> change)
    {
        lock (_lock)
            _timer = change(_timer);
        Changed?.Invoke();
    }

    private void ChangeCounter(string id, Func<Counter, Counter> change) => ChangeCounters(counters =>
    {
        int index = counters.FindIndex(counter => counter.Id == id);
        if (index < 0)
            throw new CampaignException(Texts.Say($"Ce compteur n'existe plus."));
        counters[index] = change(counters[index]);
    });

    private void ChangeCounters(Action<List<Counter>> change)
    {
        if (TeamId is not { } id || _table.Playing is not { } content)
            throw new CampaignException(Texts.Say($"Aucune équipe ne joue en ce moment."));
        _teams.Update(id, team => change(team.RunOf(content).Counters));
        Changed?.Invoke();
    }

    private void OnTableChanged()
    {
        ActiveGame? game = _table.Status.Active;
        lock (_lock)
        {
            if (game == _game)
                return;
            _game = game;
            _timer = null;
        }
        Changed?.Invoke();
    }

    /// <param name="Left">When it started, or when it stopped.</param>
    /// <param name="Since">Null during a pause.</param>
    private sealed record Countdown(int Total, double Left, DateTimeOffset? Since, bool Shown);
}
