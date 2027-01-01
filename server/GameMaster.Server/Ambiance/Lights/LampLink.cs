using System.Text.Json.Nodes;
using GameMaster.Server.Ambiance.Settings;

namespace GameMaster.Server.Ambiance.Lights;

/// <summary>
/// Keeps one lamp at what the table wants. Only the last order counts, and a lamp that is
/// unplugged receives it when it comes back: nothing else ever waits for a lamp.
/// </summary>
public sealed class LampLink : IDisposable
{
    /// <summary>The state from before a game that nobody closed is of no use the next day.</summary>
    private static readonly TimeSpan BeforeLasts = TimeSpan.FromHours(24);

    private readonly SettingsStore _settings;
    private readonly Func<LightOrder> _order;
    private readonly Action _changed;
    private readonly TimeProvider _clock;
    private readonly WledClient _client;
    private readonly SemaphoreSlim _wake = new(1);
    private readonly SemaphoreSlim _oneAtATime = new(1);
    private readonly CancellationTokenSource _stop = new();
    private readonly bool _follows;

    /// <summary>The segments that show the light of the scene, or null for the whole lamp.</summary>
    private readonly int[]? _parts;

    private LightOrder? _applied;
    private long _uptime;
    private volatile bool _reachable;
    private volatile LampSegment[] _segments = [];

    public LampLink(Lamp lamp, SettingsStore settings, Func<LightOrder> order, Action changed, TimeSpan checkEvery, TimeProvider clock)
    {
        Id = lamp.Id;
        Address = lamp.Address;
        _follows = lamp.Uses.Any(use => use.Role == LightRole.Ambiance);
        _parts = lamp.Uses.Any(use => use.Segment is null) ? null : [.. lamp.Uses.Where(use => use.Role == LightRole.Ambiance).Select(use => use.Segment!.Value)];
        _settings = settings;
        _order = order;
        _changed = changed;
        _clock = clock;
        _client = new WledClient(lamp.Address);
        _ = RunAsync(checkEvery);
    }

    public string Id { get; }
    public string Address { get; }
    public bool Reachable => _reachable;
    public IReadOnlyList<LampSegment> Segments => _segments;

    /// <summary>To call when the order has changed.</summary>
    public void Wake()
    {
        if (_wake.CurrentCount == 0)
            _wake.Release();
    }

    /// <param name="segment">Null for the whole lamp.</param>
    public async Task BlinkAsync(int? segment)
    {
        await _oneAtATime.WaitAsync(_stop.Token);
        try
        {
            await _client.BlinkAsync(segment is { } one ? [one] : null, _stop.Token);
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    /// <summary>Stops following the orders, and leaves the lamp as it was before the game.</summary>
    public async Task LeaveAsync()
    {
        _stop.Cancel();
        await _oneAtATime.WaitAsync();
        try
        {
            if (Before is { } before)
                await _client.RestoreAsync(before, _parts, CancellationToken.None);
        }
        catch (Exception exception) when (IsNoAnswer(exception))
        {
            // It is unplugged: nothing to give back.
        }
        finally
        {
            Remember(null);
            _oneAtATime.Release();
        }
    }

    public void Dispose() => _stop.Cancel();

    private JsonObject? Before =>
        _settings.Read(s => s.Lamps.Find(lamp => lamp.Id == Id)) is { Before: { } state, BeforeAt: { } at } && _clock.GetUtcNow() - at < BeforeLasts
            ? JsonNode.Parse(state)?.AsObject()
            : null;

    private static bool IsNoAnswer(Exception exception) => exception is HttpRequestException or OperationCanceledException or IOException;

    private async Task RunAsync(TimeSpan checkEvery)
    {
        bool check = true;
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                check = !await _wake.WaitAsync(checkEvery, _stop.Token) || check;
                await _oneAtATime.WaitAsync(_stop.Token);
                try
                {
                    LampSegment[] segments = _segments;
                    await FollowAsync(_order(), check, _stop.Token);
                    Tell(true, !segments.SequenceEqual(_segments));
                    check = false;
                }
                finally
                {
                    _oneAtATime.Release();
                }
            }
            catch (Exception exception) when (IsNoAnswer(exception))
            {
                _applied = null;
                check = true;
                if (!_stop.IsCancellationRequested)
                    Tell(false);
            }
        }
    }

    /// <param name="check">Whether to make sure that it is still there.</param>
    private async Task FollowAsync(LightOrder order, bool check, CancellationToken cancellation)
    {
        if (!check && _applied is { Light: { } shown, Playing: true, On: true }
            && order.Brightness != _applied.Brightness && order == _applied with { Brightness = order.Brightness })
        {
            await _client.SetBrightnessAsync(shown, order.Brightness, _parts, cancellation);
            _applied = order;
            return;
        }
        if (!check && order == _applied)
            return;

        WledStatus status = await _client.ReadAsync(cancellation);
        if (status.Id != Id)
            throw new HttpRequestException("Another lamp has taken its address.");
        if (status.Uptime < _uptime)
            _applied = null; // Unplugged for a moment: it has started again as it likes.
        _uptime = status.Uptime;
        _segments = status.Segments;
        if (order == _applied || !_follows)
            return;

        if (order.Playing && (order.Light is not null || !order.On))
        {
            if (Before is null)
                Remember(status.State.ToJsonString());
            if (order.On)
                await _client.ShowAsync(order.Light!, order.Brightness, status, _parts, cancellation);
            else
                await _client.SwitchOffAsync(status, _parts, cancellation);
        }
        else if (Before is { } before)
        {
            await _client.RestoreAsync(before, _parts, cancellation);
            if (!order.Playing)
                Remember(null);
        }
        _applied = order;
    }

    private void Remember(string? before) => _settings.Update(s =>
    {
        int index = s.Lamps.FindIndex(lamp => lamp.Id == Id);
        if (index >= 0)
            s.Lamps[index] = s.Lamps[index] with { Before = before, BeforeAt = before is null ? null : _clock.GetUtcNow() };
    });

    private void Tell(bool reachable, bool otherSegments = false)
    {
        if (_reachable == reachable && !otherSegments)
            return;
        _reachable = reachable;
        _changed();
    }
}
