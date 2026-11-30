-- One meeting on SHIP: SHIP-88, "Sprint planning" (SeedIds.WorkItems.ShipMeeting). A meeting is a hidden work item with the type 'meeting', no
-- parent and no sprint, in the project's one Recorded state, plus its meeting row, two attendees and one related link to the Feature SHIP-101.
-- The key is a free number below the epics (like the Action item SHIP-89), so project.next_item_number stays 184.
-- Attendees: Joel, a project member (name_text is still the name as transcribed), and "Matt (Contoso)", plain text.
-- SHIP is the only project with Meetings turned on.
UPDATE project SET meetings_enabled = true WHERE key = 'SHIP';

INSERT INTO work_item (id, project_id, number, key, type, title, state_id, priority, backlog_order, revision, created_by, created_at, changed_by, changed_at, state_changed_at)
SELECT '00000005-0000-4000-8001-000000000088', project.id, 88, 'SHIP-88', 'meeting', 'Sprint planning', state.id, 2, '90000088', 1,
       '0199f000-0000-7000-8000-000000000001', at.value, '0199f000-0000-7000-8000-000000000001', at.value, at.value
FROM project
JOIN state ON state.project_id = project.id AND state.type = 'meeting'
CROSS JOIN LATERAL (SELECT ((CASE extract(isodow FROM (now() AT TIME ZONE 'utc')::date - 1)::int
                                                 WHEN 7 THEN (now() AT TIME ZONE 'utc')::date - 3
                                                 WHEN 6 THEN (now() AT TIME ZONE 'utc')::date - 2
                                                 ELSE (now() AT TIME ZONE 'utc')::date - 1 END)::timestamp + interval '11 hours') AT TIME ZONE 'utc' AS value) AS at
WHERE project.key = 'SHIP';

INSERT INTO meeting (work_item_id, started_at, duration_minutes, source, transcript, summary)
SELECT '00000005-0000-4000-8001-000000000088', ((CASE extract(isodow FROM (now() AT TIME ZONE 'utc')::date - 1)::int
                                                 WHEN 7 THEN (now() AT TIME ZONE 'utc')::date - 3
                                                 WHEN 6 THEN (now() AT TIME ZONE 'utc')::date - 2
                                                 ELSE (now() AT TIME ZONE 'utc')::date - 1 END)::timestamp + interval '9 hours') AT TIME ZONE 'utc', 45, 'Plaud',
       E'Joel: Let''s start with checkout. Is the saved card picker ready for the sprint?\nMatt (Contoso): Our side is ready, we only need the sandbox keys.\nJoel: Good. Then Checkout v2 goes into this sprint and sign-in waits.',
       'Checkout v2 goes into the sprint once Contoso sends the sandbox keys; mobile sign-in waits for the next sprint.';

INSERT INTO meeting_attendee (id, work_item_id, sort_order, name_text, user_id)
VALUES
  ('0000000e-0000-4000-8001-000000000001', '00000005-0000-4000-8001-000000000088', 1, 'Joel', '0199f000-0000-7000-8000-000000000001'),
  ('0000000e-0000-4000-8001-000000000002', '00000005-0000-4000-8001-000000000088', 2, 'Matt (Contoso)', NULL);

INSERT INTO work_item_link (id, source_id, target_id, link_type, created_by, created_at)
SELECT '00000005-0000-4000-8004-000000000201', '00000005-0000-4000-8001-000000000088', '00000005-0000-4000-8001-000000000101', 'related',
       '0199f000-0000-7000-8000-000000000001', w.created_at
FROM work_item w WHERE w.id = '00000005-0000-4000-8001-000000000088';

INSERT INTO revision (work_item_id, rev, changed_by, changed_at, changes)
SELECT w.id, 1, w.created_by, w.changed_at,
       jsonb_build_array(
           jsonb_build_object('field', 'title', 'from', NULL, 'to', to_jsonb(w.title), 'fromLabel', NULL::text, 'toLabel', NULL::text),
           jsonb_build_object('field', 'type', 'from', NULL, 'to', to_jsonb(w.type), 'fromLabel', NULL::text, 'toLabel', NULL::text),
           jsonb_build_object('field', 'state', 'from', NULL, 'to', to_jsonb(w.state_id), 'fromLabel', NULL::text, 'toLabel', state.name))
FROM work_item w
JOIN state ON state.id = w.state_id
WHERE w.id = '00000005-0000-4000-8001-000000000088';
