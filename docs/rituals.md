# Rituals

A ritual is a prompt a project saves once and an agent runs on a schedule: a nightly dependency check, a Monday sweep of stale pull requests, a backlog tidy. Each start is a **run**, and the ritual lists its runs with what each one did.

This page says how to turn Rituals on, how to write a ritual, and why a run did or didn't start. The design, with every screen, is in [`design/ship-2676-rituals.md`](../design/ship-2676-rituals.md).

## Rituals and Automations

Both send a prompt to an agent. They differ in what starts it.

| | Automations | Rituals |
|---|---|---|
| Starts on | A work item changing state ([agents.md](agents.md#sending-an-item-to-an-agent-board-automations)) | A clock |
| The session belongs to | The work item | The ritual |
| Output | Comments and activities on the item | The session's activity log on the ritual's run. When the prompt tells it to, the agent creates or comments on items through MCP, if [the relay gives it ShipLean's MCP](#shiplean-items-from-a-run) |

A ritual's session has no work item. Anything that reads agent sessions may meet one without an item; in `get_agent_session`, `session.item` is null for it and `session.ritual` holds the ritual's name. A ritual session never posts a comment and never links a pull request to an item.

## Turning it on

Rituals is off for every project. A project admin turns it on in **Project settings › Rituals**. It needs an agent connection ([agents.md](agents.md)). With no live connection the box can't be ticked, and the tab links to Project settings › General, where the connection is chosen; saving it on through the API without one is a `validation` error on the field `ritualsEnabled`.

While it is on, the side menu has Rituals (`/p/:key/rituals`). While it is off the item is hidden, and every ritual route answers `rituals_disabled` (403).

Turning it off stops new runs and deletes nothing. A run that comes due while it is off is recorded as blocked with the reason `ritualsOff`.

| | Admin | Member |
|---|---|---|
| See rituals and their runs | Yes | Yes |
| Create and edit a ritual | Yes | No |
| Switch a ritual on or off | Yes | No |
| Run now, reply to a question, Stop, mark a run seen | Yes | No |
| Turn Rituals on or off for the project | Yes | No |

An admin-only route answers `forbidden` to a member. A ritual or run that doesn't exist, or belongs to another project, is `not_found`.

## Writing a ritual

New ritual takes:

- Name, 1 to 200 characters.
- Prompt, 1 to 20,000 characters. It is sent to the agent as the session's guidance.
- Schedule: see below.
- Agent connection. The project's connection unless you choose another one for this ritual, as in Automations.
- On, so a ritual can be saved switched off.

An empty Rituals page offers starters (Dependency check, Stale pull request sweep, Backlog tidy). A starter fills the form in for you to change.

### From an agent

A project admin can also ask an agent to create a ritual with the MCP tool `create_ritual` ([mcp.md](mcp.md)). The same people and the same limits apply as on the New ritual page: a member is `forbidden`, a project with Rituals off is `rituals_disabled`, and the name, prompt, schedule and connection go through the same checks. The agent sees a preview with the next runs first, and nothing is saved until it applies that preview. Scheduled runs act as the admin the agent works for. Editing, switching, Run now and replying to a run stay on the web.

### Picking a time

You pick a time in your own time zone. ShipLean converts it to UTC with the offset your zone has at the moment you save, and stores one UTC cron. Daylight saving is ignored on purpose: the stored UTC time doesn't move when your clocks change.

The picker offers:

| Kind | You choose |
|---|---|
| Every day | A time |
| Days of the week | Days (Sunday to Saturday) and a time |
| Monthly | A day of the month, 1 to 27, and a time |
| Every few hours | 1, 2, 3, 4, 6, 8 or 12 hours |
| Custom | A five-field cron, typed in **UTC** |

A ritual runs at most once an hour, the same rule as scheduled backups. A schedule that would run more often is refused, and the preview shows the error.

For example, **Weekdays at 02:00** saved from Bangkok (UTC+7) is stored as `0 19 * * 0-4`: 19:00 UTC on Sunday to Thursday. The days move because 02:00 in Bangkok is still the previous day in UTC. The preview beside the form lists the next runs in your zone and in UTC, so check it before you save.

When you open a ritual later, ShipLean reads the stored cron back in your zone. A cron that fits no picker option in your zone opens as Custom. Everyone else reads times in their own zone, with the UTC time beside it.

## Runs

Open a ritual to see its runs, newest first, 20 at a time. Each row says when it was due, what started it (the schedule, or a person's **Run now**), how long it took and a line about what happened. Run now starts a run at once. It also works on a ritual that is switched off, and it doesn't change when the next scheduled run is due. It is refused with `conflict` while a run of that ritual is live, with `blocked` when it can't start, and with `rate_limited` within a minute of the last Run now.

### Every state a run can have

| State | When | What to do |
|---|---|---|
| Starting | The run is created and waits for the agent to take it. | Nothing. |
| Working | The agent is on it. | Nothing. |
| Needs input | The agent asked a question ([below](#a-run-that-waits-for-an-answer)). | Reply, or Stop. |
| Completed | The agent finished. The row shows its closing message. | Nothing. |
| Failed | The agent reported an error, or the connection didn't take the job. | Open the run for the reason. A ritual's session gets no run-log link. Fix the cause. |
| Stale | The agent went quiet for 30 minutes. | Open the run. Check the relay and the agent. |
| Canceled | Someone pressed Stop. | Nothing. |
| Skipped | The run didn't start because of an earlier one, or because ShipLean was down. The reason says which. | See the reasons below. |
| Blocked | The run couldn't start. The reason says why. | See the reasons below. |

### Why a run was skipped

| Reason | Meaning | What to do |
|---|---|---|
| `stillRunning` | The previous run's session was still live when this one came due. | Nothing, unless the ritual is too slow for its schedule: then widen the schedule or shorten the prompt. |
| `waitingForAnswer` | The previous run asked a question and nobody answered. | Answer it or stop it. |
| `missed` | ShipLean was down when the time came, and the run was too late to start. | See [After ShipLean was down](#after-shiplean-was-down). |

### Why a run was blocked

A run is checked in this order, and the first failure is the reason.

| Reason | Meaning | What to do |
|---|---|---|
| `ritualsOff` | Rituals is off for the project. | Turn it on in Project settings › Rituals. |
| `actorLeft` | The person the run acts as is no longer a member. | Have an admin open the ritual and save it. See [Who a run acts as](#who-a-run-acts-as). |
| `noConnection` | The ritual has no live agent connection. A ritual uses its own connection, or the project's when it has none. | Choose a connection in the ritual, or in the project's settings when the ritual uses the project's. |
| `noRepository` | The project has no repository. | Set the repository on the project. |

A blocked run is not retried. The next time on the schedule is a new run.

### The mark in the side menu

Rituals in the side menu carries a mark when something needs an admin. It counts rituals, not runs. A ritual counts when one of its runs waits for an answer, or when a failed, stale or blocked run of it hasn't been opened yet. Opening a run clears it and every older run of that ritual. A member sees no mark.

## A run that waits for an answer

A ritual has no work item to comment on, so the question appears on the run, with **Send** and **Stop**. Only an admin can reply or stop. A reply is refused with `conflict` when the run isn't waiting for an answer, and Stop when the run isn't live.

A run that waits for an answer never times out. While it waits, every later run of that ritual is skipped with the reason `waitingForAnswer`. The ritual starts again when someone replies and the run ends, or someone stops it. The ritual's mark in the side menu stays until then.

## Who a run acts as

A scheduled run acts as the admin who last saved the ritual. That person is the session's creator, and for agent-relay it is the email checked against `RELAY_ALLOWED_USERS`. Run now acts as the admin who pressed it. The run page names the person.

If that person leaves the project, the next scheduled run is blocked with `actorLeft`. The ritual page shows that its run-as person is no longer a member. Any admin who opens the ritual and saves it becomes the person scheduled runs act as.

## More than one ShipLean node

Every node checks for due rituals. Each due time starts one run however many nodes there are: a node claims the ritual's row, and the database refuses a second run for the same ritual and due time. Times are compared with the database clock, never a node's own.

### After ShipLean was down

Runs missed while every node was down are not replayed. When a node finds several due times in the past, it starts the latest one if it is still within the late-start limit, and records the older ones as one skipped run with the reason `missed` and how many times it covers.

The limit is the smaller of half the schedule's interval and 6 hours. A run later than that is not started: its time is recorded as missed, and the run's line says so. For one missed time it reads "ShipLean was down until {time}, past the 6-hour limit for a late start." (the limit can also read "30-minute" or "90-minute"). For several it reads "{count} runs were missed while ShipLean was down." A latest time inside the limit follows the normal rules, so it is still skipped if the previous run waits for an answer.

## agent-relay

Rituals reach an agent through agent-relay, with `"shipleanMode": "ritual"` on the session. Two things have to be true:

1. The relay is new enough to know rituals. A relay without them refuses the session. Upgrade it.
2. The admin who last saved the ritual is on `RELAY_ALLOWED_USERS`. Add their email, as for [GitHub issue intake](github-issues.md) and [design review](design-review.md#the-agent-loop).

When either is wrong, the relay posts an error on the session, and the run ends as Failed with this text:

| Cause | Message |
|---|---|
| The person isn't on `RELAY_ALLOWED_USERS` | `agent-relay: <email> is not allowed to start sessions on this relay.` (`<email>` is the admin's email, or `an unknown user` when there is none) |
| A relay too old to know rituals | `agent-relay: this relay does not know the session's mode.` |

### ShipLean items from a run

By default a ritual's agent can't read or change ShipLean's work items: agent-relay starts it without any MCP server. If the prompt asks for items, the agent does the rest and says in its closing message what it couldn't do. Two of the starters need items: Backlog tidy for everything it does, and Dependency check for the stories about major versions.

To allow it, whoever runs the relay sets `RELAY_RITUAL_MCP_CONFIG` to an MCP config file that names this ShipLean, and signs in once on the relay's host. The relay's README has the steps under "Ritual sessions".

Every ritual on that relay then reads and writes ShipLean as the person who signed in, whoever the run acts as, in every project that person can open. Use an account that is a member of only the projects whose rituals need it.

## Writing a good prompt

A ritual runs with nobody watching, so the prompt has to make sense alone.

- One job. "Check for outdated packages and open one pull request for the safe updates" is a ritual. Three chores in one prompt make a run that is hard to read and slow to finish, and a slow run makes the next one `stillRunning`.
- Say what the last message should say. The closing message is the line each run shows in the list. Ask for the result in a sentence or two, and for the links: "End with how many packages are behind, and the pull request or item you opened." The text is shown as plain text with its line breaks.
- Say where the output goes. The session has no item. If you want an item or a comment, say which, and turn on [the relay's MCP setting](#shiplean-items-from-a-run): without it the agent can't make it.
- Say when to ask. To ask a question, the agent ends its turn with one fenced block, and agent-relay posts its text as the question:

  ````markdown
  ```shiplean-question
  Is 3.2 released, or should I compare the docs with 3.1?
  ```
  ````

  Any other final message is the closing message. Ask only when a wrong guess costs more than the wait, because every later run is skipped until someone answers. Tell the agent what to do instead when it can decide alone: "If you can't tell, compare with the latest release and say so."

## Demos of finished Features, on a schedule

A project with sprints off can make a demo video of each finished Feature. None starts by itself: a person presses **Create demo** on the Feature, or a ritual asks for them. For example, weekly:

````markdown
Make one demo video that is missing in project SHIP.

1. Call list_feature_demos with project SHIP, without_demo true and limit 50.
2. Skip every Feature whose demo status is requested or working. If none is left, say so and stop.
3. Pick one. Take a blocked one first, then none, then failed. Within one status, take the newest.
4. Call create_feature_demo with its key.
   - If it refuses because there is no retro analysis, run one as the refusal says, save it, and call create_feature_demo again.
   - If it then answers that an agent session is already making this demo, the demo was waiting and has started by itself. Stop there.
   - If it refuses for any other reason, note why, and pick the next Feature. Stop after three Features.
5. Follow the instructions it returns, all of them, and upload the video.

End with the Feature's key and the link to its demo page, or why there is no video.
````

The demo status that `list_feature_demos` gives:

| Status | What it means | What an agent does |
|---|---|---|
| `none` | There is no video, and no demo is on its way. | Call `create_feature_demo`. |
| `requested` | A demo is asked for and the upload link is out, but no new video has come back. It stays `requested` while an agent films after `create_feature_demo`. | Leave it. |
| `working` | An agent session is making it. | Leave it. |
| `blocked` | It waits for the Feature's retro analysis (`waits_for_analysis` is true), or it could not start (false). | Call `create_feature_demo`. |
| `failed` | The upload link expired, or the agent session ended, and no new video came back. | Call `create_feature_demo`. |
| `ready` | It has a video. With `waits_for_analysis` true, a newer demo waits for the analysis and the older video is still shown. | Nothing. |

`create_feature_demo` refuses a Feature with no retro analysis saved since it was finished. Run the analysis (`planning_guide`, part `retro_analysis`, with the Feature as the scope), save it and call again. If a demo was waiting, saving the analysis starts it by itself. The second call then answers that an agent session is already making this demo: stop there.

Three things to set up or know first:

- By default agent-relay gives a ritual's agent no access to ShipLean, so it can call neither tool. See [ShipLean items from a run](#shiplean-items-from-a-run).
- The ritual's own agent films the video. `create_feature_demo` starts no other agent, so the host it runs on needs what the instructions ask for: the project's code, a way to run the app, and the tools to record and narrate it.
- The ritual's agent may also run the retro analysis. That needs a sentence-embedding model on the host, and it adds action items to the backlog with nobody watching.

## Where to look

- Events the page publishes: `ritualChanged` in [events.md](events.md).
- What is counted, and how to read it: [analytics.md](analytics.md#rituals-weekly).
- Routes: [navigation.md](navigation.md).
