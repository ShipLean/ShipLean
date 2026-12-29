Seed data, applied last (in file-name order) by test fixtures and `scripts/db-reset.sh`. The app itself never applies the seed.

The seed is the world drawn in `design/screens/shared.js`. Ids are deterministic and all listed in
`src/ShipLean.TestSupport/SeedIds.cs` (pinned to `src/ShipLean.Client/src/seedIds.ts`); the scheme is in the pinned shapes README.

| File | Content |
|---|---|
| `0001_instance_and_users.sql` | Instance settings; Joel (id `TemporaryUser.JoelId`), Priya, Tom, Mei, Sam, Ana. Joel and Tom are instance admins, Ana must change her password. No avatar photos. Passwords: `SeedIds.Passwords` (hashes are ASP.NET Core Identity v3) |
| `0002_projects_members_states.sql` | SHIP, PAY, MOB, DATA, OPS, PART; members (Joel is in every project but PART, admin of SHIP and MOB); SHIP's states from `refs.json` (custom Bug `Triaged`, Task `In review`); default states for the others |
| `0003_sprints_and_capacity.sql` | SHIP Sprints 19-26 and the capacity rows (none for Joel) |
| `0004_boards.sql` | SHIP's four boards (the pinned `board-settings.*.json` verbatim); the other projects get default boards generated from their states |
| `0005_ship_work_items.sql` | SHIP's epics, features, stories, bugs and tasks (SHIP-90..183), each with revision 1 generated from its row |
| `0006_import_job.sql` | MOB's Jira connection (no token) and the finished import `MOBILE -> MOB` |
| `0007_accounts_and_first_run_projects.sql` | Users in every account status, an active user in no project, the Jira import attribution user, ARCH (no active admin) and EMPT (empty); see below |
| `0008_metric_history.sql` | History items and revisions behind Sprints 19-23's committed/completed points and Sprint 24's burndown (see "Metric history") |
| `0009_comments.sql` | Two comments by Joel on SHIP-90 (`SeedIds.Comments`): routes keyed on a comment id need one; the second is for archive tests |
| `0010_attachments.sql` | Two text attachments by Joel on SHIP-90 (`SeedIds.Attachments`); rows only, their bytes are in `SeedAttachmentBlobs` (TestSupport) for tests that pin an in-memory blob store |
| `0016_ship_design.sql` | Turns Design on for SHIP only; four attachments by Joel on SHIP-104 (`SeedIds.Design`): a dashboard page, its stylesheet, and its light and dark pictures (1280x800). The bytes are files under `src/ShipLean.LocalEnvironment/Blobs/Files/design`, and each `size_bytes` is the file's length |
| `0019_ship_demo_media.sql` | One video by Joel on SHIP-101 (`SeedIds.Attachments.Ship101Video`): eight silent seconds of that dashboard, H.264 1280x720, faststart, from `Blobs/Files/demo` |
| `0011_feature_editor_links.sql` | Two URL links by Joel on SHIP-101, a Feature (`SeedIds.Links`): a GitHub pull request with a stored preview (its image and favicon blobs are in `SeedAttachmentBlobs`) and a page link for archive tests; routes keyed on a link id need them |
| `0012_asks.sql` | Open decisions D1-D4 and questions Q1-Q2 on SHIP-124, Tom's Story (`SeedIds.Asks`), each with its raised or asked event: the access sweep's asks rows (D1 confirm, D2 change, D3 withdraw, D4 discuss, Q1 answer, Q2 withdraw). Tom owns the item, so tests acting as Joel, Mei, Priya or Kai never wait on them |
| `0013_inbox.sql` | Tom's Inbox (`SeedIds.Inbox`): SHIP-103 assigned to Tom with a status line verified 5 days before `today` (stale); SHIP-104 assigned to Tom with a status line verified at the start of `today` (each one's revision 1 rewritten to carry the assignee); two comments by Priya on SHIP-124 naming `@Tom Okafor`, one mention `open`, one `seen` |
| `0014_phone_screens.sql` | The phone app's screens (`SeedIds.Screens`): SHIP-102 (`atRisk`) and SHIP-108 (`blocked`, status line "blocked on the sign-in decision") assigned to Tom, health set by Tom at the start of yesterday (revision 1 of each rewritten to carry the assignee); Joel's person retro on Sprint 24 with one `improve` point, which Priya supports (live); Tom's `feature_digest_seen` for SHIP at the start of `today` - 2 days |
| `0015_ship_meeting.sql` | Turns Meetings on for SHIP only and seeds the meeting SHIP-88 "Sprint planning" (`SeedIds.WorkItems.ShipMeeting`): a hidden `meeting` work item in SHIP's Recorded state, its transcript and summary, two attendees (`SeedIds.MeetingAttendees`: Joel as a member, `Matt (Contoso)` as text) and one related link to SHIP-101 (`SeedIds.Links.ShipMeetingRelated`). Its key is a free number below the epics, so `next_item_number` stays 184 |
| `0018_ship_rituals.sql` | Turns Rituals on for SHIP only and seeds two rituals (`SeedIds.Rituals`), both saved by Joel: `RitualNightly` (daily at 02:00 UTC, on) with two runs skipped as `missed`, `RitualRunMissed` the newer; `RitualLongName` (off, a name over 80 characters, no runs). SHIP has no agent connection and no session |
| `0020_ship_repository.sql` | SHIP's repository (`https://github.com/ShipLean/ShipLean`, `main`). No agent connection: LocalHost adds one on fresh data |
| `0021_ship_finished_work.sql` | Finished work for Inspection: histories for SHIP's Closed tasks, new Closed tasks SHIP-53..60, Closed bugs SHIP-61..66, commit and merged pull request links |

