-- Token estimates: a project estimates in story points or tokens, and agents report the context a task really used.
ALTER TABLE project ADD COLUMN estimate_unit text NOT NULL DEFAULT 'points'
    CONSTRAINT ck_project_estimate_unit CHECK (estimate_unit IN ('points', 'tokens'));
ALTER TABLE work_item ADD COLUMN estimate_tokens bigint
    CONSTRAINT ck_work_item_estimate_tokens CHECK (estimate_tokens BETWEEN 0 AND 999000000000000);

-- One row per report of a task.
CREATE TABLE task_context_report (
    id           uuid PRIMARY KEY,
    work_item_id uuid NOT NULL REFERENCES work_item (id),
    used_k       int NOT NULL CHECK (used_k >= 0),
    start_k      int CHECK (start_k >= 0),
    measured     boolean NOT NULL,
    compactions  int CHECK (compactions >= 0),
    reported_at  timestamptz NOT NULL
);
CREATE INDEX ix_task_context_report_work_item ON task_context_report (work_item_id);
