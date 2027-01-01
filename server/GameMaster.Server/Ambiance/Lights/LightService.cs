using System.Text.RegularExpressions;
using GameMaster.Server.Ambiance.Settings;

namespace GameMaster.Server.Ambiance.Lights;

/// <summary>The lamps of the table: they all show the light of the scene.</summary>
public sealed partial class LightService(SettingsStore settings, ILampFinder finder, TimeProvider clock, ILogger<LightService> logger) : IHostedService, IDisposable
{
    public const int MaxLamps = 20;
    private const int MaxSegments = 64;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, LampLink> _links = [];
    private bool _playing = settings.Read(s => s.Active) is not null;
    private SceneLight? _light;
    private bool _on = true;

    public event Action? Changed;

    /// <summary>How often a lamp is asked whether it is still there.</summary>
    public TimeSpan CheckEvery { get; init; } = TimeSpan.FromSeconds(5);

    public LightsState State
    {
        get
        {
            (Lamp[] lamps, float brightness) = settings.Read(s => (s.Lamps.ToArray(), s.LightBrightness));
            lock (_lock)
            {
                return new LightsState(
                    [.. lamps.Select(lamp => StateOf(lamp, _links.GetValueOrDefault(lamp.Id)))],
                    _light,
                    _on,
                    brightness);
            }
        }
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (Lamp lamp in settings.Read(s => s.Lamps.ToArray()))
            Open(lamp);
        return Task.CompletedTask;
    }

