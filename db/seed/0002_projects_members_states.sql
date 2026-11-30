-- Projects (SHIP as drawn, PAY, MOB, DATA, OPS, PART), their members and states.
-- Joel is a member of every project except PART. SHIP's next item number is 184 (settings screen).

INSERT INTO project (id, key, name, description, next_item_number, created_by, created_at)
VALUES
  ('00000002-0000-4000-8000-000000000001', 'SHIP', 'Storefront', 'The customer-facing storefront: checkout, sign-in and reporting.', 184, '00000001-0000-4000-8000-000000000002', ((now() AT TIME ZONE 'utc')::date - 120)::timestamp AT TIME ZONE 'utc'),
  ('00000002-0000-4000-8000-000000000002', 'PAY', 'Payments', 'Payment processing and payouts.', 1, '00000001-0000-4000-8000-000000000002', ((now() AT TIME ZONE 'utc')::date - 120)::timestamp AT TIME ZONE 'utc'),
  ('00000002-0000-4000-8000-000000000003', 'MOB', 'Mobile App', 'The mobile apps (imported from Jira project MOBILE).', 1285, '00000001-0000-4000-8000-000000000002', ((now() AT TIME ZONE 'utc')::date - 120)::timestamp AT TIME ZONE 'utc'),
  ('00000002-0000-4000-8000-000000000004', 'DATA', 'Data Platform', 'Pipelines and the analytics warehouse.', 1, '00000001-0000-4000-8000-000000000002', ((now() AT TIME ZONE 'utc')::date - 120)::timestamp AT TIME ZONE 'utc'),
  ('00000002-0000-4000-8000-000000000005', 'OPS', 'Internal Tools', 'Internal tooling and operations.', 1, '00000001-0000-4000-8000-000000000002', ((now() AT TIME ZONE 'utc')::date - 120)::timestamp AT TIME ZONE 'utc'),
  ('00000002-0000-4000-8000-000000000006', 'PART', 'Partner Portal', 'The partner-facing portal.', 1, '00000001-0000-4000-8000-000000000002', ((now() AT TIME ZONE 'utc')::date - 120)::timestamp AT TIME ZONE 'utc');

INSERT INTO project_member (id, project_id, user_id, role)
VALUES
  ('00000009-0000-4000-8001-000000000001', '00000002-0000-4000-8000-000000000001', '0199f000-0000-7000-8000-000000000001', 'admin'),
  ('00000009-0000-4000-8001-000000000002', '00000002-0000-4000-8000-000000000001', '00000001-0000-4000-8000-000000000002', 'member'),
  ('00000009-0000-4000-8001-000000000003', '00000002-0000-4000-8000-000000000001', '00000001-0000-4000-8000-000000000003', 'member'),
  ('00000009-0000-4000-8001-000000000004', '00000002-0000-4000-8000-000000000001', '00000001-0000-4000-8000-000000000004', 'member'),
  ('00000009-0000-4000-8001-000000000005', '00000002-0000-4000-8000-000000000001', '00000001-0000-4000-8000-000000000005', 'member'),
  ('00000009-0000-4000-8001-000000000006', '00000002-0000-4000-8000-000000000001', '00000001-0000-4000-8000-000000000006', 'member'),
  ('00000009-0000-4000-8002-000000000001', '00000002-0000-4000-8000-000000000002', '0199f000-0000-7000-8000-000000000001', 'member'),
  ('00000009-0000-4000-8002-000000000002', '00000002-0000-4000-8000-000000000002', '00000001-0000-4000-8000-000000000002', 'admin'),
  ('00000009-0000-4000-8002-000000000003', '00000002-0000-4000-8000-000000000002', '00000001-0000-4000-8000-000000000003', 'member'),
  ('00000009-0000-4000-8003-000000000001', '00000002-0000-4000-8000-000000000003', '0199f000-0000-7000-8000-000000000001', 'admin'),
  ('00000009-0000-4000-8003-000000000002', '00000002-0000-4000-8000-000000000003', '00000001-0000-4000-8000-000000000002', 'member'),
  ('00000009-0000-4000-8003-000000000003', '00000002-0000-4000-8000-000000000003', '00000001-0000-4000-8000-000000000003', 'member'),
  ('00000009-0000-4000-8004-000000000001', '00000002-0000-4000-8000-000000000004', '0199f000-0000-7000-8000-000000000001', 'member'),
  ('00000009-0000-4000-8004-000000000002', '00000002-0000-4000-8000-000000000004', '00000001-0000-4000-8000-000000000002', 'admin'),
  ('00000009-0000-4000-8004-000000000003', '00000002-0000-4000-8000-000000000004', '00000001-0000-4000-8000-000000000003', 'member'),
  ('00000009-0000-4000-8005-000000000001', '00000002-0000-4000-8000-000000000005', '0199f000-0000-7000-8000-000000000001', 'member'),
  ('00000009-0000-4000-8005-000000000002', '00000002-0000-4000-8000-000000000005', '00000001-0000-4000-8000-000000000002', 'admin'),
  ('00000009-0000-4000-8005-000000000003', '00000002-0000-4000-8000-000000000005', '00000001-0000-4000-8000-000000000003', 'member'),
  ('00000009-0000-4000-8006-000000000002', '00000002-0000-4000-8000-000000000006', '00000001-0000-4000-8000-000000000002', 'admin'),
  ('00000009-0000-4000-8006-000000000003', '00000002-0000-4000-8000-000000000006', '00000001-0000-4000-8000-000000000003', 'member');

