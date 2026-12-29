using ShipLean.Contracts.Automations;

namespace ShipLean.Contracts.Agents;

// One agent session as the panel draws it. State is the agent_session state (submitted, working, inputRequired, completed, failed,
// canceled, stale); ConnectionId is the connection the session ran on (Retry starts a new session on it); Live is true for submitted, working and inputRequired. StopRequested is true once Stop was pressed on a live
// session. Times are ISO strings with server labels. EndedLabel is null while the session has not ended. Activities run oldest
// first; ephemeral ones are dropped unless the newest activity is one, which is kept alone. EndReason, EndText, EndDetail and RunLog
// are set for a session that is not live, as AgentSessionVisibility lets the viewer see them; Deliveries are its delivery attempts,
// oldest first, empty when the viewer may not see them. Usage is what a Cursor run used, set once the run has ended; null for any other session.
// StateLocked is true while the automation this session runs for holds the item's state. AutomationResult is what that automation
// did with the item, null until it has finished and for every other session.
public sealed record AgentSessionDto(
    Guid Id,
    string ConnectionName,
    Guid ConnectionId,
    string State,
    bool Live,
    bool StopRequested,
    DateTimeOffset StartedAt,
    string StartedLabel,
    DateTimeOffset LastActivityAt,
    string LastActivityLabel,
    string? EndedLabel,
    IReadOnlyList<AgentUrlDto> Urls,
    IReadOnlyList<AgentPlanStepDto> Plan,
    IReadOnlyList<AgentActivityDto> Activities,
    string? EndReason,
    string? EndText,
    string? EndDetail,
    AgentRunLogDto? RunLog,
    IReadOnlyList<AgentDeliveryAttemptDto> Deliveries,
    AgentUsageDto? Usage = null,
    bool StateLocked = false,
    AutomationResultDto? AutomationResult = null);
