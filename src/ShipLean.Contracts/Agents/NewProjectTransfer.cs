using ShipLean.Contracts.Demos.Assets;

namespace ShipLean.Contracts.Agents;

// Lifetime null is ITransferTokens.Lifetime (10 minutes); a sprint demo prompt's links ask for 24 hours.
// AttachmentId is the exact file a download is for. Draft is what an upload link will save (DemoAssetUpload only).
public sealed record NewProjectTransfer(
    ProjectTransferKind Kind,
    Guid ProjectId,
    Guid? AttachmentId,
    DemoAssetDraft? Draft,
    string Name,
    string ContentType,
    Guid UserId,
    Guid? AuthorizationId,
    string AgentStamp,
    TimeSpan? Lifetime = null);