-- SHIP's states are pinned in refs.json (including the custom Bug "Triaged" and Task "In review").
INSERT INTO state (id, project_id, type, name, category, sort_order)
VALUES
  ('00000003-0000-4000-8001-000000000101', '00000002-0000-4000-8000-000000000001', 'epic', 'New', 'proposed', 1),
  ('00000003-0000-4000-8001-000000000102', '00000002-0000-4000-8000-000000000001', 'epic', 'Active', 'inProgress', 2),
  ('00000003-0000-4000-8001-000000000103', '00000002-0000-4000-8000-000000000001', 'epic', 'Resolved', 'resolved', 3),
  ('00000003-0000-4000-8001-000000000104', '00000002-0000-4000-8000-000000000001', 'epic', 'Closed', 'completed', 4),
  ('00000003-0000-4000-8001-000000000105', '00000002-0000-4000-8000-000000000001', 'epic', 'Removed', 'removed', 5),
  ('00000003-0000-4000-8001-000000000201', '00000002-0000-4000-8000-000000000001', 'feature', 'New', 'proposed', 1),
  ('00000003-0000-4000-8001-000000000202', '00000002-0000-4000-8000-000000000001', 'feature', 'Active', 'inProgress', 2),
  ('00000003-0000-4000-8001-000000000203', '00000002-0000-4000-8000-000000000001', 'feature', 'Resolved', 'resolved', 3),
  ('00000003-0000-4000-8001-000000000204', '00000002-0000-4000-8000-000000000001', 'feature', 'Closed', 'completed', 4),
  ('00000003-0000-4000-8001-000000000205', '00000002-0000-4000-8000-000000000001', 'feature', 'Removed', 'removed', 5),
  ('00000003-0000-4000-8001-000000000301', '00000002-0000-4000-8000-000000000001', 'story', 'New', 'proposed', 1),
  ('00000003-0000-4000-8001-000000000302', '00000002-0000-4000-8000-000000000001', 'story', 'Active', 'inProgress', 2),
  ('00000003-0000-4000-8001-000000000303', '00000002-0000-4000-8000-000000000001', 'story', 'Resolved', 'resolved', 3),
  ('00000003-0000-4000-8001-000000000304', '00000002-0000-4000-8000-000000000001', 'story', 'Closed', 'completed', 4),
  ('00000003-0000-4000-8001-000000000305', '00000002-0000-4000-8000-000000000001', 'story', 'Removed', 'removed', 5),
  ('00000003-0000-4000-8001-000000000401', '00000002-0000-4000-8000-000000000001', 'bug', 'New', 'proposed', 1),
  ('00000003-0000-4000-8001-000000000402', '00000002-0000-4000-8000-000000000001', 'bug', 'Triaged', 'proposed', 2),
  ('00000003-0000-4000-8001-000000000403', '00000002-0000-4000-8000-000000000001', 'bug', 'Active', 'inProgress', 3),
  ('00000003-0000-4000-8001-000000000404', '00000002-0000-4000-8000-000000000001', 'bug', 'Resolved', 'resolved', 4),
  ('00000003-0000-4000-8001-000000000405', '00000002-0000-4000-8000-000000000001', 'bug', 'Closed', 'completed', 5),
  ('00000003-0000-4000-8001-000000000406', '00000002-0000-4000-8000-000000000001', 'bug', 'Removed', 'removed', 6),
  ('00000003-0000-4000-8001-000000000501', '00000002-0000-4000-8000-000000000001', 'task', 'New', 'proposed', 1),
  ('00000003-0000-4000-8001-000000000502', '00000002-0000-4000-8000-000000000001', 'task', 'Active', 'inProgress', 2),
  ('00000003-0000-4000-8001-000000000503', '00000002-0000-4000-8000-000000000001', 'task', 'In review', 'resolved', 3),
  ('00000003-0000-4000-8001-000000000504', '00000002-0000-4000-8000-000000000001', 'task', 'Closed', 'completed', 4),
  ('00000003-0000-4000-8001-000000000505', '00000002-0000-4000-8000-000000000001', 'task', 'Removed', 'removed', 5),
  ('00000003-0000-4000-8001-000000000601', '00000002-0000-4000-8000-000000000001', 'action', 'New', 'proposed', 1),
  ('00000003-0000-4000-8001-000000000602', '00000002-0000-4000-8000-000000000001', 'action', 'Active', 'inProgress', 2),
  ('00000003-0000-4000-8001-000000000603', '00000002-0000-4000-8000-000000000001', 'action', 'Closed', 'completed', 3),
  ('00000003-0000-4000-8001-000000000604', '00000002-0000-4000-8000-000000000001', 'action', 'Removed', 'removed', 4),
  ('00000003-0000-4000-8001-000000000701', '00000002-0000-4000-8000-000000000001', 'bau', 'New', 'proposed', 1),
  ('00000003-0000-4000-8001-000000000702', '00000002-0000-4000-8000-000000000001', 'bau', 'Active', 'inProgress', 2),
  ('00000003-0000-4000-8001-000000000703', '00000002-0000-4000-8000-000000000001', 'bau', 'Closed', 'completed', 3),
  ('00000003-0000-4000-8001-000000000704', '00000002-0000-4000-8000-000000000001', 'bau', 'Removed', 'removed', 4),
  ('00000003-0000-4000-8001-000000000801', '00000002-0000-4000-8000-000000000001', 'meeting', 'Recorded', 'completed', 1);

