# Meetings (SHIP-2339)

Teams already transcribe their meetings, but the transcripts end up in Plaud, Teams or Otter, away from the work they explain. **Meetings** keeps each one in the project, with its transcript, summary, attendees and files, linked to the work it touched, so people and agents can see where a decision came from. A meeting is a project-level record, not a work item (D1): it has no state, assignee, estimate or sprint and never shows on a board. An admin turns Meetings on per project, and it is off by default (D17).

These are mock-ups, being built on `feat/2339-meetings`. D1–D18 come from the spec and the plan (the spec, `meetings-spec.md`, is attached to SHIP-2339). Joel settled D19–D27 on 30 Nov 2026 in the Lavish review of these mock-ups, all as recommended. Every decision is recorded on SHIP-2339.

## Screens

| File | What it shows |
|---|---|
| `screens/meetings.html` | The Meetings page, `/p/<project>/meetings`: one row per meeting, newest first, grouped by week. Search covers titles and summaries only (D18). There are date-range and attendee filters, and a **No links** filter that is the post-processing queue (D4). |
| `screens/meeting.html` | One meeting, `/p/<project>/meetings/<key>` (`/items/<key>` redirects here, D16). The main column has Summary, Transcript and Discussion. The rail has Attendees, Links, Attachments and History. |
| `screens/meetings.css`, `screens/meetings-data.js` | Styles shared by both pages, and six sample meetings (SHIP-164 to SHIP-183, on the project's usual key sequence, D8). |
| `screens/shared.js` | The side menu gains **Meetings** after Retrospectives (D19). Meetings is off by default, so the item shows only on the meeting screens, or on any screen with `?meetings`. `?off` hides it. |
| `screens/feature.html` | `?links` scrolls to Links, which gains a **Meetings** group (D24). Add `&meetings` to show the nav item. |
| `screens/settings.html` | General gains a **Meetings** panel (D17). `?tab=general&meetings` outlines it, and `&off` shows it turned off. |

States:

| Query | State |
|---|---|
| `meetings.html` | The list: date, title and key, a one-line summary, attendees (member avatars, then names kept as text with a dashed initial), link and file counts, length and source |
| `…?unlinked` | The No links queue |
| `…?nomatch` | A search with no results. It says that transcripts aren't searched until SHIP-2340. |
| `…?empty` | No meetings yet. There is no Add button (D25); the page shows a prompt to give an agent instead. |
| `…?off` | Meetings turned off: no nav item, and the page says that existing meetings are kept |
| `meeting.html` | SHIP-181, a processed meeting with the transcript collapsed |
| `…?open` | The transcript open, laid out as time, speaker and text because its lines start `[hh:mm:ss] Name:` (D27) |
| `…?key=SHIP-183` | Just uploaded through `add_meeting`. It has no links, so a banner with four reminder steps shows until the first link (D20). |
| `…?resolve` | **Match…** on "T. Okafor": the member picker suggests Tom Okafor but doesn't apply it (D26). It is a bottom sheet on a phone. |
| `…?edit` | The transcript editor with its overwrite warning and **Redact selection** (D21) |
| `…?confirm` | "This can't be undone. The old text is gone for good." The dialog shows the change and what history keeps (D5, D15). Summary edits get the same dialog (D22). |
| `…?redacted` | After saving: `[redacted]` in place, and "Transcript edited" in History with only who and when |

| Screen | Light | Dark |
|---|---|---|
| Meetings | ![Meetings list, light](screens/meetings.light.png) | ![Meetings list, dark](screens/meetings.dark.png) |
| No links queue | ![No links queue, light](screens/meetings-unlinked.light.png) | ![No links queue, dark](screens/meetings-unlinked.dark.png) |
| No match | ![Search with no match, light](screens/meetings-nomatch.light.png) | ![Search with no match, dark](screens/meetings-nomatch.dark.png) |
| No meetings yet | ![Empty project, light](screens/meetings-empty.light.png) | ![Empty project, dark](screens/meetings-empty.dark.png) |
| Turned off | ![Meetings off, light](screens/meetings-off.light.png) | ![Meetings off, dark](screens/meetings-off.dark.png) |
| Meeting | ![SHIP-181, light](screens/meeting.light.png) | ![SHIP-181, dark](screens/meeting.dark.png) |
| Transcript open | ![SHIP-181 transcript, light](screens/meeting-open.light.png) | ![SHIP-181 transcript, dark](screens/meeting-open.dark.png) |
| Just uploaded | ![SHIP-183 not linked, light](screens/meeting-new.light.png) | ![SHIP-183 not linked, dark](screens/meeting-new.dark.png) |
| Match… | ![Match T. Okafor, light](screens/meeting-match.light.png) | ![Match T. Okafor, dark](screens/meeting-match.dark.png) |
| Redact | ![Transcript editor, light](screens/meeting-redact.light.png) | ![Transcript editor, dark](screens/meeting-redact.dark.png) |
| Overwrite? | ![Overwrite dialog, light](screens/meeting-redact-confirm.light.png) | ![Overwrite dialog, dark](screens/meeting-redact-confirm.dark.png) |
| Redacted | ![After the redaction, light](screens/meeting-redacted.light.png) | ![After the redaction, dark](screens/meeting-redacted.dark.png) |
| Feature Links | ![Meetings group in Links, light](screens/feature-meetings.light.png) | ![Meetings group in Links, dark](screens/feature-meetings.dark.png) |
| Setting | ![Meetings panel, light](screens/settings-meetings.light.png) | ![Meetings panel, dark](screens/settings-meetings.dark.png) |

On a phone (390 × 844, `mobile/screenshots.sh`), the list becomes two-line cards with the date and attendee filters behind **Filters**. The meeting page is one column in reading order: summary, attendees, links, files, transcript, discussion, history.

| Screen | Light | Dark |
|---|---|---|
| Meetings | ![Phone list, light](mobile/images/meetings.light.png) | ![Phone list, dark](mobile/images/meetings.dark.png) |
| Meeting | ![Phone meeting, light](mobile/images/meeting.light.png) | ![Phone meeting, dark](mobile/images/meeting.dark.png) |
| Match… | ![Phone Match sheet, light](mobile/images/meeting-match.light.png) | ![Phone Match sheet, dark](mobile/images/meeting-match.dark.png) |
| Redact | ![Phone transcript editor, light](mobile/images/meeting-redact.light.png) | ![Phone transcript editor, dark](mobile/images/meeting-redact.dark.png) |

## Decisions from the mock-up review (D19–D27, Joel, 30 Nov 2026)

| # | Question | Decided |
|---|---|---|
| D19 | Where Meetings sits in the side menu | After Retrospectives, before Inspection, and only when the project has meetings turned on |
| D20 | A banner on an unlinked meeting? | Yes: "Not linked to any work yet." with + Add link and four reminder steps (links, names kept as text, files shared in the call, anything to redact). It shows until the first link. The steps are reminders only and nothing is stored. |
| D21 | Help with redaction | Free editing of the raw text, plus **Redact selection**, which replaces the selection with `[redacted]`. Both save through the same PATCH. |
| D22 | The same "can't be undone" dialog for the summary? | Yes, with "Overwrite summary". The dialog shows the change (worked out in the browser), says that history keeps only who and when, and says that backups age out (D15). |
| D23 | Discussion on the meeting page? | Yes, under the transcript. It holds the work item comments on the meeting's key, so agents log there what they did with the meeting. |
| D24 | How linked meetings show in a work item's Links | Their own **Meetings** group inside the existing Links section, newest first, with the date where other rows show a state. Hovering a title shows its summary. |
| D25 | Add a meeting from the UI in v1? | No. Meetings come in over MCP, and the empty page shows a prompt to copy. |
| D26 | Does Match… suggest a member? | Yes. It highlights one member by surname or email local part, and never applies it on its own (upload still never guesses, D6). **Keep as text** is always available. |
| D27 | How the transcript is shown | When lines start `[hh:mm:ss] Name:`, it shows as three columns (time, speaker, text), with speakers who aren't members muted. Otherwise it is plain pre-formatted text. This affects display only; storage stays exactly as given (D9). |

## Notes for the build

- `--type-meeting` comes from SHIP-2339's tokens (C1). Until then the mock-ups fall back to `#0f8a9d`.
- D22, D23 and D24 add small scope beyond the spec: the summary dialog, the Discussion section, and the grouped Links rows.
- The overwrite dialog's change preview is client-side only. The server never keeps the old text (D5).
