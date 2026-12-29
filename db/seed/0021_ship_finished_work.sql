-- Finished work on SHIP, so Inspection's lead time and quality pages have several points in their default range (the last six sprints).
--   Tasks: SHIP-174, 175, 177, 180, 181 (existing, Closed) get a real history, and SHIP-53..60 are new Closed tasks under Closed
--   stories and bugs of four Features. Each moves New, Active, In review, Closed, has a commit link and a merged pull request.
--   Bugs: SHIP-61..66 are new Closed bugs with no parent, sprint or points, some Caused by one of those tasks.
-- Every time is a working day computed from the sprint dates. Existing tasks keep their close time. The repository in the links is
-- fictional, and every commit link is stamped as checked so CommitCardMigration never asks a code host about it.
-- New items use key numbers below 90 and do not change project.next_item_number.

-- Working days (Mon-Fri) of every SHIP sprint, numbered from 1.
CREATE TEMP TABLE finished_day AS
SELECT substring(sp.name FROM '[0-9]+')::int AS sprint, row_number() OVER (PARTITION BY sp.id ORDER BY d.day) AS n, d.day
FROM sprint sp
JOIN project ON project.id = sp.project_id AND project.key = 'SHIP'
CROSS JOIN LATERAL (
    SELECT g::date AS day
    FROM generate_series(sp.start_date::timestamp, sp.end_date::timestamp, interval '1 day') AS g
    WHERE extract(isodow FROM g) <= 5
) AS d;

-- start_day/end_day: working days of the sprint it was worked in. started/committed: hours after midnight UTC on those days.
-- after_review: the commit came after the move to In review (rework). The sprint 24 rows close at their own seeded time.
CREATE TEMP TABLE finished_task AS
SELECT v.*
FROM (VALUES
  (55, 'Keep the guest address between steps', 120, 'priya', 20, 2, 10.0, 3, 9.5, false, 'Claude Code', 'Keep the guest address between checkout steps', false),
  (57, 'Verify the merchant with Apple Pay', 124, 'tom', 20, 6, 9.5, 6, 16.0, false, NULL, 'Verify the Apple Pay merchant', false),
  (53, 'Expire password reset links', 118, 'sam', 21, 3, 9.0, 3, 14.0, false, 'Cursor', 'Expire password reset links after an hour', false),
  (56, 'Look up a guest order by email', 120, 'mei', 21, 7, 13.0, 8, 15.0, true, 'Claude Code', 'Find a guest order by email address', false),
  (54, 'Reword the reset email', 118, 'ana', 22, 3, 10.0, 3, 14.5, false, NULL, 'Reword the password reset email', false),
  (58, 'Store the order currency on receipts', 126, 'ana', 22, 6, 9.0, 7, 12.0, false, 'Claude Code', 'Store the order currency on each receipt', false),
  (59, 'Count failed sign-ins per account', 131, 'mei', 23, 3, 9.0, 3, 16.0, false, 'Cursor', 'Count failed sign-ins per account', false),
  (60, 'Answer 429 with a retry time', 131, 'mei', 23, 7, 9.0, 7, 15.0, true, 'Claude Code', 'Answer 429 with a Retry-After header', false),
  (174, NULL, NULL, 'tom', 24, 1, 9.5, 2, 11.0, false, 'Claude Code', 'Recalculate totals when a coupon is removed', true),
  (175, NULL, NULL, 'mei', 24, 1, 10.0, 1, 16.0, false, NULL, 'Compare address lookup providers', true),
  (177, NULL, NULL, 'sam', 24, 1, 9.0, 2, 10.5, false, 'Cursor', 'Register a passkey with WebAuthn', true),
  (180, NULL, NULL, 'ana', 24, 1, 13.0, 1, 17.0, false, NULL, 'Put passkey sign-in behind a flag', true),
  (181, NULL, NULL, 'ana', 24, 1, 11.0, 2, 9.0, false, 'Claude Code', 'Add the order confirmation email template', true)
) AS v (number, title, parent_number, assignee, sprint, start_day, started_hour, end_day, committed_hour, after_review, agent_name, subject, existing);

