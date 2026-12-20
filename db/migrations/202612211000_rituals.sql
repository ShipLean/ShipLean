-- Rituals: saved prompts an agent runs on a UTC cron schedule. A ritual's session belongs to the ritual, not to a work item.
ALTER TABLE project ADD COLUMN rituals_enabled boolean NOT NULL DEFAULT false;

CREATE TABLE ritual (
    id            uuid PRIMARY KEY,
    project_id    uuid NOT NULL REFERENCES project (id),
    name          text NOT NULL CHECK (char_length(name) BETWEEN 1 AND 200),
    prompt        text NOT NULL CHECK (char_length(prompt) BETWEEN 1 AND 20000),
    cron          text NOT NULL,                                  -- 5 fields, UTC
    connection_id uuid REFERENCES agent_connection (id),          -- null: the project's connection
    enabled       boolean NOT NULL,
    next_due_at   timestamptz,
    saved_by      uuid NOT NULL REFERENCES app_user (id),         -- who its scheduled runs act as (D12)
    saved_at      timestamptz NOT NULL,
    created_at    timestamptz NOT NULL,
    CONSTRAINT ck_ritual_next_due CHECK (enabled = (next_due_at IS NOT NULL))
);
CREATE INDEX ix_ritual_due ON ritual (next_due_at) WHERE enabled;
CREATE INDEX ix_ritual_project ON ritual (project_id);

-- A ritual's session has no work item.
ALTER TABLE agent_session ALTER COLUMN work_item_id DROP NOT NULL;
ALTER TABLE agent_session ADD COLUMN ritual_id uuid REFERENCES ritual (id);
ALTER TABLE agent_session DROP CONSTRAINT agent_session_mode_check;
ALTER TABLE agent_session ADD CONSTRAINT agent_session_mode_check CHECK (mode IN ('implement', 'propose', 'demo', 'design', 'ritual'));
ALTER TABLE agent_session ADD CONSTRAINT ck_agent_session_subject CHECK (
    (mode = 'ritual') = (ritual_id IS NOT NULL) AND (mode = 'ritual') = (work_item_id IS NULL));
CREATE UNIQUE INDEX ux_agent_session_live_ritual ON agent_session (ritual_id) WHERE state IN ('submitted', 'working', 'inputRequired') AND mode = 'ritual';

CREATE TABLE ritual_run (
    id               uuid PRIMARY KEY,
    ritual_id        uuid NOT NULL REFERENCES ritual (id),
    trigger          text NOT NULL CHECK (trigger IN ('schedule', 'manual')),
    scheduled_for    timestamptz,                                 -- the occurrence; null for Run now
    started_by       uuid REFERENCES app_user (id),               -- who pressed Run now
    acts_as          uuid NOT NULL REFERENCES app_user (id),
    created_at       timestamptz NOT NULL,                        -- database clock, when a node claimed it
    claimed_by_host  text NOT NULL,
    outcome          text NOT NULL CHECK (outcome IN ('started', 'skipped', 'blocked')),
    reason           text CHECK (reason IN ('stillRunning', 'waitingForAnswer', 'missed', 'noConnection', 'noRepository', 'ritualsOff', 'actorLeft')),
    missed_count     integer CHECK (missed_count >= 1),
    late_limit_minutes integer CHECK (late_limit_minutes >= 1),   -- the late-start limit that applied, for a missed run
    agent_session_id uuid UNIQUE REFERENCES agent_session (id),
    seen_at          timestamptz,
    seen_by          uuid REFERENCES app_user (id),
    CONSTRAINT ck_ritual_run_trigger CHECK ((trigger = 'schedule') = (scheduled_for IS NOT NULL) AND (trigger = 'manual') = (started_by IS NOT NULL)),
    CONSTRAINT ck_ritual_run_outcome CHECK (CASE outcome
        WHEN 'started' THEN agent_session_id IS NOT NULL AND reason IS NULL
        WHEN 'skipped' THEN agent_session_id IS NULL AND reason IS NOT NULL AND reason IN ('stillRunning', 'waitingForAnswer', 'missed')
        ELSE agent_session_id IS NULL AND reason IS NOT NULL AND reason IN ('noConnection', 'noRepository', 'ritualsOff', 'actorLeft') END),
    CONSTRAINT ck_ritual_run_missed CHECK ((missed_count IS NOT NULL) = (reason IS NOT DISTINCT FROM 'missed')
        AND (late_limit_minutes IS NOT NULL) = (reason IS NOT DISTINCT FROM 'missed'))
);
CREATE UNIQUE INDEX ux_ritual_run_occurrence ON ritual_run (ritual_id, scheduled_for) WHERE scheduled_for IS NOT NULL;
CREATE INDEX ix_ritual_run_list ON ritual_run (ritual_id, created_at DESC, id DESC);
CREATE INDEX ix_ritual_run_unseen ON ritual_run (ritual_id) WHERE seen_at IS NULL;
