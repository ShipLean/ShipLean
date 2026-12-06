-- SHIP-2460: commits a person or agent sent while the code host was limiting ShipLean's requests. The call that sent them
-- answered at once ("queued"); CommitQueueWorker reads each one when the host allows it and puts it on the item, or leaves a
-- comment on the item when it can't. Rows are never deleted: resolved_at and result say how each one ended.
CREATE TABLE work_item_commit_queue (
    id              uuid PRIMARY KEY,
    work_item_id    uuid NOT NULL REFERENCES work_item (id),
    provider        text NOT NULL CHECK (provider IN ('github', 'gitlab')),
    host            text NOT NULL,
    path            text NOT NULL,
    sha             text NOT NULL CHECK (sha ~ '^[0-9a-f]{7,64}$'),
    added_via       text NOT NULL CHECK (added_via IN ('report_task', 'add_commits', 'form')),
    added_by        uuid NOT NULL REFERENCES app_user (id),
    added_by_agent  text,
    queued_at       timestamptz NOT NULL DEFAULT now(),
    next_attempt_at timestamptz NOT NULL,
    attempts        int NOT NULL DEFAULT 0,
    leased_until    timestamptz,
    lease_token     uuid,
    last_error      text,
    resolved_at     timestamptz,
    result          text CHECK (result IN ('added', 'skipped', 'missing', 'unreadable')),
    CHECK ((resolved_at IS NULL) = (result IS NULL))
);
-- One waiting row per commit per item: sending the same commit again while it waits queues nothing new.
CREATE UNIQUE INDEX ux_work_item_commit_queue_waiting ON work_item_commit_queue (work_item_id, provider, host, path, sha) WHERE resolved_at IS NULL;
CREATE INDEX ix_work_item_commit_queue_due ON work_item_commit_queue (next_attempt_at) WHERE resolved_at IS NULL;
