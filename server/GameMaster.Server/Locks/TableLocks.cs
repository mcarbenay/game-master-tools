using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.People;

namespace GameMaster.Server.Locks;

/// <summary>What a tablet of the game master knows of the codes.</summary>
/// <param name="PrivateOpen">Whether this tablet sees the private content for now.</param>
public sealed record LocksState(bool TableCode, bool PrivateCode, bool PrivateOpen);

/// <summary>
/// Two codes, both optional. One wakes the table each time it starts. The other shows the private content,
/// on the device where it was typed and for a while only.
/// </summary>
public sealed class TableLocks : IDisposable
{
    public static readonly TimeSpan PrivateLifetime = TimeSpan.FromMinutes(15);

    private readonly SettingsStore _settings;
    private readonly TimeProvider _clock;
    private readonly PinAttempts _tableAttempts;
    private readonly PinAttempts _privateAttempts;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, ITimer> _private = [];
    private volatile bool _closed;

    public TableLocks(SettingsStore settings, TimeProvider clock, ILogger<TableLocks> logger)
    {
        (_settings, _clock) = (settings, clock);
        (_tableAttempts, _privateAttempts) = (new PinAttempts(clock), new PinAttempts(clock));
        // Created by hand on the Raspberry Pi when a code is forgotten.
        string reset = Path.Combine(settings.DataDirectory, "reset-codes");
        if (File.Exists(reset))
        {
            settings.Update(s => (s.TableCode, s.PrivateCode) = (null, null));
            File.Delete(reset);
            logger.LogWarning("Codes de la table effacés, à la demande du fichier {File}.", reset);
        }
        _closed = TableCode is not null;
    }

    public event Action? Changed;

    /// <summary>Nothing answers until someone gives the code.</summary>
    public bool Closed => _closed;

    private PinCode? TableCode => _settings.Read(s => s.TableCode);
    private PinCode? PrivateCode => _settings.Read(s => s.PrivateCode);

    public LocksState StateFor(HttpContext? device) => new(TableCode is not null, PrivateCode is not null, IsPrivateOpen(device));

    public void Open(string code)
    {
        if (TableCode is { } expected)
            _tableAttempts.Require(expected, code);
        _closed = false;
        Changed?.Invoke();
    }

    public void Close()
    {
        if (TableCode is null)
            throw new PeopleException(Texts.Say($"Choisis d'abord un code pour la table."));
        ForgetPrivate();
        _closed = true;
        Changed?.Invoke();
    }

    /// <param name="current">The code to replace, if there is one.</param>
    /// <param name="next">Empty for no code any more.</param>
    public void SetTableCode(string current, string next)
    {
        PinCode? code = Replace(TableCode, _tableAttempts, current, next);
        _settings.Update(s => s.TableCode = code);
        Changed?.Invoke();
    }

    /// <summary>Like the above. Without a code, the private content is never shown.</summary>
    public void SetPrivateCode(HttpContext device, string current, string next)
    {
        PinCode? code = Replace(PrivateCode, _privateAttempts, current, next);
        if (TableCode?.Matches(next) == true)
            throw new PeopleException(Texts.Say($"Choisis un autre code que celui de la table."));
        ForgetPrivate();
        _settings.Update(s => s.PrivateCode = code);
        if (code is not null)
            Remember(device);
        Changed?.Invoke();
    }

    /// <summary>Whether this device may see the private content, such as the games that say they are private.</summary>
    public bool IsPrivateOpen(HttpContext? device)
    {
        if (device?.Device() is not { } id)
            return false;
        lock (_lock)
            return _private.ContainsKey(id);
    }

    public void OpenPrivate(HttpContext device, string code)
    {
        if (PrivateCode is not { } expected)
            throw new PeopleException(Texts.Say($"Choisis d'abord un code pour le contenu privé."));
        _privateAttempts.Require(expected, code);
        Remember(device);
        Changed?.Invoke();
    }

    public void ClosePrivate(HttpContext device)
    {
        if (device.Device() is { } id)
            Forget(id);
    }

    public void Dispose() => ForgetPrivate();

    private static PinCode? Replace(PinCode? known, PinAttempts attempts, string current, string next)
    {
        if (next.Length > 0 && !PinCode.IsValid(next))
            throw new PeopleException(Texts.Say($"Un code a entre {PinCode.Shortest} et {PinCode.Longest} chiffres."));
        if (known is not null)
            attempts.Require(known, current);
        return next.Length > 0 ? PinCode.Of(next) : null;
    }

    private void Remember(HttpContext device)
    {
        if (device.Device() is not { } id)
            return;
        lock (_lock)
        {
            _private.Remove(id, out ITimer? before);
            before?.Dispose();
            _private[id] = _clock.CreateTimer(_ => Forget(id), null, PrivateLifetime, Timeout.InfiniteTimeSpan);
        }
    }

    private void Forget(string id)
    {
        lock (_lock)
        {
            if (!_private.Remove(id, out ITimer? timer))
                return;
            timer.Dispose();
        }
        Changed?.Invoke();
    }

    private void ForgetPrivate()
    {
        lock (_lock)
        {
            foreach (ITimer timer in _private.Values)
                timer.Dispose();
            _private.Clear();
        }
    }
}