-- The new tasks, in their final (Closed) state. Times and revision numbers are set below.
INSERT INTO work_item (id, project_id, number, key, type, title, state_id, assigned_to, priority, backlog_order, parent_id, parent_type,
                       tags, revision, created_by, created_at, changed_by, changed_at, state_changed_at)
SELECT format('00000005-0000-4000-8001-%s', lpad(t.number::text, 12, '0'))::uuid, project.id, t.number, 'SHIP-' || t.number, 'task', t.title,
       closed.id, person.id, 2, lpad((30000 + t.number * 10)::text, 8, '0'), parent.id, parent.type, '{}'::text[], 1, creator.id,
       created.at, person.id, created.at, created.at
FROM finished_task t
JOIN project ON project.key = 'SHIP'
JOIN state closed ON closed.project_id = project.id AND closed.type = 'task' AND closed.name = 'Closed'
JOIN app_user person ON lower(split_part(person.name, ' ', 1)) = t.assignee
JOIN work_item parent ON parent.project_id = project.id AND parent.number = t.parent_number
JOIN app_user creator ON creator.id = '00000001-0000-4000-8000-000000000002'
JOIN sprint first_sprint ON first_sprint.project_id = project.id AND first_sprint.name = 'Sprint 19'
CROSS JOIN LATERAL (
    SELECT ((first_sprint.start_date::timestamp + interval '9 hours') - interval '14 days' + t.number * interval '1 minute') AT TIME ZONE 'utc' AS at
) AS created
WHERE NOT t.existing;

-- When each task started, was committed, went to review and closed.
CREATE TEMP TABLE finished_time AS
SELECT w.id AS work_item_id, t.number, t.existing, t.agent_name, t.subject, w.assigned_to, w.created_at,
       (begun.day::timestamp + t.started_hour * interval '1 hour') AT TIME ZONE 'utc' AS started_at,
       (done.day::timestamp + t.committed_hour * interval '1 hour') AT TIME ZONE 'utc' AS committed_at,
       (done.day::timestamp + (t.committed_hour + CASE WHEN t.after_review THEN -2 ELSE 0.5 END) * interval '1 hour') AT TIME ZONE 'utc' AS reviewed_at,
       CASE WHEN t.existing THEN w.state_changed_at
            ELSE (done.day::timestamp + interval '17 hours') AT TIME ZONE 'utc' END AS closed_at
FROM finished_task t
JOIN project ON project.key = 'SHIP'
JOIN work_item w ON w.project_id = project.id AND w.number = t.number
JOIN finished_day begun ON begun.sprint = t.sprint AND begun.n = t.start_day
JOIN finished_day done ON done.sprint = t.sprint AND done.n = t.end_day;

-- An existing task's revision 1 (written by 0005 with its final state) becomes the creation: state New, at created_at.
UPDATE revision r
SET changed_at = f.created_at,
    changes = (SELECT jsonb_agg(CASE WHEN c.value ->> 'field' = 'state'
                                     THEN c.value || jsonb_build_object('to', initial.id, 'toLabel', initial.name)
                                     ELSE c.value END ORDER BY c.ord)
               FROM jsonb_array_elements(r.changes) WITH ORDINALITY AS c(value, ord))
FROM finished_time f
JOIN work_item w ON w.id = f.work_item_id
JOIN state initial ON initial.project_id = w.project_id AND initial.type = 'task' AND initial.name = 'New'
WHERE r.work_item_id = f.work_item_id AND r.rev = 1 AND f.existing;

-- Revision 1 of the new tasks: the creation, in field-ids order with snapshot labels.
INSERT INTO revision (work_item_id, rev, changed_by, changed_at, changes)
SELECT w.id, 1, w.created_by, w.created_at,
       (SELECT jsonb_agg(jsonb_build_object('field', v.field, 'from', NULL::jsonb, 'to', v.to_value,
                                            'fromLabel', NULL::text, 'toLabel', v.to_label) ORDER BY v.ord)
        FROM (VALUES
            (1, 'title', to_jsonb(w.title), NULL::text),
            (2, 'type', to_jsonb(w.type), NULL),
            (3, 'state', to_jsonb(initial.id), initial.name),
            (4, 'assignee', to_jsonb(w.assigned_to), person.name),
            (5, 'priority', to_jsonb(w.priority), NULL),
            (9, 'parent', to_jsonb(w.parent_id), parent.title)
        ) AS v (ord, field, to_value, to_label))
