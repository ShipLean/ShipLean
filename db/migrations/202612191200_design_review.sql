-- SHIP-2551 Design review: a design mark on attachments (and on upload links), a project switch, two new transfer kinds, the design prompt, the design
-- agent-session mode with its own live index, and the batch, comment and answer tables.
ALTER TABLE attachment ADD COLUMN design boolean NOT NULL DEFAULT false;
CREATE INDEX ix_attachment_design ON attachment (work_item_id) WHERE design AND archived_at IS NULL;
ALTER TABLE project ADD COLUMN design_review_enabled boolean NOT NULL DEFAULT false;

ALTER TABLE transfer_token ADD COLUMN design boolean;   -- an upload link's design mark, as screen_mockup
ALTER TABLE prompt_built_in DROP CONSTRAINT prompt_built_in_prompt_check;
ALTER TABLE prompt_built_in ADD CONSTRAINT prompt_built_in_prompt_check CHECK (prompt IN ('issueProposal', 'work', 'guide', 'planReviewer', 'lead', 'brief', 'report', 'codeReviewer', 'fix', 'retro', 'retroAnalysis', 'sprintDemo', 'design'));
ALTER TABLE prompt_version DROP CONSTRAINT prompt_version_prompt_check;
ALTER TABLE prompt_version ADD CONSTRAINT prompt_version_prompt_check CHECK (prompt IN ('issueProposal', 'work', 'guide', 'planReviewer', 'lead', 'brief', 'report', 'codeReviewer', 'fix', 'retro', 'retroAnalysis', 'sprintDemo', 'design'));
ALTER TABLE project_prompt DROP CONSTRAINT project_prompt_prompt_check;
ALTER TABLE project_prompt ADD CONSTRAINT project_prompt_prompt_check CHECK (prompt IN ('issueProposal', 'work', 'guide', 'planReviewer', 'lead', 'brief', 'report', 'codeReviewer', 'fix', 'retro', 'retroAnalysis', 'sprintDemo', 'design'));
ALTER TABLE prompt_serving DROP CONSTRAINT prompt_serving_prompt_check;
ALTER TABLE prompt_serving ADD CONSTRAINT prompt_serving_prompt_check CHECK (prompt IN ('issueProposal', 'work', 'guide', 'planReviewer', 'lead', 'brief', 'report', 'codeReviewer', 'fix', 'retro', 'retroAnalysis', 'sprintDemo', 'design'));

ALTER TABLE transfer_token DROP CONSTRAINT transfer_token_kind_check;
ALTER TABLE transfer_token ADD CONSTRAINT transfer_token_kind_check CHECK (kind IN ('upload', 'download', 'demo', 'demoLogo', 'agentLog', 'video', 'videoThumbnail', 'mockupFrame', 'designFrame', 'designUpload'));

ALTER TABLE agent_session DROP CONSTRAINT agent_session_mode_check;
ALTER TABLE agent_session ADD CONSTRAINT agent_session_mode_check CHECK (mode IN ('implement', 'propose', 'demo', 'design'));
ALTER TABLE agent_session ADD COLUMN design_name text;
ALTER TABLE agent_session ADD CONSTRAINT ck_agent_session_design_name CHECK ((mode = 'design') = (design_name IS NOT NULL));
DROP INDEX ux_agent_session_live;
CREATE UNIQUE INDEX ux_agent_session_live ON agent_session (work_item_id) WHERE state IN ('submitted', 'working', 'inputRequired') AND mode <> 'design';
CREATE UNIQUE INDEX ux_agent_session_live_design ON agent_session (work_item_id, design_name) WHERE state IN ('submitted', 'working', 'inputRequired') AND mode = 'design' AND stop_requested_at IS NULL;

CREATE TABLE design_batch (
    id                uuid PRIMARY KEY,
    work_item_id      uuid NOT NULL REFERENCES work_item (id),
    design_name       text NOT NULL,
    attachment_id     uuid NOT NULL REFERENCES attachment (id),   -- the version the batch was about
    message           text,
    sent_by           uuid NOT NULL REFERENCES app_user (id),
    created_at        timestamptz NOT NULL,
    agent_session_id  uuid REFERENCES agent_session (id),
    state             text NOT NULL CHECK (state IN ('sending', 'working', 'returned', 'refused', 'failed')),
    detail            text,                                       -- the refusal or failure reason, shown in the panel
    returned_attachment_id uuid REFERENCES attachment (id),       -- the version the agent sent back
    finished_at       timestamptz,
    session_ended_at  timestamptz                                 -- set on every batch of the design when End session ran, so the page reads None rather than a stale refusal
);
CREATE INDEX ix_design_batch_design ON design_batch (work_item_id, design_name, created_at);

CREATE TABLE design_comment (
    id                uuid PRIMARY KEY,
    work_item_id      uuid NOT NULL REFERENCES work_item (id),
    design_name       text NOT NULL,
    attachment_id     uuid NOT NULL REFERENCES attachment (id),   -- the version it was written on
    parent_id         uuid REFERENCES design_comment (id),        -- a reply; replies have no anchor
    author_id         uuid REFERENCES app_user (id),              -- null only for the agent's replies
    by_agent          boolean NOT NULL DEFAULT false,
    body              text NOT NULL,
    selector          text,
    anchor_name       text,
    text_start        int,
    text_end          int,
    quote             text,
    snippet           text,
    created_at        timestamptz NOT NULL,
    batch_id          uuid REFERENCES design_batch (id),          -- the batch it was sent in; null = not sent yet
    resolved_at       timestamptz,
    resolved_by       uuid REFERENCES app_user (id),
    resolved_by_agent boolean NOT NULL DEFAULT false,
    resolved_in_attachment_id uuid REFERENCES attachment (id),
    archived_at       timestamptz,
    CONSTRAINT ck_design_comment_anchor CHECK ((parent_id IS NULL) = (selector IS NOT NULL)),
    CONSTRAINT ck_design_comment_author CHECK (by_agent OR author_id IS NOT NULL),
    CONSTRAINT ck_design_comment_resolved CHECK (resolved_at IS NULL OR (resolved_in_attachment_id IS NOT NULL AND (resolved_by_agent OR resolved_by IS NOT NULL)))
);
CREATE INDEX ix_design_comment_design ON design_comment (work_item_id, design_name) WHERE archived_at IS NULL;

CREATE TABLE design_answer (
    id             uuid PRIMARY KEY,
    work_item_id   uuid NOT NULL REFERENCES work_item (id),
    design_name    text NOT NULL,
    attachment_id  uuid NOT NULL REFERENCES attachment (id),
    question       text,                                          -- 'D4', 'Q2', or the form's own name; null when the page named none
    value          text NOT NULL,
    label          text NOT NULL,
    recorded_as    text NOT NULL CHECK (recorded_as IN ('decision', 'question', 'none')),
    author_id      uuid NOT NULL REFERENCES app_user (id),
    created_at     timestamptz NOT NULL,
    batch_id       uuid REFERENCES design_batch (id)
);
CREATE INDEX ix_design_answer_design ON design_answer (work_item_id, design_name, created_at);
