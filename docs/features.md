# What ShipLean does

- **Backlogs** at three levels: Stories, Features and Epics. A ranked list with add-at-top, a tree mode that shows parents, a filter builder, column options, and points and progress rolled up from the stories and bugs below (in a token project, [token estimates](estimates.md) instead of points).
- **Boards** over each backlog level: columns mapped to each type's states, WIP limits, split columns, a definition of done per column, swimlanes, card fields, style rules, tag colours and annotations. Each person can show or hide the tags on Full cards (Display tags), and filter by tag from a Tags menu, by clicking a tag on a card on a desktop, or from a link; the filter is kept in the page address. The Features and Epics boards roll children up onto the cards and can lane by Epic.
- **Sprints**: a planning mode with sprint sections stacked above the backlog, a forecast that fills each future sprint's remaining room, capacity entered per person and compared as a team total, a sprint backlog with burndown, a velocity chart, and a roll-over prompt for unfinished work at sprint end. A token project has no capacity, velocity, burndown or forecast: a sprint shows one total and what is left.
- **Taskboard**: the sprint's stories and bugs against the Task states, grouped by stories or by people, with its own styles and tag colours.
- **Feature board**: the Taskboard scoped to one Feature, with its stories and bugs from every sprint and the Backlog as rows and their tasks as cards, in sections for a parent Feature. Moves never change a sprint.
- **Work items** with fields, tasks, a Markdown discussion, links, attachments and a revision history. Saving over a teammate's change is a conflict with the changes since your revision, never a silent overwrite.
- **Without sprints**: a project admin can untick **Plan `<key>` in sprints** in Settings › General, or untick **Plan in sprints** on a new project ([Sprintless mode](#sprintless-mode)).
- **Project settings**: a permanent 2–4 letter project key (`SHIP-123`), working days, your own states per work item type, members, the folders that hold UI source (which decide when a plan needs a mock-up), whether estimates are in story points or tokens, and the velocity window used by the forecast.
- **Jira import**: one Jira project into one ShipLean project in five steps, with mapping, progress, an error log and re-runs. Jira Epics become Features; issue numbers are kept.
- **Instance admin**: users, one-time passwords, lockouts, instance admins, who may create projects, and a first admin bootstrapped from the environment.
- **Agents over MCP**: an AI agent (Claude Code, Cursor, Claude Desktop) connects to `/mcp`, the person approves it in the browser, and the agent reads and writes work items under its own name. See [Connecting an agent](agents.md).
- **State lock**: while a board automation's agent works, the item's state is locked, and the agent can name the next state when it finishes ([the state lock](agents.md#the-state-lock)).
- **Task changes**: a Task or Bug lists the commits it was done in, from GitHub or GitLab. People review the diff in ShipLean and comment on lines; Request changes sends the open comments back with the item to the next agent. See [Task changes](task-changes.md).
- **Meetings**: a project can keep meeting transcripts, summaries and attendees, linked to the work they touched. Agents add them over MCP. See [Meetings](meetings.md).
- **Pull request and issue links**: GitHub and GitLab webhooks link pull requests by key, show their state on the item and close it on merge. GitHub issues can open a conversation that ends in backlog work ([webhooks](webhooks.md), [GitHub issues](github-issues.md)).
- **Retrospectives**: agents and people log points per item, ShipLean groups them into themes, and action items are tracked to see whether they helped ([Retrospectives](retrospectives.md)).
- **Inspection**: lead time per task, escaped bugs, and agent runs with tokens per task ([Inspection](inspection-metrics.md)).
- **Ways of working**: the prompts that tell agents how to plan, brief, review and report, which a project admin can change and roll back ([Prompts](prompts.md)).
- **Sprint demos**: an agent makes a narrated video of what a sprint finished and the sprint's Demo tab plays it ([Sprint demos](sprint-demos.md)).
- **Feature demos**: with sprints off, a finished Feature can have a narrated video too. Someone presses **Create demo** on the Feature, or an agent asks for one, which a [ritual](rituals.md#demos-of-finished-features-on-a-schedule) can do on a schedule. ShipLean starts none by itself.
- **Findings**: counts of what people and agents use in the apps built with ShipLean, sent by two small libraries. Off until a project admin turns it on ([Findings](findings.md)).
- **Search**: lexical, with optional semantic ranking ([Search](search.md)).
- **Backups**: scheduled, encrypted backups to your own S3 bucket ([Backups](backups.md)).
- **Phone app**: a native phone app, alongside the mobile web layout ([Mobile](mobile.md), [Releasing the phone app](mobile-release.md)).

## The work item model

A **project** owns a team, a backlog, boards and sprints; access is checked per project, and instance admins get no implicit access. A **work item** is an Epic, Feature, Story, Bug or Task. Epics hold Features; Features hold Features, Stories and Bugs; Stories and Bugs hold Tasks. Every type has its own **states**, each in one **category** (Proposed, In Progress, Resolved, Completed or Removed), so boards map columns to states and the rest of the app reasons about categories. A project estimates in story points or in tokens ([Estimates](estimates.md)). Sprints are flat time boxes, with capacity per person in a points project. Nothing is hard-deleted: Removed is a state, everything else is archived. The one exception is [Findings](findings.md#retention): counts other apps sent are deleted when they are 13 months old. The full model, and the decisions behind it, are in [issue #1](https://github.com/joeldickson/ShipLean/issues/1).

## Sprintless mode

A setting on each project, on by default. With it off:

- **Task boards** takes the place of **Sprints** in the side menu. It lists the unfinished Features, each with its Feature board. A Feature under another unfinished one is on that one's board, and one in Triage isn't listed. A **No Feature** board holds the stories, bugs and tasks that have no Feature. Closed stories and bugs on that board are folded behind one line.
- The Epics, Features and Stories boards stay. The Stories board has no Sprint filter, and action items move there. They aren't on the No Feature board.
- Sprint planning, the Sprint field and filters, capacity, velocity, burndown and the forecast are hidden. Nothing forecasts in their place.
- Progress bars on Features and Epics show work done, in progress and not started.
- A sprint's Retro tab is hidden with its other pages. Search has no sprint filters, and Insights and Inspection count by week.
- Swimlanes and card styles that use Sprint are kept, and their Sprint part is ignored until sprints are back on. One that uses only Sprint matches nothing.
- Agents can't use the sprint tools ([MCP](mcp.md#sprints-off)).

A sprint that is running, or that has ended with unfinished work, has to be closed before the setting can be saved, and you choose where its unfinished work goes as you always do. Planned sprints are kept and hidden. The sprint pages are hidden too, so you can't watch a sprint's demo until sprints are back on.

Turning sprints off deletes nothing. Tick the box again and the sprints come back, with items still in the sprint they were in. An item's history, and a retrospective written in a sprint, still name that sprint.

## Screens

These are the reference designs. Every screen, in light and dark, is in the [design README](../design/README.md#shiplean-design-system).

| Stories backlog | Stories board |
|---|---|
| <picture><source media="(prefers-color-scheme: dark)" srcset="../design/screens/backlog.dark.png"><img alt="Stories backlog" src="../design/screens/backlog.light.png"></picture> | <picture><source media="(prefers-color-scheme: dark)" srcset="../design/screens/board.dark.png"><img alt="Stories board" src="../design/screens/board.light.png"></picture> |

| Sprint planning | Sprint taskboard |
|---|---|
| <picture><source media="(prefers-color-scheme: dark)" srcset="../design/screens/planning.dark.png"><img alt="Planning" src="../design/screens/planning.light.png"></picture> | <picture><source media="(prefers-color-scheme: dark)" srcset="../design/screens/taskboard.dark.png"><img alt="Taskboard" src="../design/screens/taskboard.light.png"></picture> |
