-- Automation runs: one row for each move that matched a board automation, from the claim to its end. A run that has not ended
-- holds its item's state while its session is live. Rows are never deleted.
CREATE TABLE automation_run (
    id                    uuid PRIMARY KEY,
    project_id            uuid NOT NULL REFERENCES project (id),
    work_item_id          uuid NOT NULL REFERENCES work_item (id),
    transition_id         text NOT NULL,
    from_state_id         uuid NOT NULL REFERENCES state (id),
    to_state_id           uuid NOT NULL REFERENCES state (id),
    connection_id         uuid REFERENCES agent_connection (id),
    prompt                text NOT NULL,
    started_by            uuid NOT NULL REFERENCES app_user (id),
    parent_run_id         uuid REFERENCES automation_run (id),
    chain_depth           integer NOT NULL DEFAULT 1,
    status                text NOT NULL CHECK (status IN ('claimed', 'running', 'settling', 'ended')),
    phase                 text NOT NULL CHECK (phase IN ('starting', 'working', 'waiting', 'finishing')),
    session_id            uuid UNIQUE REFERENCES agent_session (id),
    claimed_at            timestamptz NOT NULL,
    lock_until            timestamptz NOT NULL,                    -- claimed_at + 24 h
    settling_at           timestamptz,
    ended_at              timestamptz,
    end_reason            text CHECK (end_reason IN ('notStarted', 'moved', 'stayed', 'badBlock', 'unknownState', 'sameState', 'moveRefused',
                                                     'closed', 'failed', 'stopped', 'stale', 'expired', 'overtaken')),
    block                 text,                                    -- why no agent started: an AgentStartBlock in camelCase
    closing_kind          text CHECK (closing_kind IN ('none', 'named', 'unreadable')),
    next_state_text       text CHECK (char_length(next_state_text) <= 100),
    next_state_id         uuid REFERENCES state (id),
    chain_stopped         text CHECK (chain_stopped IN ('limit', 'repeat')),
    pending_close_webhook text,                                    -- the merged pull request whose close waits
    CONSTRAINT ck_automation_run_ended CHECK ((status = 'ended') = (ended_at IS NOT NULL))
);
CREATE UNIQUE INDEX ux_automation_run_open ON automation_run (work_item_id) WHERE ended_at IS NULL;
CREATE INDEX ix_automation_run_work_item ON automation_run (work_item_id, claimed_at DESC);
