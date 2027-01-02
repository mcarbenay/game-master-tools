using GameMaster.Server.People;

namespace GameMaster.Server.Locks;

/// <summary>Checks a code, one try at a time. After a few misses, everyone waits: trying them all would take days.</summary>
public sealed class PinAttempts(TimeProvider clock)
{
    private const int FreeMisses = 5;
    private static readonly TimeSpan Wait = TimeSpan.FromMinutes(1);

    private readonly Lock _lock = new();
    private int _misses;
    private DateTimeOffset _until;

    public void Require(PinCode expected, string given)
    {
        lock (_lock)
        {
            TimeSpan left = _until - clock.GetUtcNow();
            if (left > TimeSpan.Zero)
                throw new PeopleException(Texts.Say($"Trop d'essais. Attends encore {(int)Math.Ceiling(left.TotalSeconds)} s."));
            if (expected.Matches(given))
            {
                _misses = 0;
                return;
            }
            _misses++;
            if (_misses >= FreeMisses)
                _until = clock.GetUtcNow() + Wait;
            throw new PeopleException(Texts.Say($"Ce n'est pas le bon code."));
        }
    }
}
