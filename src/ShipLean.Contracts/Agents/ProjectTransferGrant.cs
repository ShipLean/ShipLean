using ShipLean.Contracts.Demos.Assets;

namespace ShipLean.Contracts.Agents;

// What a live project transfer token lets its holder do.
public sealed record ProjectTransferGrant(
    ProjectTransferKind Kind,
    Guid ProjectId,
    Guid? AttachmentId,
    DemoAssetDraft? Draft,
    string Name,
    string ContentType,
    Guid UserId,
    string AgentStamp,
    DateTimeOffset ExpiresAt);
