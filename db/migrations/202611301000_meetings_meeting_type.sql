-- The Meeting work item type (type id 'meeting'): a recorded meeting the project keeps with its transcript, summary and attendees. It is
-- stored as a hidden work item like BAU, so it gets a key, links, comments and attachments, but it is never shown as a work item. It stands
-- alone: no parent and no sprint (ck_work_item_meeting_alone), and ck_work_item_parent_type_allowed is left as it is, so no clause lets a
-- meeting have a parent or a task sit under one. The constraints that list the types are dropped and added again with 'meeting' in them,
-- and every project that already has states gets the one Recorded state. Migrations run before the seed, so a fresh database has no
-- projects here; the seed writes the Recorded state of its own projects.
-- The transcript and summary live in the meeting table, never in work_item.description or a history field.
ALTER TABLE state DROP CONSTRAINT state_type_check;
ALTER TABLE state ADD CONSTRAINT state_type_check CHECK (type IN ('epic', 'feature', 'story', 'bug', 'task', 'action', 'bau', 'meeting'));

ALTER TABLE work_item DROP CONSTRAINT work_item_type_check;
ALTER TABLE work_item ADD CONSTRAINT work_item_type_check CHECK (type IN ('epic', 'feature', 'story', 'bug', 'task', 'action', 'bau', 'meeting'));

ALTER TABLE work_item ADD CONSTRAINT ck_work_item_meeting_alone CHECK (type <> 'meeting' OR (sprint_id IS NULL AND parent_id IS NULL));

INSERT INTO state (id, project_id, type, name, category, sort_order)
SELECT gen_random_uuid(), p.id, 'meeting', 'Recorded', 'completed', 1
FROM project p
WHERE EXISTS (SELECT 1 FROM state st WHERE st.project_id = p.id AND st.type = 'story')
  AND NOT EXISTS (SELECT 1 FROM state a WHERE a.project_id = p.id AND a.type = 'meeting');

ALTER TABLE project ADD COLUMN meetings_enabled boolean NOT NULL DEFAULT false;

CREATE TABLE meeting (
    work_item_id         uuid PRIMARY KEY REFERENCES work_item (id),
    started_at           timestamptz NOT NULL,
    duration_minutes     integer CHECK (duration_minutes > 0),
    source               text,
    transcript           text,
    summary              text,
    transcript_edited_at timestamptz,
    transcript_edited_by uuid REFERENCES app_user (id)
);

-- name_text is the name as transcribed, kept when user_id is set so a member can be turned back into text.
CREATE TABLE meeting_attendee (
    id           uuid PRIMARY KEY,
    work_item_id uuid NOT NULL REFERENCES meeting (work_item_id),
    sort_order   integer NOT NULL,
    name_text    text NOT NULL,
    user_id      uuid REFERENCES app_user (id),
    UNIQUE (work_item_id, sort_order)
);
