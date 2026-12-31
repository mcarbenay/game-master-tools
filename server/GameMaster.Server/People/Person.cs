namespace GameMaster.Server.People;

/// <summary>Someone who plays at this table. Being the game master is a role, handed from one person to another.</summary>
public sealed record Person(string Id, string Name, bool GameMaster);

/// <summary>A phone or a tablet that has been told who holds it.</summary>
/// <param name="TokenHash">The device alone knows its token.</param>
public sealed record Device(string TokenHash, string PersonId);

/// <summary>Something about the accounts that cannot be done, with the reason to show.</summary>
public sealed class PeopleException(string reason) : Exception(reason);
