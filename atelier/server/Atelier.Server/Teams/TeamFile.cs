namespace Atelier.Server.Teams;

/// <summary>A picture or a sound of a team. The table has made it small enough for a document.</summary>
/// <param name="Id">The team, then the name of the file, which is made from its content.</param>
public sealed record TeamFile(string Id, string TeamId, string Name, byte[] Content);
