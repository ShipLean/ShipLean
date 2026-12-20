namespace ShipLean.Contracts.Agents;

// Called once per end of an agent session (completed, canceled, failed or stale), after the end is committed. agent_session.end_hook_at
// claims the call with one conditional UPDATE, so two notifications or two instances run it once; a stale session that revives clears
// the claim and is hooked again when it next ends. A failure is logged and never thrown to the caller that ended the session.
public interface IAgentSessionEndHooks
{
    Task SessionEndedAsync(AgentEndedSession session, CancellationToken cancellationToken);
}
