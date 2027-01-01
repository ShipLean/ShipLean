-- Findings: what people and agents use in the apps built with ShipLean. The project's switch, and the tables the collector writes.
ALTER TABLE project ADD COLUMN findings_enabled boolean NOT NULL DEFAULT false;
ALTER TABLE project ADD COLUMN findings_app_name text NULL;
ALTER TABLE project ADD COLUMN findings_salt uuid NOT NULL DEFAULT gen_random_uuid();

-- The collector finds a project by its app's name, so one name has one project with Findings on.
CREATE UNIQUE INDEX ux_project_findings_app_name ON project (lower(findings_app_name)) WHERE findings_enabled;

CREATE TABLE finding (
    id           bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    project_id   uuid NOT NULL REFERENCES project (id),
    at           timestamptz NOT NULL,
    received_at  timestamptz NOT NULL,
    source       text NOT NULL CHECK (source IN ('web', 'mcp')),
    installation text NOT NULL,
    name         text NOT NULL,
    number       double precision NULL,
    outcome      text NULL CHECK (outcome IN ('ok', 'error')),
    duration_ms  integer NULL,
    person       bytea NULL,
    agent        text NULL,
    browser      text NULL,
    os           text NULL,
    device       text NULL,
    language     text NULL,
    tags         jsonb NOT NULL DEFAULT '{}',
    library      text NOT NULL
);
CREATE INDEX ix_finding_project_at ON finding (project_id, at);
CREATE INDEX ix_finding_at ON finding (at);

CREATE TABLE finding_name (
    project_id uuid NOT NULL REFERENCES project (id),
    source     text NOT NULL,
    name       text NOT NULL,
    first_at   timestamptz NOT NULL,
    PRIMARY KEY (project_id, source, name)
);

CREATE TABLE finding_installation (
    project_id   uuid NOT NULL REFERENCES project (id),
    installation text NOT NULL,
    first_at     timestamptz NOT NULL,
    PRIMARY KEY (project_id, installation)
);
