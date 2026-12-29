namespace ShipLean.Contracts.Agents;

// One agent session as the instance admin's runs list shows it. Mode and State are the agent_session values (AgentSessionMode in lower
// case; submitted, working, inputRequired, completed, failed, canceled, stale). Subject and Text are null when the admin is not a member
// of the run's project: an instance admin has no implicit project access, so such a run is listed but can't be opened. TookLabel is null
// for a run that has not ended.
public sealed record AgentRunDto(
    Guid Id,
    string Mode,
    string State,
    string ConnectionName,
    string ProjectKey,
    AgentRunSubjectDto? Subject,
    string StartedByName,
    string StartedLabel,
    string? TookLabel,
    string? Text);