FROM finished_time f
JOIN work_item w ON w.id = f.work_item_id
JOIN state initial ON initial.project_id = w.project_id AND initial.type = 'task' AND initial.name = 'New'
JOIN app_user person ON person.id = w.assigned_to
JOIN work_item parent ON parent.id = w.parent_id
WHERE NOT f.existing;

-- Revisions 2 to 4: New to Active (by the agent, when there was one), to In review, to Closed.
INSERT INTO revision (work_item_id, rev, changed_by, changed_at, changes, agent_name)
SELECT f.work_item_id, m.rev, f.assigned_to,
       CASE m.rev WHEN 2 THEN f.started_at WHEN 3 THEN f.reviewed_at ELSE f.closed_at END,
       jsonb_build_array(jsonb_build_object('field', 'state', 'from', was.id, 'to', becomes.id, 'fromLabel', was.name, 'toLabel', becomes.name)),
       CASE WHEN m.rev < 4 THEN f.agent_name END
FROM finished_time f
CROSS JOIN (VALUES (2, 'New', 'Active'), (3, 'Active', 'In review'), (4, 'In review', 'Closed')) AS m (rev, was, becomes)
JOIN work_item w ON w.id = f.work_item_id
JOIN state was ON was.project_id = w.project_id AND was.type = 'task' AND was.name = m.was
JOIN state becomes ON becomes.project_id = w.project_id AND becomes.type = 'task' AND becomes.name = m.becomes;

UPDATE work_item w
SET revision = 4, changed_at = f.closed_at, state_changed_at = f.closed_at, changed_by = f.assigned_to
FROM finished_time f
WHERE w.id = f.work_item_id;

-- The commit card and the merged pull request of every finished task.
INSERT INTO work_item_link (id, source_id, link_type, title, url, committed_at, commit_migration_checked_at, created_by, created_at)
SELECT format('00000005-0000-4000-8004-%s', lpad((21000 + f.number)::text, 12, '0'))::uuid, f.work_item_id, 'url',
       'commit ' || left(sha.full_sha, 7) || ' ' || f.subject, 'https://github.com/acme/storefront/commit/' || sha.full_sha,
       f.committed_at, f.committed_at, f.assigned_to, f.committed_at
FROM finished_time f
CROSS JOIN LATERAL (SELECT md5('commit ' || f.number) || left(md5(f.subject), 8) AS full_sha) AS sha;

INSERT INTO work_item_link (id, source_id, link_type, url, kind, number, location, state, state_source, state_as_of, created_by, created_at)
SELECT format('00000005-0000-4000-8004-%s', lpad((22000 + f.number)::text, 12, '0'))::uuid, f.work_item_id, 'url',
       'https://github.com/acme/storefront/pull/' || (600 + f.number), 'githubPull', 600 + f.number, 'acme/storefront', 'merged', 'live',
       f.closed_at, f.assigned_to, f.committed_at
FROM finished_time f;

INSERT INTO link_state (url_key, url, state, title, as_of, source, merged_at)
SELECT link_url_key(l.url), l.url, 'merged', f.subject, f.closed_at, 'github', f.closed_at - interval '10 minutes'
FROM finished_time f
JOIN work_item_link l ON l.id = format('00000005-0000-4000-8004-%s', lpad((22000 + f.number)::text, 12, '0'))::uuid;

-- The bugs. filed_day/closed_day: working days of the sprint. cause: the task number a Caused by link points at.
CREATE TEMP TABLE finished_bug AS
SELECT v.*
FROM (VALUES
  (61, 'Guest address is lost after a declined card', 3, 20, 6, 8, 'priya', 55, false),
  (62, 'Old reset links still work for a day', 2, 21, 6, 7, 'sam', 53, false),
  (63, 'Receipt shows the currency code twice', 4, 22, 9, 10, 'ana', 58, false),
  (64, 'Lockout counter never resets', 2, 23, 5, 6, 'mei', 59, false),
  (65, 'Retry time is in the wrong unit', 3, 23, 8, 9, 'mei', 60, true),
  (66, 'Sign-in button shows with the flag off', 3, 24, 1, 2, 'ana', 180, false)
) AS v (number, title, severity, sprint, filed_day, closed_day, assignee, cause, found_before_release);

