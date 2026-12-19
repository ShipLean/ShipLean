namespace ShipLean.Contracts.Agents;

// Lifetime null is ITransferTokens.Lifetime (10 minutes); a sprint demo's upload link asks for 24 hours.
// AuthorizationId is the agent's OAuth authorization, null for a caller that has none (the gateway); revoking it ends unused tokens.
// SessionId ties an agentLog token to the agent session whose run log it uploads; null for every other kind.
// Design is the design mark an upload link applies, as ScreenMockup (null keeps the mark of the file it replaces).
// VideoId ties a video or videoThumbnail token to the item_video row publish_video wrote; null for every other kind.
public sealed record NewTransfer(
    TransferKind Kind,
    Guid WorkItemId,
    Guid? AttachmentId,
    string Name,
    string ContentType,
    Guid UserId,
    Guid? AuthorizationId,
    string AgentStamp,
    TimeSpan? Lifetime = null,
    Guid? SessionId = null,
    Guid? VideoId = null,
    bool? ScreenMockup = null,
    bool? Design = null);
