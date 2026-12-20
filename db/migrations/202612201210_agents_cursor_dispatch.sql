-- Dispatch seams for non-webhook agent transports (SHIP-2552). A transport that cannot get the agent a job because the platform has
-- no room ends the session with the new end reason capacity. A session also records the external agent and run a transport started
-- (external_agent_id, external_run_id, run_started_at), the usage the run reported (usage), and when its end hook ran (end_hook_at),
-- which is claimed with one conditional UPDATE so a hook runs once per end; a stale session that revives clears it.
ALTER TABLE agent_session DROP CONSTRAINT agent_session_end_reason_check;
ALTER TABLE agent_session ADD CONSTRAINT agent_session_end_reason_check
    CHECK (end_reason IN ('completed', 'canceled', 'deliveryFailed', 'agentError', 'stale', 'proposalWithoutIssue', 'unknown', 'capacity'));
ALTER TABLE agent_session ADD COLUMN external_agent_id text;
ALTER TABLE agent_session ADD COLUMN external_run_id text;
ALTER TABLE agent_session ADD COLUMN run_started_at timestamptz;
ALTER TABLE agent_session ADD COLUMN usage jsonb;
ALTER TABLE agent_session ADD COLUMN end_hook_at timestamptz;
