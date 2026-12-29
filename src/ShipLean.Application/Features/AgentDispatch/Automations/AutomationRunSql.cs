namespace ShipLean.Application.Features.AgentDispatch.Automations;

public static class AutomationRunSql
{
    // Whether a run holds its item's state now. Every reader uses this one fragment: r is the automation_run row, s its
    // agent_session (left joined) and @now the current time. It is never null, so it can be negated to find leftover runs.
    public const string Held =
        """
        (r.ended_at IS NULL AND r.lock_until > @now AND coalesce(
            (r.status = 'claimed' AND r.claimed_at > @now - interval '5 minutes')
            OR (r.status = 'running' AND s.state IN ('submitted', 'working', 'inputRequired') AND s.stop_requested_at IS NULL)
            OR (r.status = 'settling' AND r.settling_at > @now - interval '2 minutes'), false))
        """;
}