## Accounts and first-run projects (`0007`)

Status is derived as the pinned shapes README says (`disabled`, then `noPassword`, `locked`, `oneTimePassword`, `active`). Ids are pinned in `me.json`.

| User | Status | Why it exists | Projects |
|---|---|---|---|
| Ravi Menon | `oneTimePassword` | Must change the password at first sign-in (`ravi-dev-password`) | PAY |
| Dana Whitfield | `noPassword` | Created by the MOB import (`created_at` = the import job's start); no password yet | MOB, PART |
| Lee Park | `disabled` | Disabled 55 days ago; the only admin of ARCH | ARCH (admin), OPS |
| Jo Becker | `locked` | 10 failed sign-ins, locked until the end of tomorrow (UTC), not `now() + n`, because the test-database template is cached per UTC day | MOB |
| Kai Moreno | `active` | An active user in no project (the first-run state) | none |
| Jira import | `disabled` | Attribution user for imported history whose author cannot be matched; never signs in, never counts as an admin | none |

| Project | Content |
|---|---|
| `ARCH` Legacy Billing | Lee Park is its only admin (disabled, so no active admin), Mei a member. Default states and boards, no sprints, one Feature and four Stories (ARCH-1..5, next number 6), each with revision 1 |
| `EMPT` Research | Joel admin, Priya member. Default states and boards; no work items, no sprints, next number 1 |

## Relative dates

Nothing is a date literal. `today` is the UTC date the seed runs (`(now() AT TIME ZONE 'utc')::date`, never `current_date`).
`anchor` is the latest working day (Mon-Fri) on or before `today`. Sprint 24 starts 3 working days before `anchor` and ends 13 days
later (two calendar weeks, so its start weekday varies with the run date). Sprint N starts `Sprint 24 start + (N - 24) * 14 days`.
Every other timestamp (item creation, closed times, the import job) is derived from the sprint dates or `today`.
Sprint status is not stored; the server derives it. Sprints 19-23 have `rollover_status = decided`, 24-26 null.

## Metric history (`0008`)

Semantics the script seeds to (the metric slice is pinned to these numbers; every figure derives from `revision` rows alone):

- **Committed** = story points of Stories and Bugs whose sprint was this sprint at the sprint's start (start date 00:00 UTC).
- **Completed** = points of Stories and Bugs whose state category became Completed while their sprint was this sprint, between its start and end, whenever they were added.
- Task points never count (SHIP-45 is a 3-point Task closed in Sprint 22).
- **Burndown** = remaining (committed + added - completed) points of Stories and Bugs at the end of each working day.

| Sprint | Committed | Completed | Carried to the next sprint | Added after the start |
|---|---|---|---|---|
| 19 | 18 | 16 | SHIP-34 (2) | none |
| 20 | 22 | 19 | SHIP-39 (5) | SHIP-40 (2, day 4) |
| 21 | 20 | 20 | none | none |
| 22 | 24 | 22 | SHIP-49 (5) | SHIP-50 (3, day 3) |
| 23 | 23 | 21 | SHIP-138 (2) | none |

Sprint 24 commits 21 and burns down 21 -> 18 -> 16 over working days 1-3 (SHIP-150 closes on day 2, SHIP-138 on day 3 at 15:00 UTC).

The history Stories and Bugs (SHIP-30..52) have **no parent**, so the Features' roll-ups stay as the design draws them (SHIP-45, a Task, sits under SHIP-46). They are Closed in the Stories board's Done column, so that column holds more cards than `board.html` draws: tests about "Show N older" count from the seed, not the design.

History items are SHIP-30..SHIP-52 (new, Closed, key numbers below 90, `next_item_number` unchanged); SHIP-118, 120, 124, 126, 131, 138 and 150
(existing) get a real history: their revision 1 is rewritten as the creation (state New, no sprint) and later revisions are appended.
A history item has: rev 1 `created` at `created_at`; a sprint revision (11:00 UTC on the last working day before the sprint starts, or
10:00 UTC on the day it was added); an Active revision; for a leftover, a sprint move at 17:00 UTC on the last working day before the next
sprint's start date; a Closed revision inside the sprint it closed in. All times are working days, computed from the sprint dates. SHIP-138
was carried from Sprint 23 (that move is a real revision) and now closes on Sprint 24's working day 3.

## What is not here

`board.html`'s page-local extras (SHIP-146, 148, 149, 152, 157) are not seeded. Revisions are keyed `(work_item_id, rev)`; nothing may
assume rev 1 is the latest. SHIP's other items still have a single revision, apart from the finished work of `0021`.

## Editing the seed

The seed SQL is edited directly; there is no generator in the repo. A new password hash comes from
`new PasswordHasher<object>().HashPassword(null!, password)` (`Microsoft.AspNetCore.Identity`), pasted into the SQL, with the plaintext
added to `SeedIds.Passwords`.
