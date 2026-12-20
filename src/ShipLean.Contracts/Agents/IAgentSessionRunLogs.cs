namespace ShipLean.Contracts.Agents;

// attach_run_log: stores the text as the session's run log (the attachment agent-run-<session id>.log on its item, stamped with the
// connection's name), the way the agent-log upload link does. At most 1 MiB; an empty or larger log is a validation error on `log`.
public interface IAgentSessionRunLogs
{
    Task StoreAsync(AgentSessionTokenIdentity session, string log, CancellationToken cancellationToken = default);
}
