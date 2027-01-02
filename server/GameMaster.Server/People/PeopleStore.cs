using System.Security.Cryptography;
using System.Text;
using GameMaster.Server.Ambiance.Settings;

namespace GameMaster.Server.People;

/// <summary>The people of the table and their devices. No password: a device is recognised by its token.</summary>
public sealed class PeopleStore(SettingsStore settings, TimeProvider clock)
{
    private const int MaxNameLength = 30;
    private const int MaxPeople = 50;
    private static readonly TimeSpan InvitationLifetime = TimeSpan.FromMinutes(5);

    private readonly Lock _lock = new();
    private (string Hash, DateTimeOffset Until)? _invitation;

    /// <summary>
    /// Created by hand on the Raspberry Pi when the game master has lost every device:
    /// the next one to come may then take the role.
    /// </summary>
    private string RecoveryFile => Path.Combine(settings.DataDirectory, "nouveau-mj");

    public event Action? Changed;

    public IReadOnlyList<Person> All =>
        settings.Read(s => s.People.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToArray());

    /// <summary>In the order of the ids, without those who are gone.</summary>
    public IEnumerable<Person> Among(IEnumerable<string> ids)
    {
        Dictionary<string, Person> people = All.ToDictionary(person => person.Id);
        return ids.Distinct().Select(id => people.GetValueOrDefault(id)).OfType<Person>();
    }

    /// <summary>Someone that a file remembers: by their id, or else by their name. Null when they are not at this table.</summary>
    public Person? Recognise(string id, string name) => settings.Read(s => s.People.Find(person => person.Id == id) ?? Named(s, name));

    /// <summary>Whether the role is free to take.</summary>
    public bool NeedsGameMaster => !All.Any(person => person.GameMaster) || File.Exists(RecoveryFile);

    public Person? Find(string? token)
    {
        if (string.IsNullOrEmpty(token))
            return null;
        string hash = Hash(token);
        return settings.Read(s => s.Devices.Find(d => d.TokenHash == hash) is { } device
            ? s.People.Find(p => p.Id == device.PersonId)
            : null);
    }

    /// <summary>Someone new, or the name they already have here. Returns the token of the device.</summary>
    public string Join(string name)
    {
        string clean = Clean(name);
        return Register(s =>
        {
            Person? known = Named(s, clean);
            // Otherwise a player would become the game master by typing their name.
            if (known is { GameMaster: true })
                throw new PeopleException(Texts.Say($"{known.Name} est le MJ. Pour ajouter un appareil au MJ, affiche le QR code depuis sa tablette."));
            return known ?? Add(s, clean);
        });
    }

    /// <summary>Takes the role while nobody has it.</summary>
    public string BecomeGameMaster(string name)
    {
        string clean = Clean(name);
        lock (_lock)
        {
            if (!NeedsGameMaster)
                throw new PeopleException(Texts.Say($"La table a déjà un MJ."));
            string token = Register(s =>
            {
                Person person = Named(s, clean) ?? Add(s, clean);
                GiveRole(s, person.Id);
                return person;
            });
            File.Delete(RecoveryFile);
            return token;
        }
    }

    /// <summary>A code that adds one device to the game master, once, within a few minutes.</summary>
    public (string Code, DateTimeOffset Until) Invite()
    {
        string code = NewToken();
        DateTimeOffset until = clock.GetUtcNow() + InvitationLifetime;
        lock (_lock)
            _invitation = (Hash(code), until);
        return (code, until);
    }

    public string AcceptInvitation(string code)
    {
        lock (_lock)
        {
            if (_invitation is not { } invitation || invitation.Hash != Hash(code) || clock.GetUtcNow() > invitation.Until)
                throw new PeopleException(Texts.Say($"Ce QR code a déjà servi ou n'est plus valable. Affiches-en un nouveau sur la tablette du MJ."));
            _invitation = null;
        }
        return Register(s => s.People.Find(p => p.GameMaster) ?? throw new PeopleException(Texts.Say($"La table n'a pas de MJ.")));
    }

    public void HandOver(string personId)
    {
        settings.Update(s =>
        {
            Require(s, personId);
            GiveRole(s, personId);
        });
        CancelInvitation();
        Changed?.Invoke();
    }

    public void Remove(string personId)
    {
        settings.Update(s =>
        {
            if (Require(s, personId).GameMaster)
                throw new PeopleException(Texts.Say($"Passe d'abord la main à quelqu'un d'autre."));
            s.People.RemoveAll(p => p.Id == personId);
            s.Devices.RemoveAll(d => d.PersonId == personId);
        });
        Changed?.Invoke();
    }

    /// <summary>The device no longer belongs to anyone. The person stays.</summary>
    public void Forget(string token)
    {
        string hash = Hash(token);
        settings.Update(s => s.Devices.RemoveAll(d => d.TokenHash == hash));
        Changed?.Invoke();
    }

    private string Register(Func<AppSettings, Person> choose)
    {
        string token = NewToken();
        settings.Update(s => s.Devices.Add(new Device(Hash(token), choose(s).Id)));
        Changed?.Invoke();
        return token;
    }

    private void CancelInvitation()
    {
        lock (_lock)
            _invitation = null;
    }

    private static void GiveRole(AppSettings settings, string personId)
    {
        for (int i = 0; i < settings.People.Count; i++)
            settings.People[i] = settings.People[i] with { GameMaster = settings.People[i].Id == personId };
    }

    private static Person Add(AppSettings settings, string name)
    {
        if (settings.People.Count >= MaxPeople)
            throw new PeopleException(Texts.Say($"Il y a trop de monde sur cette table. Le MJ peut retirer d'anciens joueurs."));
        Person person = new(Guid.NewGuid().ToString("N"), name, GameMaster: false);
        settings.People.Add(person);
        return person;
    }

    private static Person? Named(AppSettings settings, string name) =>
        settings.People.Find(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    private static Person Require(AppSettings settings, string personId) =>
        settings.People.Find(p => p.Id == personId) ?? throw new PeopleException(Texts.Say($"Cette personne n'est plus sur la table."));

    private static string Clean(string name)
    {
        string text = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length switch
        {
            0 => throw new PeopleException(Texts.Say($"Écris ton nom.")),
            > MaxNameLength => throw new PeopleException(Texts.Say($"Ce nom est trop long ({MaxNameLength} lettres au plus).")),
            _ => text,
        };
    }

    private static string NewToken() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));

    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
