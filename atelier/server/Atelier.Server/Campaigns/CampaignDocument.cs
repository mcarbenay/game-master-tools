using Atelier.Server.Data;

namespace Atelier.Server.Campaigns;

/// <summary>Anything that belongs to one campaign and is edited on its own.</summary>
public abstract class CampaignDocument : VersionedDocument
{
    public required string CampaignId { get; init; }

    public required string Name { get; init; }
}
