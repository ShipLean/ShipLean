-- SHIP-2530 Design › Overview and Tokens: what ShipLean last read of a project's design system, one row per project.
-- A row for another repo_url or branch than the project's setting counts as absent. read_at is null on a row that was only claimed.
CREATE TABLE design_system (
    project_id    uuid        PRIMARY KEY REFERENCES project (id),
    repo_url      text        NOT NULL,
    branch        text        NOT NULL,
    status        text        NOT NULL CHECK (status IN ('unreadable', 'noManifest', 'broken', 'ok', 'stale')),
    problem       text,
    problem_sha   text,
    head_sha      text,
    sha           text,
    committed_at  timestamptz,
    read_at       timestamptz,
    reading       jsonb,
    rules_version int,
    next_read_at  timestamptz,
    lease_until   timestamptz,
    CHECK (status NOT IN ('ok', 'stale') OR reading IS NOT NULL)
);
CREATE INDEX ix_design_system_next_read ON design_system (next_read_at);