INSERT INTO work_item (id, project_id, number, key, type, title, state_id, assigned_to, priority, severity, found_before_release,
                       backlog_order, tags, board_column_id, board_column_done, column_order, revision, created_by, created_at,
                       changed_by, changed_at, state_changed_at)
SELECT format('00000005-0000-4000-8001-%s', lpad(b.number::text, 12, '0'))::uuid, project.id, b.number, 'SHIP-' || b.number, 'bug', b.title,
       closed.id, person.id, 2, b.severity, b.found_before_release, lpad((30000 + b.number * 10)::text, 8, '0'), '{}'::text[], 'col-done',
       false, lpad((30000 + b.number * 10)::text, 8, '0'), 2, person.id,
       (filed.day::timestamp + interval '10 hours') AT TIME ZONE 'utc', person.id,
       (fixed.day::timestamp + interval '14 hours') AT TIME ZONE 'utc', (fixed.day::timestamp + interval '14 hours') AT TIME ZONE 'utc'
FROM finished_bug b
JOIN project ON project.key = 'SHIP'
JOIN state closed ON closed.project_id = project.id AND closed.type = 'bug' AND closed.name = 'Closed'
JOIN app_user person ON lower(split_part(person.name, ' ', 1)) = b.assignee
JOIN finished_day filed ON filed.sprint = b.sprint AND filed.n = b.filed_day
JOIN finished_day fixed ON fixed.sprint = b.sprint AND fixed.n = b.closed_day;

INSERT INTO revision (work_item_id, rev, changed_by, changed_at, changes)
SELECT w.id, 1, w.created_by, w.created_at,
       (SELECT jsonb_agg(jsonb_build_object('field', v.field, 'from', NULL::jsonb, 'to', v.to_value,
                                            'fromLabel', NULL::text, 'toLabel', v.to_label) ORDER BY v.ord)
        FROM (VALUES
            (1, 'title', to_jsonb(w.title), NULL::text),
            (2, 'type', to_jsonb(w.type), NULL),
            (3, 'state', to_jsonb(initial.id), initial.name),
            (4, 'assignee', to_jsonb(w.assigned_to), person.name),
            (5, 'priority', to_jsonb(w.priority), NULL)
        ) AS v (ord, field, to_value, to_label))
FROM finished_bug b
JOIN project ON project.key = 'SHIP'
JOIN work_item w ON w.project_id = project.id AND w.number = b.number
JOIN state initial ON initial.project_id = project.id AND initial.type = 'bug' AND initial.name = 'New'
JOIN app_user person ON person.id = w.assigned_to;

INSERT INTO revision (work_item_id, rev, changed_by, changed_at, changes)
SELECT w.id, 2, w.changed_by, w.changed_at,
       jsonb_build_array(jsonb_build_object('field', 'state', 'from', initial.id, 'to', w.state_id, 'fromLabel', initial.name, 'toLabel', 'Closed'))
FROM finished_bug b
JOIN project ON project.key = 'SHIP'
JOIN work_item w ON w.project_id = project.id AND w.number = b.number
JOIN state initial ON initial.project_id = project.id AND initial.type = 'bug' AND initial.name = 'New';

INSERT INTO work_item_link (id, source_id, target_id, link_type, created_by, created_at)
SELECT format('00000005-0000-4000-8004-%s', lpad((23000 + b.number)::text, 12, '0'))::uuid, w.id, cause.id, 'causedBy', w.created_by, w.changed_at
FROM finished_bug b
JOIN project ON project.key = 'SHIP'
JOIN work_item w ON w.project_id = project.id AND w.number = b.number
JOIN work_item cause ON cause.project_id = project.id AND cause.number = b.cause;
