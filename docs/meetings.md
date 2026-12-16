# Meetings

A meeting is a recorded conversation a project keeps next to its work: a title, a start time, a transcript, a summary, attendees, links to the work it touched, files and a discussion. This page says what is built (SHIP-2339, with SHIP-2418 for external IDs and SHIP-2421 for sources). The design is in [`design/ship-2339-meetings.md`](../design/ship-2339-meetings.md).

## What it does

- A project admin turns Meetings on in Settings › General. It is off by default, and meetings are visible to every project member. The side menu shows **Meetings** after Retrospectives only while it is on.
- Meetings come in over MCP (`add_meeting`) or `POST /api/projects/{id}/meetings`. The UI has no Add button; an empty project shows a prompt to give an agent.
- The list (`/p/<key>/meetings`) is newest first, with filters for dates, attendee, meetings with no links and words in the title or summary. Transcripts are not searched.
- The meeting page (`/p/<key>/meetings/<key>`) has the summary, transcript, discussion, attendees, links, attachments and history. `/items/<key>` of a meeting redirects to it.
- A meeting with no links shows a banner until the first link is added. The banner is a reminder and stores nothing.
- A work item's Links section and `get_work_item` list the meetings linked to it (a `related` link, either direction), newest first.

## A meeting is a hidden work item

A meeting is a row in `work_item` with type `meeting`, plus a row in `meeting` for what is specific to it. That gives it a key from the project's number sequence (`SHIP-2400`), links, comments, attachments and a revision history for free. `WorkItemTypeRules.IsHidden` keeps it out of backlogs, boards and search, like a BAU item.

- It has one state, **Recorded** (category completed). The States tab has no Meeting tab, and the state cannot be renamed or removed.
- It has no parent and no sprint (`ck_work_item_meeting_alone`).
- The transcript and summary live in `meeting`, never in `work_item.description` or a revision.
- Turning Meetings off hides the page, the menu item and the meeting links. Nothing is deleted.

## Code map

| Path | What |
|---|---|
| `src/ShipLean.Application/Features/Meetings/MeetingEndpoints.cs` | What each endpoint does: access check, the Meetings gate, the body check, the store. |
| `.../MeetingStore.*.cs` | `Add`, `Update`, `List`, `Get` and `Read` (the shared columns), `ExternalId` (the uniqueness rule). |
| `.../MeetingsGate.cs` | `IMeetingsGate`: `meetings_disabled` (403) when the project has Meetings off. |
| `.../AttendeeMatcher.cs` | Turns transcribed names into members. |
| `.../MeetingSources.cs` | The source values and the deep link to the original. |
| `.../MeetingLinks.cs` | `IMeetingLinks`: the meetings linked to a work item. |
| `src/ShipLean.WebApi/Features/Meetings/MeetingsController.cs` | `GET` and `POST /api/projects/{projectId}/meetings`, `GET` and `PATCH /api/meetings/{key}`. |
| `src/ShipLean.WebApi/Features/Mcp/Tools/Meetings/` | `add_meeting`, `get_meeting`, `list_meetings`, `update_meeting`. |
| `src/ShipLean.Client/src/features/meetings/` | The list, the meeting page, the editors and the disabled message. |

Every endpoint calls `IProjectAccess` first and then the gate, so a non-member gets `not_found` whatever the project's setting is. An unknown key and a key that is not a meeting are both `not_found`.

## Data

| Migration | What |
|---|---|
| `202611301000_meetings_meeting_type.sql` | The `meeting` type in the type checks, the Recorded state for every project, `project.meetings_enabled`, and the `meeting` and `meeting_attendee` tables. |
| `202612011000_meetings_external_id.sql` | `meeting.external_id` and a partial index on it. |
| `202612011100_meetings_source_provider.sql` | `meeting.source` becomes `plaud` or `other` (`ck_meeting_source`). Old free text was mapped: `Plaud` in any case to `plaud`, blank to none, anything else to `other`. |
| `202612151000_meetings_source_scribeworks.sql` | `ck_meeting_source` also allows `scribeworks`. |

