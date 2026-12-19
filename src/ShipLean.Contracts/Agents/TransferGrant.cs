namespace ShipLean.Contracts.Agents;

// What a live transfer token lets its holder do: AttachmentId is set for a download. UserId is who asked for the URL,
// AgentStamp the agent as it was then (AgentStamp.Of), ContentType what the agent declared. SessionId is set for an agentLog token,
// VideoId for a video token. ScreenMockup is the mark an upload token applies (null keeps the mark of the file it replaces); Design is the same for the design mark.
public sealed record TransferGrant(
    TransferKind Kind,
    Guid WorkItemId,
    Guid? AttachmentId,
    string Name,
    string ContentType,
    Guid UserId,
    string AgentStamp,
    DateTimeOffset ExpiresAt,
    Guid? SessionId,
    Guid? VideoId = null,
    bool? ScreenMockup = null,
    bool? Design = null);
