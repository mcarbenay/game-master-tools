using GameMaster.Server.Characters;
using GameMaster.Server.Teams;
using Viginti.Rules;

namespace GameMaster.Server.Table;

/// <summary>What the table is doing. The settings hold null when nothing is running.</summary>
/// <param name="CampaignId">Null to play with the sounds and scenes of the table alone.</param>
/// <param name="TeamId">Always there with a campaign.</param>
/// <param name="BoardGame">The board game being played instead of a campaign, or null.</param>
public sealed record ActiveGame(string? CampaignId, string? SessionId, string? TeamId = null, string? BoardGame = null)
{
    public const string Yams = "yams";
    public const string Poker = "poker";
    public const string Belote = "belote";
    public const string Tarot = "tarot";
    public const string Horses = "horses";

    /// <summary>A game of another application.</summary>
    public const string Extra = "extra";
}

/// <summary>The state of the table, sent to every screen.</summary>
/// <param name="Workshop">Address of the workshop, or null when it is not known yet.</param>
public sealed record TableStatus(
    ActiveGame? Active, IReadOnlyList<InstalledCampaign> Campaigns, Installing? Installing, string? Workshop,
    IReadOnlyList<TeamSummary> Teams);

/// <param name="Game">Identifier of its game system.</param>
/// <param name="System">Name of its game system, or null without one.</param>
/// <param name="SystemVersion">That of its pack, or null without one.</param>
/// <param name="Cover">Address of its picture, or null.</param>
public sealed record InstalledCampaign(
    string Id, string Name, string Game, DateTimeOffset ExportedAt, IReadOnlyList<InstalledSession> Sessions, LocalText? System,
    int? SystemVersion, string? Cover);

public sealed record InstalledSession(string Id, string Name);

/// <param name="Name">Null while a file sent by a screen has not been opened yet.</param>
/// <param name="Received">In bytes.</param>
/// <param name="Unpacking">Everything has arrived.</param>
public sealed record Installing(string? Name, long Received, bool Unpacking);

/// <param name="Missing">How many images or sounds were missing or damaged.</param>
public sealed record InstallResult(string Id, string Name, int Missing);

/// <summary>The texts of the game being played, for the game master alone: never part of what every screen receives.</summary>
/// <param name="Scenes">Those of the session, then the generic steps.</param>
public sealed record Story(
    CampaignContent.Session? Session, IReadOnlyList<CampaignContent.Scene> Scenes, IReadOnlyList<CampaignContent.LoreEntry> Lore)
{
    public static readonly Story None = new(null, [], []);

    public static Story Of(CampaignContent content, string? sessionId) => new(
        content.Sessions.FirstOrDefault(session => session.Id == sessionId),
        [.. content.Scenes
            .Where(scene => scene.SessionId is null || scene.SessionId == sessionId)
            .OrderBy(scene => scene.SessionId is null)
            .ThenBy(scene => scene.Position)],
        content.Lore ?? []);
}

/// <summary>What the workshop can send. An older one only gives the first three.</summary>
/// <param name="System">Name of its game system.</param>
/// <param name="ChangedAt">Of the last change, whatever it was.</param>
/// <param name="CoverId">The picture of its cover, or null.</param>
public sealed record WorkshopCampaign(
    string Id, string Name, string Game, LocalText? System = null, int? SystemVersion = null,
    int? Sessions = null, DateTimeOffset? ChangedAt = null, string? CoverId = null);