`meeting_attendee` keeps the name as transcribed in `name_text` even when `user_id` is set, so a member can be turned back into text. Seed projects get their Recorded state from the seed, since migrations run first.

## Attendees

`AttendeeMatcher` links a name to a member only when exactly one active project member has it as their display name, first name or email (trimmed, case-insensitive). No prefixes or initials: a loose match would link the wrong person. A name with no match, or with several, stays text, and the result says how many members matched. Upload never guesses beyond that.

A person resolves a text attendee with **Match…** on the meeting page, which suggests a member by surname or email but never applies it. `update_meeting` does the same with `attendees` (a `position` and a `member_id`, or null to go back to text). A member who is not on the project is `validation` on `attendees`.

## Source and external ID

`source` is `plaud`, `scribeworks` or `other`, sent in any case; blank clears it. Anything else is `validation` on `source`. `MeetingSources.ExternalUrl` builds the link to the original, shown as an Open in Plaud or Open in ScribeWorks link and returned as `external_url` by `get_meeting`:

- A `plaud` meeting with an external ID links to the recording on Plaud's web app (the `f_` prefix of the ID is dropped).
- A `scribeworks` meeting with an external ID links to `<SHIPLEAN_SCRIBEWORKS_URL>/recordings/<id>`, where the ID is the recording id the ScribeWorks MCP returns. Each ScribeWorks server has its own address, so there is no default: with the variable unset, the meeting keeps its source and ID but has no link. A path on the address is kept (`https://example.com/scribeworks` gives `https://example.com/scribeworks/recordings/<id>`). A value that is not an absolute http or https address stops startup.

A new provider is a new value in the check constraint, in `MeetingSource`, in `MeetingSources` and in the client's `meetingSources`.

`external_id` is the meeting's ID in the tool it came from, up to 255 characters. At most one meeting that is not removed has a given ID in a project, so an import can run twice without duplicates. The project lives on `work_item`, so no index can hold the rule. `MeetingStore.ExternalId` checks it while the transaction holds the project row (the key reservation of an add, or `SELECT … FOR UPDATE` on an update). A clash is `external_id_taken` (409). `list_meetings` takes `external_id` to find the meeting an import already added.

## Editing, redaction and history

`PATCH /api/meetings/{key}` and `update_meeting` take the fields to change and a `revision`; a stale revision is a `conflict`. A request that changes nothing leaves the revision alone. The start can be sent as `startedAt` or as a local date and time in the viewer's zone, not both.

Replacing a transcript or summary is a hard overwrite. The old text is not kept in any revision, search row or log line, and backups age out. History records only "edited" with who and when (`meeting.transcript_edited_at` and `_by` hold the last editor). A title change and an attendee change are recorded with their values. The editor offers **Redact selection**, which replaces the selection with `[redacted]` and saves through the same PATCH. Both dialogs warn that it cannot be undone.

The transcript is stored exactly as given. When its lines start `[hh:mm:ss] Name:` the page shows time, speaker and text in three columns; that is display only.

## MCP tools

| Tool | Scope | Does |
|---|---|---|
| `add_meeting` | write | Records a meeting. Needs `title` and `started_at` with an offset. Takes `payload` for a large transcript. |
| `get_meeting` | read | One meeting by key. The transcript only with `include_transcript`; otherwise its line and word counts and a short preview. |
| `list_meetings` | read | The list with the page's filters. Never returns a transcript or summary. |
| `update_meeting` | write | Edits a meeting. See [mcp.md](mcp.md#meeting-tools). |

All four answer `meetings_disabled` when the project has Meetings off. `MeetingSummaryGuidance` is the text both writing tools give an agent about how to write a summary.

## Events and analytics

Adding a meeting publishes `WorkItemCreated` on the project bus ([events.md](events.md)). The usage events are `meeting.added`, `meeting.viewed`, `meeting.updated`, `meetings.listed`, `meeting.transcript_edited`, `meeting.attendee_resolved`, `meeting.source_set`, `meeting.duplicate_refused` and `meetings.setting_changed`; [analytics.md](analytics.md) says what each is read against.
