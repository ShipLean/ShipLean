-- Session tokens (SHIP-2552): a Cursor agent reaches ShipLean's MCP endpoint with a token bound to its session. Only the SHA-256 of
-- a token is stored, never the token. A session may hold several (the transport issues one at send time, so an outbox retry issues
-- another); a token works while its session is live. agent_contacted_at is when the agent first called back.
CREATE TABLE agent_session_token (
    hash       bytea PRIMARY KEY,
    session_id uuid NOT NULL REFERENCES agent_session (id),
    created_at timestamptz NOT NULL
);
CREATE INDEX ix_agent_session_token_session ON agent_session_token (session_id);

ALTER TABLE agent_session ADD COLUMN agent_contacted_at timestamptz;