-- The other projects get the default states for every type, in the same id scheme:
-- 00000003-0000-4000-80PP-NNNNNNNNNNNN where N = type digit (epic 1 .. bau 7) then the two-digit order.
-- An Action item has four states (New, Active, Closed, Removed), so no Resolved; they follow the other types.
INSERT INTO state (id, project_id, type, name, category, sort_order)
SELECT format('00000003-0000-4000-80%s-%s', lpad(p.number::text, 2, '0'), lpad((t.digit * 100 + s.sort_order)::text, 12, '0'))::uuid,
       project.id, t.type, s.name, s.category, s.sort_order
FROM (VALUES ('PAY', 2), ('MOB', 3), ('DATA', 4), ('OPS', 5), ('PART', 6)) AS p (key, number)
JOIN project ON project.key = p.key
CROSS JOIN (VALUES ('epic', 1), ('feature', 2), ('story', 3), ('bug', 4), ('task', 5)) AS t (type, digit)
CROSS JOIN (VALUES ('New', 'proposed', 1), ('Active', 'inProgress', 2), ('Resolved', 'resolved', 3), ('Closed', 'completed', 4), ('Removed', 'removed', 5)) AS s (name, category, sort_order);

INSERT INTO state (id, project_id, type, name, category, sort_order)
SELECT format('00000003-0000-4000-80%s-%s', lpad(p.number::text, 2, '0'), lpad((600 + s.sort_order)::text, 12, '0'))::uuid,
       project.id, 'action', s.name, s.category, s.sort_order
FROM (VALUES ('PAY', 2), ('MOB', 3), ('DATA', 4), ('OPS', 5), ('PART', 6)) AS p (key, number)
JOIN project ON project.key = p.key
CROSS JOIN (VALUES ('New', 'proposed', 1), ('Active', 'inProgress', 2), ('Closed', 'completed', 3), ('Removed', 'removed', 4)) AS s (name, category, sort_order);

-- A BAU item has the same four states as an Action item, after it.
INSERT INTO state (id, project_id, type, name, category, sort_order)
SELECT format('00000003-0000-4000-80%s-%s', lpad(p.number::text, 2, '0'), lpad((700 + s.sort_order)::text, 12, '0'))::uuid,
       project.id, 'bau', s.name, s.category, s.sort_order
FROM (VALUES ('PAY', 2), ('MOB', 3), ('DATA', 4), ('OPS', 5), ('PART', 6)) AS p (key, number)
JOIN project ON project.key = p.key
CROSS JOIN (VALUES ('New', 'proposed', 1), ('Active', 'inProgress', 2), ('Closed', 'completed', 3), ('Removed', 'removed', 4)) AS s (name, category, sort_order);

-- A meeting has one state, Recorded, after the BAU states (type digit 8).
INSERT INTO state (id, project_id, type, name, category, sort_order)
SELECT format('00000003-0000-4000-80%s-%s', lpad(p.number::text, 2, '0'), lpad('801', 12, '0'))::uuid,
       project.id, 'meeting', 'Recorded', 'completed', 1
FROM (VALUES ('PAY', 2), ('MOB', 3), ('DATA', 4), ('OPS', 5), ('PART', 6)) AS p (key, number)
JOIN project ON project.key = p.key;
