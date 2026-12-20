-- Rituals on SHIP only, with two rituals (SeedIds.Rituals), both saved by Joel. SHIP has no agent connection and no session here: tests rely on that.
-- RitualNightly runs daily at 02:00 UTC and has two runs skipped as missed (two nights ShipLean was down); RitualRunMissed is the newer.
-- RitualLongName is off, has a name over 80 characters and no runs. Times are relative to now(), on the UTC day, like the rest of the seed.
UPDATE project SET rituals_enabled = true WHERE key = 'SHIP';

INSERT INTO ritual (id, project_id, name, prompt, cron, connection_id, enabled, next_due_at, saved_by, saved_at, created_at)
SELECT '0000000f-0000-4000-8001-000000000001', project.id, 'Nightly dependency check',
       'Check the project''s dependencies for new releases and security advisories. Summarise what needs an update.',
       '0 2 * * *', NULL, true, (date_trunc('day', now() AT TIME ZONE 'utc') + interval '1 day 2 hours') AT TIME ZONE 'utc',
       '0199f000-0000-7000-8000-000000000001', now() - interval '3 days', now() - interval '3 days'
FROM project WHERE project.key = 'SHIP';

INSERT INTO ritual (id, project_id, name, prompt, cron, connection_id, enabled, next_due_at, saved_by, saved_at, created_at)
SELECT '0000000f-0000-4000-8001-000000000002', project.id,
       'Weekly sweep of stale pull requests, old branches and forgotten backlog items across every repository the project uses',
       'List the pull requests, branches and backlog items nobody has touched for a month, and say who last worked on each.',
       '0 9 * * 1', NULL, false, NULL,
       '0199f000-0000-7000-8000-000000000001', now() - interval '2 days', now() - interval '2 days'
FROM project WHERE project.key = 'SHIP';

INSERT INTO ritual_run (id, ritual_id, trigger, scheduled_for, started_by, acts_as, created_at, claimed_by_host, outcome, reason, missed_count, late_limit_minutes)
VALUES
    ('0000000f-0000-4000-8002-000000000001', '0000000f-0000-4000-8001-000000000001', 'schedule',
     (date_trunc('day', now() AT TIME ZONE 'utc') - interval '2 days' + interval '2 hours') AT TIME ZONE 'utc', NULL, '0199f000-0000-7000-8000-000000000001',
     (date_trunc('day', now() AT TIME ZONE 'utc') - interval '2 days' + interval '2 hours 1 minute') AT TIME ZONE 'utc', 'seed-node', 'skipped', 'missed', 1, 360),
    ('0000000f-0000-4000-8002-000000000002', '0000000f-0000-4000-8001-000000000001', 'schedule',
     (date_trunc('day', now() AT TIME ZONE 'utc') - interval '1 day' + interval '2 hours') AT TIME ZONE 'utc', NULL, '0199f000-0000-7000-8000-000000000001',
     (date_trunc('day', now() AT TIME ZONE 'utc') - interval '1 day' + interval '2 hours 1 minute') AT TIME ZONE 'utc', 'seed-node', 'skipped', 'missed', 1, 360);
