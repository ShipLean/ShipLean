# Today on the web (SHIP-2228)

Mock-up for approval, not built. Screen: [`screens/today.html`](screens/today.html).

Built after SHIP-2227 (the phone screen). It reuses that Feature's cross-project read, live updates and decisions D1–D4, and adds only the web screen. **Those decisions and the phone screen were not available when this was drawn**, so the contents below come from SHIP-2228's description and need checking against SHIP-2227.

## What it shows

Entries from every project you can access, each an item, a pull request or an agent session, with its project key.

| Section | Holds |
|---|---|
| Done in the last 24 hours | Closed items, merged PRs, finished sessions. A rolling window, not the calendar day. |
| Now | Running sessions, active items, PRs in review. |
| Waiting on you | Decisions, questions and mentions, as the phone Inbox defines them ([`mobileapp/inbox.md`](mobileapp/inbox.md)). |

Clicking an item or session opens the work item; a PR opens the pull request.

## Questions to decide

| # | Question | Recommended (drawn) | Alternative |
|---|---|---|---|
| Q1 | Where does it sit? | A **Today** entry at the top of the side menu, above the project picker because it isn't about one project. Sign-in still lands where it does now, so opens are a choice and can be compared with the phone. | Make it the landing page after sign-in. |
| Q2 | How does it use the width? | **Two columns:** Done on the left; Waiting on you, then Now, on the right. At 900px and below, one column with Waiting on you first. | The phone's single column at every width (`?layout=single`). |

## States

`?state=quiet` (only Waiting on you has entries), `?state=empty`, `?offline` (Reconnecting). **Live update** in the Preview panel moves an entry from Now to Done in place, as a websocket event would. Loading and failed reads are not drawn.

## Measuring

- Record opens with the existing `screen.viewed` event, screen `today`, with `viewport`. Match whatever name and properties SHIP-2227 ships, so web and phone can be told apart and compared.
- Read, per week: Today opens on the web against Today opens on the phone, and each as a share of that client's `screen.viewed`. Compare the first 4 weeks after release week by week.