    /// <summary>The lamps stay as they are: the table may only be restarting.</summary>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        Dispose();
        return Task.CompletedTask;
    }

    /// <param name="light">Null leaves the lamps as they are.</param>
    public void Show(SceneLight? light)
    {
        if (light is not null)
            Change(() => _light = light);
    }

    /// <summary>The lamps go back to what they showed before the game.</summary>
    /// <param name="playing">Whether another game begins.</param>
    public void LeaveScenes(bool playing) => Change(() =>
    {
        _playing = playing;
        _light = null;
        _on = true;
    });

    public void Switch(bool on) => Change(() => _on = on);

    public void SetBrightness(float brightness)
    {
        settings.Update(s => s.LightBrightness = float.IsFinite(brightness) ? Math.Clamp(brightness, 0f, 1f) : 0f);
        Change(() => { });
    }

    /// <summary>The lamps of the house that are not at the table yet.</summary>
    public async Task<IReadOnlyList<FoundLamp>> SearchAsync(CancellationToken cancellation)
    {
        IReadOnlyList<string> addresses = await finder.SearchAsync(cancellation);
        WledStatus?[] answers = await Task.WhenAll(addresses.Select(async address =>
        {
            try
            {
                return await new WledClient(address).ReadAsync(cancellation);
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellation.IsCancellationRequested)
            {
                return null;
            }
        }));
        List<FoundLamp> found = [];
        foreach ((string address, WledStatus? status) in addresses.Zip(answers).Where(one => one.Second is not null).DistinctBy(one => one.Second!.Id))
        {
            Lamp? known = settings.Read(s => s.Lamps.Find(lamp => lamp.Id == status!.Id));
            if (known is null)
                found.Add(new FoundLamp(status!.Name, address));
            else if (known.Address != address && !IsReachable(known.Id))
                Keep(status!, address); // The router has given it another address.
        }
        return found;
    }

    public async Task AddAsync(string address, CancellationToken cancellation)
    {
        string kept = address.Trim();
        if (kept.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            kept = kept["http://".Length..];
        kept = kept.TrimEnd('/');
        if (!AddressFormat().IsMatch(kept))
            throw new ArgumentException(Texts.Say($"Écris l'adresse comme 192.168.1.50 ou wled-table.local."));
        WledStatus status;
        try
        {
            status = await new WledClient(kept).ReadAsync(cancellation);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            logger.LogInformation("Pas de WLED à {Address} : {Reason}", kept, exception.Message);
            throw new ArgumentException(Texts.Say($"Aucun WLED ne répond à cette adresse."));
        }
        if (settings.Read(s => s.Lamps.Count >= MaxLamps && s.Lamps.All(lamp => lamp.Id != status.Id)))
            throw new ArgumentException(Texts.Say($"Il y a déjà {MaxLamps} lampes. Retires-en une d'abord."));
        Keep(status, kept);
    }

    public async Task RemoveAsync(string id)
    {
        LampLink? link;
        lock (_lock)
            _links.Remove(id, out link);
        if (link is not null)
            await link.LeaveAsync();
        settings.Update(s => s.Lamps.RemoveAll(lamp => lamp.Id == id));
        Changed?.Invoke();
    }

    /// <summary>The former uses give back what they took, then the new ones follow the scene.</summary>
    public async Task SetUsesAsync(string id, IReadOnlyList<LampUse> uses)
    {
        if (uses.Count > MaxSegments
            || uses.Any(use => use.Segment is < 0 or >= MaxSegments)
            || uses.DistinctBy(use => use.Segment).Count() != uses.Count
            || (uses.Count > 1 && uses.Any(use => use.Segment is null)))
            throw new ArgumentException(Texts.Say($"Ces rôles ne vont pas ensemble."));
        LampLink? link;
        lock (_lock)
            _links.Remove(id, out link);
        if (link is not null)
            await link.LeaveAsync();
        Lamp? lamp = null;
        settings.Update(s =>
        {
            int index = s.Lamps.FindIndex(one => one.Id == id);
            if (index >= 0)
                s.Lamps[index] = lamp = s.Lamps[index] with { Uses = [.. uses] };
        });
        if (lamp is not null)
            Open(lamp);
        Changed?.Invoke();
    }

    /// <param name="segment">Null for the whole lamp.</param>
    public async Task BlinkAsync(string id, int? segment = null)
    {
        LampLink? link;
        lock (_lock)
            link = _links.GetValueOrDefault(id);
        try
        {
            if (link is not null)
                await link.BlinkAsync(segment);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            throw new ArgumentException(Texts.Say($"Cette lampe ne répond pas."));
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            foreach (LampLink link in _links.Values)
                link.Dispose();
            _links.Clear();
        }
    }

    private static LampState StateOf(Lamp lamp, LampLink? link) =>
        new(lamp.Id, lamp.Name, lamp.Address, link?.Reachable == true, lamp.Uses, link?.Segments ?? []);

    private bool IsReachable(string id)
    {
        lock (_lock)
            return _links.GetValueOrDefault(id)?.Reachable == true;
    }

    /// <summary>Adds the lamp, whole and for the ambiance, or gives a known one its new name and address.</summary>
    private void Keep(WledStatus status, string address)
    {
        Lamp lamp = new(status.Id, status.Name, address, [new LampUse(null, LightRole.Ambiance)]);
        settings.Update(s =>
        {
            int index = s.Lamps.FindIndex(one => one.Id == lamp.Id);
            if (index >= 0)
                s.Lamps[index] = lamp = s.Lamps[index] with { Name = lamp.Name, Address = lamp.Address };
            else
                s.Lamps.Add(lamp);
        });
        Open(lamp);
        Changed?.Invoke();
    }

    private void Open(Lamp lamp)
    {
        lock (_lock)
        {
            if (_links.Remove(lamp.Id, out LampLink? former))
                former.Dispose();
            _links[lamp.Id] = new LampLink(lamp, settings, Order, () => Changed?.Invoke(), CheckEvery, clock);
        }
    }

    private LightOrder Order()
    {
        float brightness = settings.Read(s => s.LightBrightness);
        lock (_lock)
            return new LightOrder(_playing, _light, _on, brightness);
    }

    private void Change(Action change)
    {
        lock (_lock)
        {
            change();
            foreach (LampLink link in _links.Values)
                link.Wake();
        }
        Changed?.Invoke();
    }

    [GeneratedRegex(@"\A[a-zA-Z0-9]([a-zA-Z0-9.-]{0,250}[a-zA-Z0-9])?(:[0-9]{1,5})?\z")]
    private static partial Regex AddressFormat();
}
