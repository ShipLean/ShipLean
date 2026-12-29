# Agent run log (SHIP-2979)

Mock-up for approval, not built. Screen: [`screens/agent-runs-log.html`](screens/agent-runs-log.html).

Instance admins see every agent run on the install in one searchable list, under **Instance settings › Agents › Run log**. A run is one agent session (`agent_session`): implement, propose, demo, design and ritual. It is not the Agent runs of [SHIP-1463](ship-1463-agent-runs.md), which are traces of one Task's work.

## States

| Address | Shows |
|---|---|
| (none) | The list, newest first, 50 a page |
| `?run=3` | A delivery failure, seen by a project admin: detail and delivery tries |
| `?run=13` | An agent error, with its run log |
| `?run=4` | A run in a project you're a member of but don't administer |
| `?run=5` | A run in a project you're not in |
| `?status=failed` | Filtered |
| `?q=nothing` | No matches |
| `?empty` | No runs yet |

Under 900px a row is two lines, the selects sit behind **Filter**, and a run opens full screen.

## Decisions to confirm

Each is drawn as recommended. The issue has no description, so these are the choices it leaves open.

| # | Question | Drawn (recommended) | Other options |
|---|---|---|---|
| D1 | What is a run? | An agent session ShipLean started | Also SHIP-1463 traced runs: they live in the team's own trace store, which can't be listed and searched with these |
| D2 | What does an instance admin see of a project they're not in? | The run happened: project key, item key, state, kind, connection, person, times. No title, error, repository or log. **Join as admin** to see them | Hide those runs (then it isn't "every run"); show everything (breaks "instance admins get no implicit access") |
| D3 | Where does it sit? | A **Run log** sub-tab beside Connections | Below the connections on one page; its own instance tab |
| D4 | Inside a project, who sees what? | As the Agent panel does today (`AgentSessionVisibility`): members see the end sentence; delivery detail, delivery tries and the run log are for project admins | Instance admins see all of it |
| D5 | Can you act on a run here? | No, read only. Stop and Retry stay on the item | Stop on live runs |
| D6 | What does search cover? | Item key, title, person, connection and error text, only as far as your role shows them, so a match can't reveal hidden text | Also activity text (much larger index) |

## Contract notes for the build

- One read, keyset paged on `(created_at, id)`. Filters and search are applied on the server and kept in the address (`view=runs&q=&status=&connection=&project=&kind=&range=&run=`).
- The server leaves hidden fields out of the response. The client doesn't hide them.
- "Join as admin" is the existing Instance settings › Projects action.
- Tokens show only for Cursor runs, the one kind that records usage.
- Sessions on archived connections and ritual sessions (no work item) are listed.

## Measuring

- New events: `agent_runs_log.viewed`, `agent_runs_log.searched` (`outcome`, never the query) and `agent_runs_log.run_opened` (`end_reason`), each with `viewport`.
- Compare, per week for the 4 weeks after release: runs opened per Run log view; and Run log views against Connections views on the same tab.
- Baseline, the 4 weeks before release: Agents tab views per week.
