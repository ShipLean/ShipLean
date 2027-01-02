# ShipLean design system

ShipLean's house style is the **Nord Frost (deepened)** palette, Inter for all text, **compact** density, and light and dark themes. A planning tool puts a lot of rows on screen at once, so it stays quiet and dense. Colour is used only where it carries meaning: actions, state categories and work item types.

The screens here are reference designs for every page of the v1 domain model: **Backlogs**, **Boards**, **Sprint backlog / planning**, **Sprint Taskboard**, the **work item form**, **Project settings** and **Jira import** ([#1](https://github.com/joeldickson/ShipLean/issues/1)). Each one is a single HTML file that opens directly in a browser, with no build step. Light and dark screenshots sit next to each file.

| File | What it is |
|---|---|
| `tokens.css` | Source of truth: CSS custom properties for colour, type, space and density, plus light/dark theming, work item type colours, state category colours and chart colours. |
| `design-system.json` | The manifest tools read: which token plays which role, the scales, the logo files and the screenshot folders. The format is [`docs/design-system.md`](../docs/design-system.md). |
| `tokens.json` | The same values in machine-readable form. |
| `screens/shiplean.css` | Shared chrome and controls (side menu, project picker, top bar with presence, toolbar, buttons, list table, rail, dialog, chips, capacity bar). Tokens only. |
| `screens/shared.js` | Shared sample data (project `SHIP`, five people, Sprints 21–26, Epics, Features and the Stories backlog, Sprint 24's tasks, each type's states, the projects list, who's viewing each screen) and helpers. Builds the side menu and top bar. Handles `?theme=` and `?shot`. |
| `screens/backlog.html` | **Stories backlog, List mode**: the ranked backlog with add-at-top, tree mode (show parents), the filter builder and column options, plus [selecting and adding many rows](#planning-many-rows-ship-255) (SHIP-255). `?state=selected\|paste\|modal\|add\|queue\|keys` opens those states. Its Preview panel simulates the real-time states. |
| `screens/features.html` | **Features and Epics backlogs** (`?level=epics`): the same list one and two levels up, with points and progress rolled up from the stories and bugs below. At the Features level, **+ New work item** opens the New Feature dialog (`?dialog=new`). |
| `screens/board.html` | **Stories board**: Kanban columns mapped to states per type, WIP limits, a split Ready column, definition of done, Expedite and Default swimlanes, card style rules and tag colours, and the pull rule on drag. |
| `screens/board-settings.html` | **Board settings** (Stories board): the settings dialog over the board, in the same shell as the Taskboard settings, with Columns (state mapping, WIP, split, definition of done), Swimlanes, Fields, Styles, Tag colours, Annotations and Card reordering. `?pane=` opens a section. |
| `screens/features-board.html` | **Features and Epics boards** (`?level=epics`): the board one and two levels up, with child roll-ups on the cards, Lanes by Epic (`?lanes=epic`), the inline child list (`?open=SHIP-101`) and the confirm before Done with open children (`?confirm=SHIP-102`). |
| `screens/work-item.html` | **Work item form**: one story (or a bug with `?key=SHIP-153`) with its fields, tasks, discussion, links, attachments and revision history, saved with Save. Its Preview panel simulates a 409 when a teammate saves first. |
| `screens/feature.html` | **Feature form** ([#2](https://github.com/joeldickson/ShipLean/issues/2)): Checkout v2 with Goal, the status band (State, Status, Verified at, Blocked by, Parked reason), the description with inline images, Links as cards with live state, grouped attachments, the Log and History. `?band=blocked\|parked\|edit`, `?menu=state`, `?edit`, `?drop` and `?addlink=og\|github\|private` open those states. |
| `screens/attachment.html` | **Markdown attachment**: an attached `.md` rendered on its own page under the work item, with its outline, which images resolved and the replace rule. `?view=source` shows the source. |
| `screens/attachment-video.html`, `ship-2486-video-attachments.md` | **Video attachment** (SHIP-2486, mock-ups, not built yet): a video attached to a work item plays on its attachment page in Video.js 10's Neutral skin themed with ShipLean tokens, with About this video, the item's other videos and Download. `?state=start\|speed\|error\|lists`. Under 900px it's the phone layout. The research and the screens are in the `.md`. |
| `screens/settings.html` | **Project settings**: General (locked project key, working days), States per type with categories, Members, Sprints & forecast (velocity window and override) Integrations and Demos (SHIP-303: Automatic demos, Demo brand, YouTube; its own Save, `?tab=demos&brand=default\|logo\|refused\|tokens-refused&yt=off\|connect\|pending\|refused\|connected`), with one Save for the whole page. |
| `screens/import.html` | **Jira import**: one Jira project into one ShipLean project in five steps (Connection, Jira project, Project key, Mapping, Run), with progress, an error log and re-runs. `?step=1..5` and `?run=done\|errors` open those states. |
| `screens/planning.html` | **Planning**: the Stories backlog in Planning mode, with sprint sections stacked above the Backlog, plus [the pull line and selecting many rows](#planning-many-rows-ship-255) (SHIP-255). `?state=selected\|drag\|conflict\|queue` and `?pull=N` open those states. |
| `screens/bulk.js`, `screens/bulk.css` | What the Stories backlog and Planning share for SHIP-255: selection, the action bar, Undo, estimates in the row, the item modal stand-in, add here, the paste review, the Before you plan strip and the keyboard. Their sample rows too, so these two screens have more backlog than `shared.js`. |
| `screens/sprint-backlog.html` | **Sprint backlog**: inside one sprint, with tasks, burndown, Ready to pick up and In progress now. |
| `screens/capacity.html` | **Capacity**: the team types a velocity for the sprint and each member's days available; capacity is velocity / people × days / working days, with public holidays lowering the default days. Only the team total is compared with the sprint. |
| `screens/sprints.html` | **All sprints**: the flat sprint list, the velocity chart and the New sprint form. |
| `screens/sprint-end.html` | **Close sprint**: the dialog the Close sprint button opens, for a sprint's unfinished work. |
| `screens/taskboard.html` | **Sprint Taskboard**: the sprint's stories and bugs × Task states, Group by Stories / People, and the Taskboard settings dialog. `?view=people` and `?dialog=settings[&pane=styles\|tags]` open those states. |
| `screens/feature-board.html` | **Feature board**: the Taskboard grid for one Feature's stories and bugs in any sprint, opened from **Task board** on the Feature form. A parent Feature gets one board section per Feature in its tree. `?key=SHIP-103` opens a parent Feature, `?view=people` groups by People. |
| `screens/feature-timeline.html` | **Feature timeline** (SHIP-1465, mock-up, not built): the Gantt chart of a Feature's execution after the fact, opened from the key dates in the Timeline section of `feature.html` (`?timeline`). One solid bar per task from Active to Resolved, review markers, dependencies, the critical path once Done, and **JSON for agents** (the `feature_timeline` MCP response). `?key=SHIP-101`, `?group=people\|tasks`, `?zoom=days`, `?select=<key>`, `?view=json`. Sample data and the view model in `timeline-data.js`, styles in `timeline.css`; decisions and the data sources in [`ship-1465-feature-timeline.md`](ship-1465-feature-timeline.md). |
| `screens/sprint-retro.html` | **Sprint Retro tab** (SHIP-82): every retrospective on items that finished or rolled over in the sprint. By category (Went well, Not in the plan, Went badly, Can be improved), grouped by theme, or By work item (`?view=items`) with each sub-agent's raw failure log. Points are post-its (SHIP-497). `?decide=open` shows only points to decide. Rail: coverage, action items, recurring themes. |
| `screens/sprint-demo.html` | **Sprint Demo tab** (SHIP-303): Sprint 23's demo video, after Retro. `?state=closable\|none\|blocked\|working\|failed\|ready\|youtube-unlisted\|youtube-private\|youtube-failed` (default ready). |
| `screens/retros.html` | **Retrospectives › Search** (SHIP-82): one row per point from every retro in the project, filtered by text, sprint, category, theme, level, author, decision, No sprint, Unthemed and Recurring; the selected point's whole retro on the right. Every filter is in the address, as in the real app (`?q=`, `?theme=`, …). At 900px and below, `search-touch.css`/`.js` (SHIP-730). |
| `screens/retros-features.html` | **Retrospectives › Features** (SHIP-497): one row per Feature with counts per category and how many points are decided, plus stories and bugs with no Feature. `?show=open\|waiting` filters. Under 600px it's a list (SHIP-728, `retro-features-touch.*`). |
| `screens/retro-item.html` | **Retrospectives › one item** (SHIP-497): all of a work item's retros on one board, with a retro filter, raw failure logs and, for a Feature, a row per story and bug. `?key=`, `?retro=`, `?decide=open`, `?dialog=action`, `?why=<point>` and `?adding=<item>:<category>` open those states. |
| `screens/retro-notes.html` | **Retro note states** (SHIP-497): every state of a point's post-it, side by side. A reference, not a page in the app. |
| `screens/decisions.html` | **Decisions and questions** (SHIP-922): the section near the top of the work item page with the decisions agents record (D1, D2…) and the questions they ask (Q1, Q2…). Confirm, Change (an alternative or your own answer), Discuss, Reply, Withdraw, the history under a decision, the History rail lines, the Feature roll-up of Stories waiting. `?state=waiting\|other\|unassigned\|change\|settled-change\|history\|reply\|discuss\|answered\|folded\|empty\|feature`. At 900px and below it uses `item-touch.*`; see [`mobile/decisions-review.html`](mobile/decisions-review.html). |
| `screens/retro-insights.html` | **Retrospectives › Insights** (SHIP-82, SHIP-497): Recurring themes, Action items (`?view=actions`) and Changes & impact (`?view=impact`). `?range=6\|3\|all\|w6\|w12` picks sprints or weeks, and `?tip=status\|verdict` opens a tooltip. |
| `screens/retro-cards.js`, `screens/retro-cards.css` | What every retro screen shares for SHIP-497: the post-it and its actions, the column with + Add, the aggregate rows, the action item dialog and the tooltips. |
| `screens/retro-data.js`, `screens/retro.css` | Sample retrospectives, themes, mentions per sprint and action items for the three retro screens, and their styles. || `screens/signin.html` | **Sign in**: cookie sign-in with no side menu, plus the states after it. `?state=error\|change\|signed-out\|ended\|no-projects`. |
| `screens/new-project.html` | **New project**: name, the permanent key (suggested, checked live, with free alternatives), start from defaults or another project's settings, members, working days and Sprint 1. |
| `screens/instance.html` | **Instance settings** (instance admins only): General (name, base URL, who can create projects), Users (add, reset password, unlock, admin, disable) and Projects (every project, Join as admin). `?tab=general\|users\|projects\|integrations` (Integrations: the YouTube OAuth client, SHIP-303). |
| `screens/instance-backups.html` | **Instance settings › Backups** (SHIP-743, mockup for approval, not built yet): every state stacked on one page, with numbered review labels between them: configured and healthy with the run history, not configured, the schedule helper (valid, invalid, too often), Amazon S3 and a custom http endpoint, the attachments toggle (off, on, disabled), health failing, overdue and never run, a run in progress, and a passphrase generation change. Content is the pinned `backup-*.json` shapes. It is taller than 900px, so its PNGs are shot full height (1440 wide, 2× scale, `?shot&theme=<light\|dark>`, Playwright `fullPage`); `screenshots.sh` would crop it. |
| `screens/profile.html` | **Your profile**: display name, optional photo and avatar colour (`?photo` opens with a photo), theme and density, password, your projects (Leave), sessions and saved views. |
| `mobile/` | **Touch shell** (SHIP-713): the frame under 900px (drawer, top bar, project picker sheet, full-screen quick search), its review page `mobile/index.html`, phone images in light and dark, and today's phone screenshots. Also the **work item page** on a phone (SHIP-714): `mobile/work-item.html`, built in `screens/item-touch.css` and `item-touch.js`. The **backlogs** on a phone (SHIP-716): `mobile/backlogs.html`. The **Feature board** on a phone (SHIP-722): `mobile/feature-board.html`, built in `screens/feature-board-touch.css` and `feature-board-touch.js`. See [Touch shell](#touch-shell-ship-713) and [`mobile/README.md`](mobile/README.md). |
| `mobileapp/` | **Native phone app** (epic SHIP-905, Feature SHIP-916): voice-first mock-ups of the work item, backlog, Feature board, retro, and install and setup (choosing the voice models), 50 states in light and dark at 390 × 844. Throwaway HTML on a small kit (`app.css`, `app.js`) over `tokens.css`; review page `mobileapp/index.html`, decisions and voice actions per area in `mobileapp/<area>.md`. See [`mobileapp/README.md`](mobileapp/README.md). |
| `ship-907-web-screens.md` | **Web screens the phone app adds** (SHIP-907, S5): the `/mobile/sign-in` confirm page for the app's browser handoff (`mobile/device-sign-in.html`), **Your profile › Signed-in devices** (`screens/profile.html`) and **Health** on Features (`screens/feature.html`, `features.html`, `features-board.html`). States, decisions C1–C6, V1–V6 and H1–H9 (Joel, 9 Nov 2026), CT baselines. See [Web screens for the phone app](#web-screens-for-the-phone-app-ship-907). |
| `screens/task-changes.html`, `ship-1460-task-changes.md` | **Task changes** (SHIP-1460, mockup for approval, not built yet): the commits a Task or Bug was done in, the Changes page with the diff and line comments, Approve and Request changes. Desktop only. `?view=task\|review`, `&item=bug`, `&state=empty\|compose\|commits\|split\|request\|approve\|outdated\|noaccess`. The data model, agent contract and decisions D1–D16 (Joel, 14 Nov 2026) are in the `.md`. See [Task changes](#task-changes-ship-1460). |
| `screens/agent-runs.html`, `ship-1463-agent-runs.md` | **Agent runs** (SHIP-1463, mockup for approval, not built yet): the runs of Claude Code, OpenAI CLI and Cursor on a Task, read from the team's ClickHouse or Tempo + Loki; the Run page with a waterfall (or an event timeline for log-only agents) and a span detail panel. Desktop only. `?view=task\|run`, `&run=claude\|openai\|cursor`, `&state=empty\|down\|zoom\|errors\|permission\|edit\|hidden\|truncated\|expired`. Screens and decisions D14–D22 (Joel, 14 Nov 2026: no cost and no span comments in v1) in the `.md`. See [Agent runs](#agent-runs-ship-1463). |
| `screens/inspection.html`, `ship-1398-inspection.md` | **Inspection** (SHIP-1398, mockup for approval, not built yet): a new top-level menu after Retrospectives with Overview, Lead time, Quality and Cost. Mean lead time per task (first Active to last commit) by sprint with a dot per task, quarter roll-ups, the drill-down into one sprint's tasks and Features, escaping bugs (wave 2) and tokens (wave 3). `?view=overview\|leadtime\|period\|quality\|cost\|json`, `&range=6\|q\|lq\|all`, `&cut=feature\|who`, `&p=s23&tab=features&select=<key>`, `&cadence=weeks`, `&coverage=low`, `&wave=1`. Sample data and the view model in `inspection-data.js`; decisions D1–D14 (Joel, 15 Nov 2026) in the `.md`. See [Inspection](#inspection-ship-1398). |
| `screens/meetings.html`, `screens/meeting.html`, `ship-2339-meetings.md` | **Meetings** (SHIP-2339, mock-ups, being built on `feat/2339-meetings`): a project-level record of each meeting, with its transcript, summary, attendees (members, or names kept as text) and files, linked to the work it touched. The list has search, a date range, an attendee filter and the **No links** queue. The meeting page has the summary, a collapsible transcript with **Redact selection** and a "can't be undone" overwrite, Match… for attendees, Links, Attachments and History. `meetings.html?unlinked\|nomatch\|empty\|off`, `meeting.html?open\|key=SHIP-183\|resolve\|edit\|confirm\|redacted`, `feature.html?links&meetings`, `settings.html?tab=general&meetings`. Decisions D19–D27 (Joel, 30 Nov 2026) are in the `.md`. See [Meetings](#meetings-ship-2339). |
| `screens/project-note.js`, `screens/project-note.css`, `ship-2459-welcome.md` | **First-time help** (SHIP-2459, mock-ups, not built yet). The **project note** is a corner card the first time you open a project: the current sprint, your work, the team, the project key and MCP URL, and Start here links. In your first project ever it's the last panel of the Welcome to ShipLean dialog. A project's creator gets a setup checklist with agent prompts instead. The ⓘ on the project button reopens it. **Section welcomes** do the same the first time you open Sprints, Retrospectives, Inspection, Ways of working or Settings, with a ? in the top bar to reopen. Loaded only with `?pnote=card\|first\|setup\|info` or `?swel=sprints\|retros\|inspection\|ways\|settings`, plus `&me=lee` (a new member). Decisions D1–D10 (Joel, 3 Dec 2026), with D11–D15 open, are in the `.md`. See [First-time help](#first-time-help-ship-2459). |
| `screens/design.html`, `screens/design.css`, `screens/design-data.js`, `screens/design-assets/`, `ship-2473-design-section.md` | **Design section** (SHIP-2473, mock-ups, not built yet): the project's design system, read from its repo and rated, with its tokens, components and current screens, plus the mock-ups marked on its Features. `?view=tokens\|components\|screens\|mockups\|mock\|item\|settings` and `?state=none\|stale` pick the page. `ship-2473-design-section.html` explains it with diagrams. |
| `screens/design-review.html`, `screens/design-review.css`, `screens/design-assets/setup-choices.html`, `ship-2551-design-review.md` | **Design review** (SHIP-2551, mock-ups, not built yet): an HTML design open in Design › Mock-ups with a Review panel, where people answer its choices, comment on its parts and send both to the connected agent. A working prototype: `?state=rest\|choice\|pick\|threads\|send\|working\|refused\|ready\|v4\|none`. `&review` on `design.html` turns it on in the list, the Feature, the attach dialog and Settings. `ship-2551-design-review.html` shows every screen with its decisions. `src/ShipLean.WebApi/Features/Mcp/Planning/Guide/design.md` is the text of the built-in `design` prompt that tells agents how to make these pages, adapted from Lavish (MIT). |
| `screens/cursor-connection-screens.html` | **Cursor cloud agent connection** (SHIP-2552, mock-ups, not built yet): A1–A6 Instance settings › Agents with a `cursor-cloud` connection (the row next to a relay, adding one on a pool, Cursor refusing the key, editing with the key kept and a live model list, Test connection refused, the form on a phone) and B1–B4 the Agent panel (a full pool with its reason and Retry, Retry while still full, the project at its live-session limit, B1 on a phone). Rendered from the client's real components; the PNGs (`instance-agents-cursor.*`, `agent-panel-capacity.*`, `cursor-agents-*`, `cursor-panel-*`) sit next to it. Decisions D1–D9 are on SHIP-2552. Model names and Cursor's wording for a full pool are samples. |
| `screens/prompts.html`, `screens/prompts-data.js`, `ship-744-prompts.md` | **Ways of working** (SHIP-744, built; a side-menu page since SHIP-2280, was Project settings › Prompts): every built-in prompt in workflow order (Intake → Sprint demo), when each runs, and a project's custom version of it: editor with placeholder checks and agent-specific `<claude-code>`/`<codex-cli>`/`<cursor>` sections, built-in updates, History, What the agent gets. `?state=edit\|tags\|custom\|merge\|revert\|history\|assembled\|member\|search`, `&prompt=<file>`, `&q=<text>`. The stage strip is the only stage picker, with prompt chips under it (SHIP-2280). `prompts-data.js` is the real prompt texts (regenerate with `node design/screens/prompts-data.mjs`). Decisions D1–D11 (Joel, 21 Nov 2026) and D12–D14 in the `.md`. See [Prompts](#prompts-ship-744). |
| `ship-1465-feature-timeline.md` | **Feature timeline** (SHIP-1465): how to read the chart, where each value comes from, the `feature_timeline` MCP response, review events (D15, open), what gets built and decisions D1–D15. |
| `screenshots.sh` | Regenerates `screens/<name>.<theme>.png` (1440×900, 2× scale) with headless Chrome. Variants (such as `taskboard-people`, `backlog-tree`, `work-item-bug`, `import-run`) shoot one screen in another state. |
| `logo/` | The logo: the mark, the light and dark lockups, and PNG exports. See [Logo](#logo). |

Open any screen and use the **Preview** panel (bottom left) to switch the theme. The panel is a review aid, not part of the design. `?theme=light|dark` forces a theme and `?shot` hides the panel.

| Screen | Light | Dark |
|---|---|---|
| Stories backlog (List) | ![Stories backlog, light](screens/backlog.light.png) | ![Stories backlog, dark](screens/backlog.dark.png) |
| Stories backlog · tree | ![Stories backlog with parents, light](screens/backlog-tree.light.png) | ![Stories backlog with parents, dark](screens/backlog-tree.dark.png) |
| Stories backlog · selected | ![Rows selected with the action bar, light](screens/backlog-selected.light.png) | ![Rows selected with the action bar, dark](screens/backlog-selected.dark.png) |
| Stories backlog · Add many | ![Paste review, light](screens/backlog-paste.light.png) | ![Paste review, dark](screens/backlog-paste.dark.png) |
| Stories backlog · add below a row | ![Add row below a focused row, light](screens/backlog-add.light.png) | ![Add row below a focused row, dark](screens/backlog-add.dark.png) |
| Stories backlog · item modal | ![Item modal over the backlog, light](screens/backlog-modal.light.png) | ![Item modal over the backlog, dark](screens/backlog-modal.dark.png) |
| Stories backlog · not estimated | ![Working through the rows with no estimate, light](screens/backlog-queue.light.png) | ![Working through the rows with no estimate, dark](screens/backlog-queue.dark.png) |
| Stories backlog · keys | ![Keyboard shortcuts, light](screens/backlog-keys.light.png) | ![Keyboard shortcuts, dark](screens/backlog-keys.dark.png) |
| Features backlog | ![Features backlog, light](screens/features.light.png) | ![Features backlog, dark](screens/features.dark.png) |
| Epics backlog | ![Epics backlog, light](screens/features-epics.light.png) | ![Epics backlog, dark](screens/features-epics.dark.png) |
| Stories board | ![Stories board, light](screens/board.light.png) | ![Stories board, dark](screens/board.dark.png) |
| Board settings · Columns | ![Board settings, Columns, light](screens/board-settings.light.png) | ![Board settings, Columns, dark](screens/board-settings.dark.png) |
| Board settings · Styles | ![Board settings, Styles, light](screens/board-settings-styles.light.png) | ![Board settings, Styles, dark](screens/board-settings-styles.dark.png) |
| Features board | ![Features board, light](screens/features-board.light.png) | ![Features board, dark](screens/features-board.dark.png) |
| Features board · by Epic | ![Features board with lanes by Epic and a child list open, light](screens/features-board-lanes.light.png) | ![Features board with lanes by Epic and a child list open, dark](screens/features-board-lanes.dark.png) |
| Features board · Done with open children | ![Confirm before moving to Done, light](screens/features-board-done-confirm.light.png) | ![Confirm before moving to Done, dark](screens/features-board-done-confirm.dark.png) |
| Epics board | ![Epics board, light](screens/epics-board.light.png) | ![Epics board, dark](screens/epics-board.dark.png) |
| Work item · story | ![Work item form, story, light](screens/work-item.light.png) | ![Work item form, story, dark](screens/work-item.dark.png) |
| Work item · bug | ![Work item form, bug, light](screens/work-item-bug.light.png) | ![Work item form, bug, dark](screens/work-item-bug.dark.png) |
| Feature form | ![Feature form, light](screens/feature.light.png) | ![Feature form, dark](screens/feature.dark.png) |
| Feature · Blocked | ![Feature blocked, light](screens/feature-blocked.light.png) | ![Feature blocked, dark](screens/feature-blocked.dark.png) |
| Feature · Parked, stale | ![Feature parked with a stale status, light](screens/feature-parked.light.png) | ![Feature parked with a stale status, dark](screens/feature-parked.dark.png) |
| Feature · State menu | ![Feature state menu, light](screens/feature-state-menu.light.png) | ![Feature state menu, dark](screens/feature-state-menu.dark.png) |
| Feature · Blocked needs Blocked by | ![Status editor with Blocked by required, light](screens/feature-status-edit.light.png) | ![Status editor with Blocked by required, dark](screens/feature-status-edit.dark.png) |
| Feature · Edit description | ![Description editor with a pasted image and an external image warning, light](screens/feature-edit.light.png) | ![Description editor with a pasted image and an external image warning, dark](screens/feature-edit.dark.png) |
| Feature · Drop files | ![Drop overlay with an outcome per file, light](screens/feature-drop.light.png) | ![Drop overlay with an outcome per file, dark](screens/feature-drop.dark.png) |
| Feature · Add link, public page | ![Add link with an Open Graph preview, light](screens/feature-link-og.light.png) | ![Add link with an Open Graph preview, dark](screens/feature-link-og.dark.png) |
| Feature · Add link, GitHub | ![Add link with a GitHub pull request card, light](screens/feature-link-github.light.png) | ![Add link with a GitHub pull request card, dark](screens/feature-link-github.dark.png) |
| Feature · Add link, private host | ![Add link to a private host, light](screens/feature-link-private.light.png) | ![Add link to a private host, dark](screens/feature-link-private.dark.png) |
| Markdown attachment | ![Markdown attachment rendered, light](screens/attachment.light.png) | ![Markdown attachment rendered, dark](screens/attachment.dark.png) |
| Markdown attachment · source | ![Markdown attachment source, light](screens/attachment-source.light.png) | ![Markdown attachment source, dark](screens/attachment-source.dark.png) |
| New Feature | ![New Feature dialog, light](screens/features-new.light.png) | ![New Feature dialog, dark](screens/features-new.dark.png) |
| Project settings · States | ![Project settings, light](screens/settings.light.png) | ![Project settings, dark](screens/settings.dark.png) |
| Jira import · Mapping | ![Jira import, Mapping, light](screens/import.light.png) | ![Jira import, Mapping, dark](screens/import.dark.png) |
| Jira import · Project key | ![Jira import, Project key, light](screens/import-key.light.png) | ![Jira import, Project key, dark](screens/import-key.dark.png) |
| Jira import · Run | ![Jira import, Run with errors, light](screens/import-run.light.png) | ![Jira import, Run with errors, dark](screens/import-run.dark.png) |
| Planning | ![Planning with the pull line, light](screens/planning.light.png) | ![Planning with the pull line, dark](screens/planning.dark.png) |
| Planning · selected | ![Rows selected with sums on the sprint buttons, light](screens/planning-selected.light.png) | ![Rows selected with sums on the sprint buttons, dark](screens/planning-selected.dark.png) |
| Planning · drag a selection | ![A selection dragged to a sprint header, light](screens/planning-drag.light.png) | ![A selection dragged to a sprint header, dark](screens/planning-drag.dark.png) |
| Planning · pull line over capacity | ![The pull line dragged past capacity, light](screens/planning-over.light.png) | ![The pull line dragged past capacity, dark](screens/planning-over.dark.png) |
| Planning · one row changed | ![A row left out of a bulk move and reported, light](screens/planning-row-changed.light.png) | ![A row left out of a bulk move and reported, dark](screens/planning-row-changed.dark.png) |
| Sprint backlog | ![Sprint backlog, light](screens/sprint-backlog.light.png) | ![Sprint backlog, dark](screens/sprint-backlog.dark.png) |
| Capacity | ![Capacity, light](screens/capacity.light.png) | ![Capacity, dark](screens/capacity.dark.png) |
| All sprints | ![All sprints, light](screens/sprints.light.png) | ![All sprints, dark](screens/sprints.dark.png) |
| Close sprint | ![Close sprint, light](screens/sprint-end.light.png) | ![Close sprint, dark](screens/sprint-end.dark.png) |
| Taskboard | ![Taskboard, light](screens/taskboard.light.png) | ![Taskboard, dark](screens/taskboard.dark.png) |
| Taskboard · People | ![Taskboard grouped by People, light](screens/taskboard-people.light.png) | ![Taskboard grouped by People, dark](screens/taskboard-people.dark.png) |
| Taskboard settings · Fields | ![Taskboard settings, Fields, light](screens/taskboard-settings.light.png) | ![Taskboard settings, Fields, dark](screens/taskboard-settings.dark.png) |
| Feature board | ![Feature board, light](screens/feature-board.light.png) | ![Feature board, dark](screens/feature-board.dark.png) |
| Feature board · parent Feature | ![Feature board for a parent Feature, light](screens/feature-board-parent.light.png) | ![Feature board for a parent Feature, dark](screens/feature-board-parent.dark.png) |
| Feature board · People | ![Feature board grouped by People, light](screens/feature-board-people.light.png) | ![Feature board grouped by People, dark](screens/feature-board-people.dark.png) |
| Feature timeline (SHIP-1465) | ![Feature timeline, a finished Feature, light](screens/feature-timeline.light.png) | ![Feature timeline, a finished Feature, dark](screens/feature-timeline.dark.png) |
| Feature timeline · task selected | ![A task's history and reviews in the rail, light](screens/feature-timeline-selected.light.png) | ![A task's history and reviews in the rail, dark](screens/feature-timeline-selected.dark.png) |
| Feature timeline · still running | ![Open bars running to now, light](screens/feature-timeline-running.light.png) | ![Open bars running to now, dark](screens/feature-timeline-running.dark.png) |
| Feature timeline · People | ![Timeline grouped by People, light](screens/feature-timeline-people.light.png) | ![Timeline grouped by People, dark](screens/feature-timeline-people.dark.png) |
| Feature timeline · Days, no history | ![Days zoom with a bulk-closed item, light](screens/feature-timeline-days.light.png) | ![Days zoom with a bulk-closed item, dark](screens/feature-timeline-days.dark.png) |
| Feature timeline · JSON for agents | ![The feature_timeline response, light](screens/feature-timeline-json.light.png) | ![The feature_timeline response, dark](screens/feature-timeline-json.dark.png) |
| Feature form · Timeline section | ![The key dates on the Feature page, light](screens/feature-timeline-summary.light.png) | ![The key dates on the Feature page, dark](screens/feature-timeline-summary.dark.png) |
| Sprint Retro | ![Sprint Retro tab by category, light](screens/sprint-retro.light.png) | ![Sprint Retro tab by category, dark](screens/sprint-retro.dark.png) |
| Sprint Retro · to decide | ![Sprint Retro tab showing only points to decide, light](screens/sprint-retro-decide.light.png) | ![Sprint Retro tab showing only points to decide, dark](screens/sprint-retro-decide.dark.png) |
| Retro note states | ![Every state of a retro point's post-it, light](screens/retro-notes.light.png) | ![Every state of a retro point's post-it, dark](screens/retro-notes.dark.png) |
| Retrospectives · Features | ![Retrospectives Features list, light](screens/retros-features.light.png) | ![Retrospectives Features list, dark](screens/retros-features.dark.png) |
| Retrospectives · one Feature | ![One Feature's retros on a board, light](screens/retro-item.light.png) | ![One Feature's retros on a board, dark](screens/retro-item.dark.png) |
| Retrospectives · no sprint, Add and Not needed open | ![A Feature's retro with no sprint, with Add and Not needed open, light](screens/retro-item-editing.light.png) | ![A Feature's retro with no sprint, with Add and Not needed open, dark](screens/retro-item-editing.dark.png) |
| Retrospectives · New action item | ![New action item dialog, light](screens/retro-item-new-action.light.png) | ![New action item dialog, dark](screens/retro-item-new-action.dark.png) |
| Work item · retro rows | ![Feature form with one row per retro, light](screens/feature-retros.light.png) | ![Feature form with one row per retro, dark](screens/feature-retros.dark.png) |
| Work item · action item | ![Action item with its quoted points and type of fix, light](screens/work-item-action.light.png) | ![Action item with its quoted points and type of fix, dark](screens/work-item-action.dark.png) |
| Decisions and questions · waiting on you | ![Decisions and questions · waiting on you, light](screens/decisions.light.png) | ![Decisions and questions · waiting on you, dark](screens/decisions.dark.png) |
| Decisions · Change an open decision | ![Decisions · Change an open decision, light](screens/decisions-change.light.png) | ![Decisions · Change an open decision, dark](screens/decisions-change.dark.png) |
| Decisions · Change a confirmed decision | ![Decisions · Change a confirmed decision, light](screens/decisions-settled-change.light.png) | ![Decisions · Change a confirmed decision, dark](screens/decisions-settled-change.dark.png) |
| Decisions · history under a decision | ![Decisions · history under a decision, light](screens/decisions-history.light.png) | ![Decisions · history under a decision, dark](screens/decisions-history.dark.png) |
| Decisions · Reply to a question | ![Decisions · Reply to a question, light](screens/decisions-reply.light.png) | ![Decisions · Reply to a question, dark](screens/decisions-reply.dark.png) |
| Decisions · nothing waiting | ![Decisions · nothing waiting, light](screens/decisions-folded.light.png) | ![Decisions · nothing waiting, dark](screens/decisions-folded.dark.png) |
| Decisions · none yet | ![Decisions · none yet, light](screens/decisions-empty.light.png) | ![Decisions · none yet, dark](screens/decisions-empty.dark.png) |
| Decisions · Feature with Stories waiting | ![Decisions · Feature with Stories waiting, light](screens/decisions-feature.light.png) | ![Decisions · Feature with Stories waiting, dark](screens/decisions-feature.dark.png) |
| Retrospectives · Recurring themes by week | ![Insights by week, light](screens/retro-insights-weeks.light.png) | ![Insights by week, dark](screens/retro-insights-weeks.dark.png) |
| Retrospectives · Status tooltip | ![Insights with the Status tooltip open, light](screens/retro-insights-status-tip.light.png) | ![Insights with the Status tooltip open, dark](screens/retro-insights-status-tip.dark.png) |
| Sprint Retro · by work item | ![Sprint Retro tab by work item with a raw failure log, light](screens/sprint-retro-items.light.png) | ![Sprint Retro tab by work item with a raw failure log, dark](screens/sprint-retro-items.dark.png) |
| Retrospectives · Search | ![Retrospectives search, light](screens/retros.light.png) | ![Retrospectives search, dark](screens/retros.dark.png) |
| Retrospectives · Search “screenshot” | ![Retrospectives search with a query, light](screens/retros-search.light.png) | ![Retrospectives search with a query, dark](screens/retros-search.dark.png) |
| Retrospectives · Recurring themes | ![Insights, recurring themes, light](screens/retro-insights.light.png) | ![Insights, recurring themes, dark](screens/retro-insights.dark.png) |
| Retrospectives · Action items | ![Insights, action items, light](screens/retro-insights-actions.light.png) | ![Insights, action items, dark](screens/retro-insights-actions.dark.png) |
| Retrospectives · Changes & impact | ![Insights, changes and impact, light](screens/retro-insights-impact.light.png) | ![Insights, changes and impact, dark](screens/retro-insights-impact.dark.png) || User menu | ![User menu, light](screens/user-menu.light.png) | ![User menu, dark](screens/user-menu.dark.png) |
| Sign in | ![Sign in, light](screens/signin.light.png) | ![Sign in, dark](screens/signin.dark.png) |
| Sign in · failed | ![Sign in failed, light](screens/signin-error.light.png) | ![Sign in failed, dark](screens/signin-error.dark.png) |
| Sign in · one-time password | ![Choose your own password, light](screens/signin-change.light.png) | ![Choose your own password, dark](screens/signin-change.dark.png) |
| Signed in · no projects | ![No projects yet, light](screens/signin-no-projects.light.png) | ![No projects yet, dark](screens/signin-no-projects.dark.png) |
| New project | ![New project, light](screens/new-project.light.png) | ![New project, dark](screens/new-project.dark.png) |
| Instance settings · Users | ![Instance settings, Users, light](screens/instance.light.png) | ![Instance settings, Users, dark](screens/instance.dark.png) |
| Instance settings · General | ![Instance settings, General, light](screens/instance-general.light.png) | ![Instance settings, General, dark](screens/instance-general.dark.png) |
| Instance settings · Projects | ![Instance settings, Projects, light](screens/instance-projects.light.png) | ![Instance settings, Projects, dark](screens/instance-projects.dark.png) |
| Sprint Demo · ready | ![Sprint Demo tab, ready, light](screens/sprint-demo.light.png) | ![Sprint Demo tab, ready, dark](screens/sprint-demo.dark.png) |
| Sprint Demo · closable | ![Sprint Demo tab, sprint not closed, light](screens/sprint-demo-closable.light.png) | ![Sprint Demo tab, sprint not closed, dark](screens/sprint-demo-closable.dark.png) |
| Sprint Demo · none | ![Sprint Demo tab, no demo yet, light](screens/sprint-demo-none.light.png) | ![Sprint Demo tab, no demo yet, dark](screens/sprint-demo-none.dark.png) |
| Sprint Demo · blocked | ![Sprint Demo tab, blocked, light](screens/sprint-demo-blocked.light.png) | ![Sprint Demo tab, blocked, dark](screens/sprint-demo-blocked.dark.png) |
| Sprint Demo · working | ![Sprint Demo tab, agent working, light](screens/sprint-demo-working.light.png) | ![Sprint Demo tab, agent working, dark](screens/sprint-demo-working.dark.png) |
| Sprint Demo · failed | ![Sprint Demo tab, failed, light](screens/sprint-demo-failed.light.png) | ![Sprint Demo tab, failed, dark](screens/sprint-demo-failed.dark.png) |
| Sprint Demo · YouTube unlisted | ![Sprint Demo tab, YouTube embed, light](screens/sprint-demo-youtube-unlisted.light.png) | ![Sprint Demo tab, YouTube embed, dark](screens/sprint-demo-youtube-unlisted.dark.png) |
| Sprint Demo · YouTube private | ![Sprint Demo tab, private on YouTube, light](screens/sprint-demo-youtube-private.light.png) | ![Sprint Demo tab, private on YouTube, dark](screens/sprint-demo-youtube-private.dark.png) |
| Sprint Demo · YouTube failed | ![Sprint Demo tab, YouTube upload failed, light](screens/sprint-demo-youtube-failed.light.png) | ![Sprint Demo tab, YouTube upload failed, dark](screens/sprint-demo-youtube-failed.dark.png) |
| Project settings · Demos | ![Demos settings, light](screens/settings-demos.light.png) | ![Demos settings, dark](screens/settings-demos.dark.png) |
| Project settings · Demos, project logo | ![Demos settings with a project logo, light](screens/settings-demos-logo.light.png) | ![Demos settings with a project logo, dark](screens/settings-demos-logo.dark.png) |
| Project settings · Demos, logo refused | ![Demos settings, logo refused, light](screens/settings-demos-logo-refused.light.png) | ![Demos settings, logo refused, dark](screens/settings-demos-logo-refused.dark.png) |
| Project settings · Demos, tokens refused | ![Demos settings, tokens refused, light](screens/settings-demos-tokens-refused.light.png) | ![Demos settings, tokens refused, dark](screens/settings-demos-tokens-refused.dark.png) |
| Project settings · YouTube off | ![YouTube panel, off, light](screens/settings-demos-yt-off.light.png) | ![YouTube panel, off, dark](screens/settings-demos-yt-off.dark.png) |
| Project settings · YouTube not connected | ![YouTube panel, not connected, light](screens/settings-demos-yt-connect.light.png) | ![YouTube panel, not connected, dark](screens/settings-demos-yt-connect.dark.png) |
| Project settings · YouTube pending check | ![YouTube panel, pending, light](screens/settings-demos-yt-pending.light.png) | ![YouTube panel, pending, dark](screens/settings-demos-yt-pending.dark.png) |
| Project settings · YouTube check refused | ![YouTube panel, check refused, light](screens/settings-demos-yt-refused.light.png) | ![YouTube panel, check refused, dark](screens/settings-demos-yt-refused.dark.png) |
| Project settings · YouTube connected | ![YouTube panel, connected, light](screens/settings-demos-yt-connected.light.png) | ![YouTube panel, connected, dark](screens/settings-demos-yt-connected.dark.png) |
| Instance settings · Integrations | ![Instance settings, Integrations, light](screens/instance-integrations.light.png) | ![Instance settings, Integrations, dark](screens/instance-integrations.dark.png) |
| Instance settings · Backups (every state) | ![Instance settings, Backups, every state stacked, light](screens/instance-backups.light.png) | ![Instance settings, Backups, every state stacked, dark](screens/instance-backups.dark.png) |
| Your profile | ![Your profile, light](screens/profile.light.png) | ![Your profile, dark](screens/profile.dark.png) |
| Your profile · photo | ![Your profile with a photo, light](screens/profile-photo.light.png) | ![Your profile with a photo, dark](screens/profile-photo.dark.png) |
| Taskboard settings · Styles | ![Taskboard settings, Styles, light](screens/taskboard-styles.light.png) | ![Taskboard settings, Styles, dark](screens/taskboard-styles.dark.png) |

## Planning many rows (SHIP-255)

**Built** (SHIP-255). The Stories backlog and Planning screens show how filling a backlog and planning a sprint work, benchmarked on Jira and Azure DevOps. The research and every decision are on SHIP-255. Where this differs from the patterns further down, this section wins. Decided by Joel on 2 Nov 2026:

- **Select many rows:** hover checkbox, Ctrl/Cmd-click, Shift for a range, select all, across sprint sections. A plain click only moves focus, so a stray click can't lose a selection.
- **One action bar, one limit:** move to a sprint, the top or the bottom; set points, state, parent or tag; remove. 100 rows per action, measured before release. Everything has Undo. Each sprint button shows the sum first (`13 + 8 = 21 / 22`). It warns and never blocks, like capacity. **No Assign**, because work is pulled.
- **Drag a selection:** a selected row brings the others, in rank order, under a count badge. The sprint header previews the sum.
- **A row a teammate changed** is left out and reported, with **Include it anyway** and **Leave it**. The others still move. This applies to the pull line and Undo too. Agents' `plan_sprint` stays all or nothing.
- **Estimate in the row:** click the number or type it, and Enter walks to the next row.
- **Rows open in the item modal** on Backlogs, from a title click or Enter, as on every other screen. Ctrl/Cmd-click and middle-click still open a new tab. The modal in these screens is a stand-in for the real one.
- **Add many:** paste into the add row and review a grid before anything is created. An indented line becomes a task, `bug:` makes a bug, a number column or `(3 pts)` sets points, and likely duplicates are flagged. **Keep as one item** is there for when you meant one.
- **Add where you are:** `N` adds below the focused row, **+ Add** adds inside a sprint, the row takes a parent and points, and a typed list keeps its order.
- **Pull line:** the forecast's cut becomes a line in the Backlog, where the next sprint fills up. Press Pull, or drag it first and watch the sum, including going over. It uses the same rule as `plan_sprint`: top down, stop at the first row that doesn't fit, unestimated rows count zero.
- **Room to plan:** search on List and Planning, collapsible sections, and the running sprint starts closed. While a search or filter is on, dragging and the pull line stop, because rank is relative to rows you can't see. Moving to a sprint, the top or the bottom still works.
- **Before you plan:** the same five checks as `review_backlog`. Click a count to work through those rows; they stay put as you fix them. It never blocks.
- **Keyboard:** only while the list has focus, never while typing in a field. Press `?` for the list.

Left out on purpose: per-person load (the team is the unit), AI inside the app (agents use MCP), a bulk wizard (Undo is lighter) and a dashboard screen (the strip covers planning).

### Where the build differs from the screens

- **+ Add** lives in the sprint section's header.
- The action bar is sticky at the bottom of the list. The changed-row report and the Before you plan strip are sticky at the top.
- Undo offers only **Leave it** for a row someone changed since. Position-only writes carry no revision, so a position-only Undo cannot be checked, and it moves the row back even if a teammate has reordered it since.
- The selection stays after a move, so the next action can use it.
- On List, **Put them** offers only sprints that have visible rows.
- The Fixed tick on a queue row is not in the screens.

### What was measured and what wasn't

All numbers are from one laptop (16 cores, 39 GB), not the 7 GB host the plan was timed on, with 100 rows.

- **Bulk write through the API (B1), three runs each:** move to a sprint 777, 747, 785 ms; block to top 297, 267, 286 ms; set points 837, 711, 674 ms. No test forces overlap, so the evidence that a bulk write doesn't delay other writers is weak; a single PATCH took 9 to 54 ms during one run.
- **One MCP apply of 100 items (M1), three runs:** `capture_work` 514, 507, 504 ms (preview 93.5 KB, answer 35.2 KB); `break_down` 566, 543, 596 ms (answer 34.8 KB); `plan_sprint` 672, 569, 506 ms (preview about 43 KB, answer about 25.6 KB). Sizes are raw bodies, which carry the JSON twice. Whether the limit stays at 100 is not decided.
- **A 100-row move through the UI (J1), click to rows showing:** 1056, 954, 1141, 1025, 1065 ms, with the server taking about 0.85 s of that.
- **The backlog read (B3)** adds about 20 ms (36 with, 16 without) on the seeded project plus 500 rows.
- **Not tried:** no screen reader, no real user.

## Retro improvements (SHIP-497)

**Built** (the reference screens are the design; where the app differs it is listed under "As built" below). On 2026-11-03, 45 of SHIP's 53 Can be improved points had no sprint, so they appeared on no sprint's Retro tab, and SHIP had no action items.

**Decide on every point**

1. Every point except Went well gets a decision: **actioned**, or **Not needed** with a reason. Later runs skip points already decided. People get the same choice in the UI.
2. One action item can cover many points. **Add to existing** adds points to an open one.
3. Went badly and Not in the plan points can become action items too: a link on the note, and listed in the dialog.
4. An action item has one theme: the commonest among its points, and editable. Verdicts judge that theme.
5. An action item quotes its points, links back to them, and has a type of fix: fix, structure, analyzer, test, skill, guide, product or other.

**Cards**

6. Points are post-its like Taskboard tasks, but they can't be moved. The order is the same everywhere: Went well, Not in the plan, Went badly, Can be improved.
7. + Action item is solid on an undecided Can be improved note, and a link on Went badly and Not in the plan. Move theme becomes the `# theme ▾` line.
8. **+ Add** sits under each column's last card and replaces the toolbar's + Add a point. It adds the person's point to their own retro, typed straight on a blank note. In By category, an About picker defaults to the sprint.
9. An item with several retros has one board with a retro filter. Points can't be added to an agent's retro, so one board means a new point appears where you clicked.

**Screens**

10. **Retrospectives › Features** (`retros/features`) lists Features with counts, covering the Feature's retro plus its stories and bugs. **`retros/items/SHIP-123`** is the detail, so a story or bug with no Feature still has a page.
11. A work item page shows one row per retro with counts, not the retro itself. A row opens the detail, filtered to that retro.
12. The buttons on a note are the same on every retro screen.
13. Search rows are one line. The rest is on hover and in the selected retro on the right.

**Insights**

14. The range picks sprints or weeks, and that drives Recurring and the verdicts as well as the columns. Recurring in week mode is 3 of the last 6 weeks. Weeks place each point by the day it was logged.
15. Sprint mode has a **No sprint** column. It counts in Total, never in Recurring or a verdict, because it has no time order.
16. An **Unthemed** row comes last, marked "not judged".
17. The Status and Last change headings have tooltips explaining every value, and each chip explains itself. Recurring's wording follows the mode.
18. Theme merges an agent proposes wait for a person: Merge or Keep apart.

**Agents: Decide what to do** (`decide_retro_actions`)

19. It takes a Feature, a sprint or a date range, and uses the usual preview-then-apply flow. It creates items in New with no sprint, so pulling one into a sprint is the human approval.
20. There is no limit on new action items per run; the preview is the check. Each new one gets a priority and a `fix:<type>` tag from its type of fix.
21. It runs as a `planning_guide` step after the conductor compiles a Feature's retro. It isn't automatic. `list_retrospectives` returns each point's decision and gains undecided and no-sprint filters.

**As built** (differences from the screens)

- `POST retros/points/{id}/action` is gone. A new action item comes from `POST api/projects/{id}/retros/actions`, which requires a title and has no story-points field (it names the retro points it covers in `PointIds`).
- By work item shows one board per item, with its key as a link, the decided progress and an Open link; the sprint's own board has progress only.
- An action item with no tasks shows no Tasks section; one with tasks lists them, with no way to add more from that page. The Taskboard can still add a task under an action item.
- By category has no theme line under a theme group, as drawn. By work item and the item page keep it.
- Feature scope (in `list_retrospectives`, `decide_retro_actions` and the action dialog) is the Feature plus its stories and bugs only.
- Recurrence in week mode is fixed at the last 6 weeks whatever range is shown.
- A Feature's rail lists its children's action items.
- Removing an action item moves it to Removed and returns all its points to undecided.
- The Unthemed row counts every unthemed point except Went well.

## Sprint demos (SHIP-303)

**Built.** The reference screens are `screens/sprint-demo.html` (the Sprint Demo tab, after Retro), the Demos tab of `screens/settings.html` and the Integrations tab of `screens/instance.html`; the app's Demo tab (`features/demos`) and Demos settings (`features/settings/demos`) were ported from them. What the feature does, and what is not proven yet, is in [`docs/sprint-demos.md`](../docs/sprint-demos.md).

A demo is a short video of what a sprint finished, made by an agent working a BAU item (Business As Usual: background work that is never on a sprint) in a seeded copy of the project.

- **Demo tab states** (`?state=`): `closable` (sprint still open, Create demo disabled with why), `none`, `blocked` (disabled, says why), `working` (link to the BAU item), `failed`, `ready` (16:9 player, chapters beside it, features covered, script), and three YouTube cases on a ready demo: `youtube-unlisted` (embed plus a link), `youtube-private` (the file plays here, Watch on YouTube, a note that only the channel owner can watch it there) and `youtube-failed` (the file plays, a notice with the reason, Retry upload). The player is a placeholder here; the real one plays the file or the embed.
- **Settings › Demos:** Automatic demos (disabled with the reason when the project has no agent connection or repository), how an agent starts the environment, the **Demo brand** panel (ShipLean's logo marked as the default; a project's logo with Replace and Remove; a refused upload says why; the tokens field lists the seven names slides use with ShipLean's values, and a refused save names the line) and the **YouTube** panel (off, not connected, pending check, check refused with K12's text, connected with Disconnect). Brand and YouTube have their own Save and checks, not the page's draft.
- **Instance settings › Integrations:** the YouTube OAuth client (client id, secret, "set by environment"), separate from Sign in with Google.
- The sprint tab bar in `shared.js` gains Demo after Retro, so every sprint screen shows it; their PNGs are not regenerated here.
- The check is never shown as proven against Google: that live spike is left undone (K12).

## Logo

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="logo/shiplean-logo-on-dark.svg">
  <img alt="ShipLean" src="logo/shiplean-logo-on-light.svg" height="48">
</picture>

The brand assets are kept with the website in [ShipLean/shiplean.app](https://github.com/ShipLean/shiplean.app) (`design/brand/`); the files here are copies, so change them there first and copy them over. The mark is a boat: three backlog rows stacked as a sail, widening down to the hull, on the one brand gradient: `#16a089 → #2563c9` (teal to blue) in light and `#3dd6b5 → #5cc8f0` (mint to cyan) in dark. That gradient is for the mark only; the app's UI stays on the tokens above.

| File | Use |
|---|---|
| `logo/shiplean-mark-light.svg` | The mark on light backgrounds: gradient square, white boat. |
| `logo/shiplean-mark-dark.svg` | The mark on dark backgrounds: mint-to-cyan gradient, navy boat. |
| `logo/shiplean-logo-on-light.svg`, `logo/shiplean-logo-on-dark.svg` | The mark with the **ShipLean** wordmark. The wordmark is Inter 700 drawn as outlines, so it needs no font. |
| `logo/shiplean-mark-mono.svg` | The boat alone in `currentColor`, for one-colour use. |
| `logo/shiplean-avatar-mark.png` | 512×512 PNG of the light mark, for avatars. |
| `logo/favicon.svg` | One file that switches between the light and dark mark with the visitor's theme. `src/ShipLean.Client/public/favicon.svg` is a copy. |

Leave clear space around the mark of at least half its width. Don't recolour, stretch or rotate it.

## Contrast

The lowest ratio of each colour on `--color-bg` and `--color-surface`, computed from `tokens.css`.

| Token | Light | Dark | Use for text |
|---|---|---|---|
| `--color-text` | 13.0 | 13.2 | Yes |
| `--color-muted` | 5.3 | 6.6 | Yes |
| `--color-accent` | 4.9 | 7.7 | Yes |
| `--color-danger` | 4.7 | 6.1 | Yes |
| `--color-ok` | 3.7 | 9.2 | Too light for text in the light theme: use it for icons, dots and bars |
| `--color-warn` | 3.4 | 9.9 | Too light for text in the light theme: use it for icons, dots and bars |

`--color-accent-fg` on `--color-accent` is 5.7 in light and 9.3 in dark.

## Rules

- **Tokens only.** Every colour, font size, radius, gap and control height comes from a `var(--…)` in `tokens.css`. The one exception is avatar colours: they are identity colours and stay the same in both themes.
- **Both themes, every time.** Build against the semantic tokens and check the screen in light and dark. The theme follows the OS by default and can be forced with `<html data-theme="light|dark">`.
- **Compact by default.** Size things with `--control-height`, `--row-height`, `--bar-height` and `--rail-width`, so `<html data-density="comfortable">` loosens the whole screen in one switch.
- **Accent is for action and state:** primary buttons, focus rings, selection, the current sprint, forecast lines and capacity bars. Use `--color-accent-soft` for selected and hover backgrounds. Surfaces stay neutral.
- **State colour follows the state category, never its name.** States are custom per project, so use `--state-proposed | in-progress | resolved | completed | removed`, shown as a 7px dot plus the state's name. Totals that group by state group by category.
- **Work item types** use `--type-epic | feature | story | bug | task`, only on the 16px type icon (a coloured square with a letter). Never use them for UI state.
- **Feature and Epic progress bars** draw done (`--state-completed`), open in the current sprint (`--progress-current-sprint`, the strong blue) and open in another sprint (`--progress-other-sprint`, the soft blue) over the track; open work in no sprint is the bare track. The hover title names all four counts. With sprints off the bar is the shared `SplitBar` instead: done, in progress (state category In progress or Resolved), then the bare track for work not started; the title names those three.
- **Charts** use `--chart-committed` and `--chart-completed` (checked for colour-blind separation in both themes). Charts have one y-axis, a legend, direct labels on the latest values, hover tooltips, and a dashed reference line for velocity.
- **Type scale:** `--text-lg` for screen titles, `--text-md` for section headings, `--text-base` for body, `--text-sm` for controls and table cells, `--text-xs`/`--text-2xs` for meta and overlines. Weights 400/500/600 only.

## Paper cards

Story, feature and epic cards are white index cards, bugs are pink, and tasks are yellow post-its. Paper never follows the theme: it is the same in light and dark, and the ink on it is always the light theme's ink. The theme only changes the card's edge, its shadow and the hover/focus ring (which uses the page's accent, `--theme-accent`, not the paper's).

| Token | Value |
|---|---|
| `--paper-index` | `#ffffff` (story, feature, epic) |
| `--paper-bug` | `#ffe0e5` |
| `--paper-postit` | `#fff9d3` (task) |
| `--paper-postit-muted` | `#6e5d22` (meta text on a post-it) |
| `--paper-edge-mix`, `--paper-edge-amount` | edge = paper mixed with `#1c2638` 15% (light) or `#000000` 28% (dark) |
| `--paper-postit-edge-mix`, `--paper-postit-edge-amount` | post-it edge: `#a8860f` 38% (light), `#000000` 28% (dark) |
| `--paper-shadow` | the theme's card shadow |
| `--theme-accent` | the page accent, captured on `:root` before `.paper` overrides `--color-accent` |

Classes (in `src/ShipLean.Client/src/index.css`, unlayered so they beat Tailwind utilities):

- `.paper` is the scope. It sets `--paper` and `--paper-edge`, and re-declares the light theme's colour and type tokens, so `bg-panel`, `text-ink`, `border-edge`, chips, avatars and buttons inside a card resolve to paper and light ink.
- `.paper-bug` and `.paper-postit` go with `.paper` and pick the paper (the post-it also takes its muted text and warm edge).
- `.paper-sheet` draws the sheet on the element: paper background, edge, shadow, and an accent border and 1px ring on hover and accent outline on focus. It wins over `bg-panel` and `border-edge` on the same element; keep `border` for the width.
- `ruleCardStyle(rule, tintPercent = 9)` tints a card by a style rule colour in paper terms; post-its pass 12. It sets `--sheet-tint` (background), `--sheet-edge` (border) and `--sheet-bar` (the 3px left bar, an inset shadow), which `.paper-sheet` reads; without them the sheet falls back to plain paper.

## Decisions these screens encode

These were decided while reviewing the screens on 2026-10-24.

1. **Planning layout: stacked sprint sections** (Jira style), not a side pane or sprint columns.
2. **Capacity is planned for the team as a unit.** The team types one velocity for the sprint and each member's days available (default: the sprint's working days minus the country's public holidays); a member's capacity is `velocity / people in the table × days / working days`, and only `SUM(capacity_points)` for the sprint is compared with committed points and with velocity. Nothing compares a person with the work assigned to them, and there's no per-person load or over-allocation warning. A sprint with no entries plans against velocity.
3. **Work is pulled, not pre-assigned.** Assignment records who is working on something and, through revisions, who did what. **Moving an unassigned item into an In Progress state assigns it to whoever moved it.**
4. **Unfinished work when a sprint closes:** someone presses **Close sprint** and chooses a destination for each item, defaulting to the next sprint. Nothing opens by itself (SHIP-549).
5. **Sprint totals count stories and bugs only.** Points on tasks are shown for information. Capacity, burndown and velocity use the requirement level.
6. **The forecast fills each future sprint's remaining room first** (team capacity minus committed), then plans later sprints at velocity.
7. All the screens here are in v1.
8. **Navigation is a side menu on the left**, not a top bar: Backlogs, Boards, Sprints (with the current sprint and All sprints under it when you're in Sprints), Jira import and Settings, with the signed-in user at the bottom.
9. **The project picker is the project name at the top of the side menu.** Clicking it, or Ctrl/⌘+P, opens a searchable list of the projects you're a member of (recent first, matching by name or key). Picking one opens the same screen in that project.
10. **Presence is in v1** (it was under Later in #1). The top bar on every live screen shows avatars of the other people who have that screen open, next to the Live dot, up to three and then `+n`. Clicking the avatars lists everyone.
11. **Where the Backlog screen proposal (reviewed 2026-10-24) and these sprint screens disagreed, the sprint screens win.** That means stacked sprint sections rather than a planning side pane, team-level capacity with no per-person load, and Capacity as its own tab.
12. **Tree mode:** dropping a story on another Feature makes that Feature its parent.
13. **Points on Features and Epics:** the item's own estimate, with the sum of everything under it greyed beside it (`20 · Σ26`).
14. **List mode keeps scheduled items** in the list with a sprint chip, so there's one rank order across sprints.
15. **New work item goes in at the top** of the backlog.
16. **An unestimated item counts as 0** in the forecast and is flagged.

**Model follow-ups for #1:** presence needs the hub to track who has which screen open per project (`JoinScreen(projectId, screen)` plus a `PresenceChanged` event, held in memory and never stored). The Backlog screens also need somewhere to keep the velocity override and window (proposed: `project.velocity_window`, `project.velocity_override`) and per-user view preferences (columns, toggles, last filter per level). Tag colours belong to a board, so each backlog borrows the colours of the board at its own level.

**Proposed model addition:** an optional free-text `note` on Sprint Capacity ("Off Thu–Fri"), so a low sprint explains itself when velocity is read later.

**Still open:**
- Which sprint sections in Planning start collapsed. They're all expanded here.
- Whether the sprint goal also shows on the Planning section headers. (The Taskboard has a slim header without it; see below.)
- Sprint length: copy the last sprint's length (as drawn), or add a `sprint_length_days` project setting.

## Shell patterns (every screen)

- **Side menu** (`--sidebar-width`): the ShipLean mark, the **project button** (key badge, name, member count, ▾), then the sections. The active section has a raised surface, and the active sub-item (Sprint 24, All sprints) uses the accent-soft background. The signed-in user sits at the bottom. Under 900px it becomes a drawer ([Touch shell](#touch-shell-ship-713)).
- **Project picker:** opens under the project button with the search field focused. With no search it shows **Recent** and then **All your projects** alphabetically. Typing filters by name or key and highlights the match. ↑/↓ and Enter pick, Esc closes. The footer has **+ New project** and **Import from Jira**. Only projects you're a member of are listed, which matches how the hub hides other projects.
- **Top bar:** a breadcrumb (`SHIP › Backlogs › Stories`) on the left, then on the right the **presence stack** and the **Live** dot. The presence stack leaves out yourself, overlaps the avatars and shows `+n` after three. While the socket is reconnecting, the dot turns warn and says Reconnecting.

## Touch shell (SHIP-713)

At 900px wide and below every screen uses the touch shell; above 900px nothing changes. `shared.js` builds it, so every reference screen shows it in a narrow window. `?nav`, `?picker`, `?search[=query]`, `?usermenu` and `?offline` open its states.

**Decided 2026-11-07:** a drawer from a top-bar Menu button (not bottom tabs); one breakpoint at 900px for phones and tablets; every section's sub-pages always shown in the drawer; the breadcrumb on one line, cut from the left; quick search full screen with Cancel; presence as a count only (`+3`) with Live as a dot; only the top bar is sticky; shell controls 32px (`--touch-target`) while data rows stay compact; one shared toolbar pattern; a `viewport` property (`phone` under 600px, `tablet` to 900px, `desktop`) on `screen.viewed`.

- **Top bar** (`--mobile-bar-height` plus the top safe area), sticky: Menu (`--touch-target`), the breadcrumb on one line (when it doesn't fit, it is cut from the left behind a 20px fade so the screen's name always shows), the presence count, the Live dot (Reconnecting keeps its word), Search. On a detail page (work item, Feature, attachment, retro item) ‹ back to where it came from takes the left and Menu moves to the far right, after Search (SHIP-805 D7, as the built `TouchTopBar`); the page drops its own ← Back.
- **Drawer** (`--drawer-width`, at most 86vw) over a scrim: the side menu with 32px rows. Backlogs and Boards get an Epics · Features · Stories row, Sprints its current sprint and All sprints, Retrospectives a Search · Features · Insights row, whichever section you're in. The user menu opens upwards from the bottom. Menu, Close, Esc or the scrim; no edge swipe.
- **Project picker:** a bottom sheet over the drawer with a grab bar, Close on the right, 32px rows and the field not focused until tapped (the keyboard would cover the list). Picking closes the sheet and the drawer.
- **Quick search:** the whole screen, the field at the top with Cancel, 32px rows with the key under the title, no key caps.
- **Every page:** text inputs use `--text-input-touch` (16px; smaller makes iOS Safari zoom). Toolbars keep one row: the primary action, the most used control, **Filter** with a count and **⋯ More**, a bottom sheet with the rest; keyboard hints are hidden. Sprint tabs scroll sideways. Menus open as bottom sheets, form dialogs full screen. Sheets, toasts and bars pad with `env(safe-area-inset-*)` (the app needs `viewport-fit=cover`). Nothing shows only on hover.

## Markdown attachments on a phone (SHIP-715)

At 900px and below, the Markdown attachment page and the image viewer follow `mobile/attachment.html` (images and review in [mobile/README.md](mobile/README.md#markdown-attachments-and-images-ship-715)). Above 900px, `screens/attachment.html` still applies.

**Decided 2026-11-07:** the side panel moves into bottom sheets (D1); Download, Replace… and Copy link go in a ⋯ sheet (D2); editing works on a phone (D3); a full-screen viewer with zoom that swipes through the item's images (D4), which also opens from images in a Markdown file (D5); **PDFs open in a new tab and other files download** (D6, against the recommendation); the touch shell's 900px breakpoint (D7); the page header scrolls away while the top bar's breadcrumb keeps the file name in view (D8, amended to fit the touch shell's sticky rule); and the viewer is for phones only for now, so the desktop keeps its dialog (D9).

- **Header** (in the page, not sticky): ← back to the item; the file name, which lists the item's other Markdown files when tapped; a one-line facts row that opens About this file; then one toolbar row with Rendered / Source / Edit and ⋯.
- **Sheets:** On this page, opened by a floating **Contents pill** that names the current heading (hidden when the outline has fewer than 2 entries), About this file (facts, Images in this file, the no-history note) and Markdown on SHIP-n. They use the touch shell's sheet: grab bar, Close, 48px rows.
- **Body:** 15px text. Tables and code scroll sideways inside a wrapper with a fade, never the page. An attached image fits the width and opens the viewer.
- **Edit:** the editor at `--text-input-touch` fills the screen; the toolbar is one row that scrolls (no Fullscreen); Save and Discard sit in a bar at the bottom, padded for the safe area.
- **Viewer:** full screen and always dark; pinch and double-tap zoom; swipe or thumbnails through the item's images ("1 of 3 · SHIP-101"); ⋯ holds Download, Copy link and Open original.
- **PDF in a new tab:** today only images are served `inline`, and every attachment gets `Content-Security-Policy: sandbox`. Check that iOS Safari and Android Chrome still show a PDF under that policy before relaxing anything, and fall back to download if they don't.

## Backlogs on a phone (SHIP-716)

At 900px and below, the Stories backlog (List, Planning, Tree) and the Features and Epics backlogs follow `mobile/backlogs.html` (images and review in [mobile/README.md](mobile/README.md#backlogs-stories-features-and-epics-ship-716)). Above 900px the patterns below still apply. The shared mobile rules are on SHIP-805 and aren't repeated here.

**Decided 2026-11-07:** two-line rows instead of a table (D1); rows reorder by **touch drag on a handle at the row's left edge** (D2, against the recommendation of a ⋯ sheet with Move to…); a Select mode from ⋯ or a row's ⋯ with the bulk bar at the bottom (D3); one toolbar row: + New, List / Planning / Tree, Filter, ⋯ (D4); the pull line stays, moved with ▲ ▼ or its handle, then Pull (D5); Tree headers name their path and rows never indent (D6); no Columns below 900px (D7); a progress line on Feature and Epic rows (D8); a Points sheet from the ? chip and a not-estimated queue (D9); Filter in a bottom sheet that applies as you change it (D10).

- **Row:** the handle (rank on top, ⠿ under it, full row height), then the type icon and title (up to 2 lines), then key, state, a sprint chip, Forecast's → Sprint n, and the parent, which wraps to its own line rather than being cut off. Points (a warn **?** when there's no estimate) and the assignee are on the right, then ⋯. Tapping the row opens the item.
- **Drag:** only the handle starts a drag (`touch-action: none` on it alone), so the row still scrolls the page. Holding near the top or bottom auto-scrolls. Over a sprint header the header lights up with the sum it would come to; over a Feature header in Tree it reparents. There are no handles while searching, filtering or selecting, and none on Features and Epics rows (they don't drag on the desktop either).
- **Row ⋯:** Open, Points, Sprint ›, Parent ›, Move to top, Move to bottom, Select.
- **⋯ More:** Search this list (a 16px field under the toolbar), Add many…, Select, Estimate what has no points, Show completed. In Planning: Forecast, Override velocity, Create sprint. Columns and Keys aren't offered.
- **Planning:** each sprint is a header block (name, dates, count, then a full-width capacity bar with free or over), and its + Add, Capacity and Open sprint move into the section's ⋯.

## Boards on a phone (SHIP-719)

At 900px and below, the Stories, Features and Epics boards follow `screens/board-touch.css` and `board-touch.js`, which `board.html` and `features-board.html` load (images and review in [mobile/README.md](mobile/README.md#boards-stories-features-and-epics-ship-719)). Above 900px the patterns below still apply. The shared mobile rules are on SHIP-805 and aren't repeated here; SHIP-805 rule 7 lets the column pager and column chips scroll sideways.

**Decided 2026-11-07:** one column a page in a sideways pager, the next one peeking, with column chips above (D1); cards move by **touch drag after a long press**, turning the page at the screen's edge, **and** by ⋯ → Move to (D2, against the recommendation of the ⋯ sheet alone); SHIP-805 rule 7 amended for the pager and chips (D3); tapping a card opens the item modal full screen (D4); one toolbar row: level switch, Filter (n), ⋯, with the summary on a meta line under it (D5); Move to puts the card at the bottom of the column, as Alt+→ does, and Done stays newest first (D6); after a move the page stays on the column you were reading (D7); lanes with no cards in a column are left out of it, and collapsed lanes keep their header (D8); a split column is one page, Doing then Done (D9); the Move to Done check is a bottom sheet with Move to Done anyway on top (D10); Full cards stay the default (D11); Board settings on a phone isn't part of this story (D12).

- **Pager:** each page is one column, `min(100vw − 48px, 340px)` wide, and pages snap. The column header (name, WIP, state per type, ⓘ) tops its page and scrolls with it. Inside, each lane has a short header with its count in that column; ▼ collapses the lane in every column. A tablet shows two and a bit columns.
- **Column chips:** one per column with `count/limit`, danger when over; the one on screen is highlighted and tapping one turns to it. They scroll with the page.
- **Drag:** hold a card for 450ms to lift it (it follows the finger, the original fades). The drop line shows where it lands. Holding within 32px of the left or right edge for half a second turns the page, and again every 0.8s; near the top or bottom the page scrolls. Letting go drops it exactly as a mouse drop on desktop (state per type, the pull rule, lane criteria, the WIP warning, the Move to Done check). Letting go without moving opens the card's actions. A swipe that starts on a card still scrolls.
- **Card ⋯:** Open, Assign (Owner on Features and Epics), Show what's under it, Move to (every column and sub-column with its WIP), Lane, Move to top, Move to bottom.
- **Sheets:** Filter (keyword, people or owner, Sprint or Epic as a native select, Clear, Show cards), ⋯ More (Swimlanes or Lanes, Full or Compact cards, Board settings), ⓘ, Assign/Owner and the Move to Done check.

## Feature board on a phone (SHIP-722)

At 900px and below, the board on a Feature's own page (`/p/:key/items/:feature/board`) follows `screens/feature-board-touch.css` and `feature-board-touch.js`, which `feature-board.html` loads (images and review in [mobile/README.md](mobile/README.md#feature-board-ship-722)). Above 900px the [Feature board patterns](#feature-board-patterns-screensfeature-boardhtml) still apply. The shared mobile rules are on SHIP-805 and aren't repeated here. It reuses the Boards on a phone (SHIP-719) pager, chips, ⋯ sheet and drag; SHIP-805 rule 7 names only the boards' column pager, so it needs to name this state pager too (asked 7 Nov).

**Decided 2026-11-07:** one task state a page in a sideways pager with state chips above, as on the boards (D1, against the recommendation of a story list with each story's tasks grouped by state under it); tasks move by ⋯ → Move to **and** by touch drag after a long press, turning the page at the screen's edge (D2, against the recommendation of the ⋯ sheet alone); tapping a task opens the item modal full screen (D3); **every open story is a lane on every page, with None where it has no task in that state** (D4, against the recommendation to leave empty states out); one toolbar row: Stories | People, Filter (n), ⋯, + Add (D5); the face filter is a Filter sheet with each person's task count (D6); while filtered every story keeps its lane, with "n hidden by Filter" (D7); closed stories are one line each in backlog order, as on desktop (D8; Joel first chose "Show n closed" and changed it back in the SHIP-725 review on 7 Nov); the story's state is a native select (D9); the ← back link and the "Feature board" label go on a phone (D10); the phone layout is built in the shared Taskboard grid so the sprint Taskboard (SHIP-725) gets it too (D11); `work_item.moved` from `FeatureBoard.Move` gains `method` = `drag` | `touch-drag` | `keyboard` | `sheet` (D12).

- **Pager:** each page is one task state (Removed left out), `min(100vw − 48px, 340px)` wide, and pages snap. Its header is the state and its task count. A tablet shows two and a bit pages.
- **State chips:** one per state with the count of tasks that match the filter; the one on screen is highlighted and tapping one turns to it. They scroll with the page.
- **Lanes:** grouped by Stories, a lane is the story's compact index card (▼, type, title, points; key, state select, assignee, task progress), then its tasks in this state, or None. Same order on every page; ▼ collapses the lane on every page. + Task is in each lane on the first page. Grouped by People, the people are the lanes and each task names its Feature and story. On a parent Feature a band per Feature (▼, key, title, ↗) starts its lanes on every page.
- **Drag:** as on the boards: hold 450ms to lift, drop on another lane (story, or person when grouped by People), hold at an edge to turn to another state. The drop is the desktop move: In progress with no assignee assigns you; the sprint never changes. Letting go without moving opens the task's actions. The pager stays on the page you were reading.
- **Task ⋯:** Move to (every state; applies and closes), Move to another story (a sheet with search), Assignee (a sheet of people), Open.
- **Sheets:** Filter (a checkbox row per person and Unassigned with their task counts, Show everyone's tasks) and ⋯ More (Collapse all, Expand all, Card settings, Open the Feature).
- **Measuring:** compare `work_item.moved` from the Feature board per week by `method` and `viewport`: on phones against desktop, and the 4 weeks before and after release.

## Sprint backlog on a phone (SHIP-724)

At 900px and below, the Sprint backlog and the sprint header follow `mobile/sprint-backlog.html` (images and review in [mobile/README.md](mobile/README.md#sprint-backlog-and-the-sprint-header-ship-724)). Above 900px the [Sprint screens patterns](#sprint-screens-patterns) still apply. The shared mobile rules are on SHIP-805 and aren't repeated here; nothing here changes them.

**Decided 2026-11-07 (every recommendation kept):** the rail becomes two glance rows above the list, Ready to pick up and In progress now, each opening a sheet (D1); two-line rows instead of the table, as SHIP-716 D1 (D2); the state is a pill that opens a States sheet with each state's category (D3); tasks are shown, with a Tasks switch in the list header, and each story keeps its ▼ (D4); the header is picker · Current · ⋯, and ⋯ holds Edit goal, Edit sprint, All sprints and Close sprint (D5); the picker is a sheet with dates and Past / Current / Future, All sprints at the foot (D6); one row of four figure tiles with points by state as one bar, Committed linking to Capacity (D7); the burndown is full width and reads a day on tap or drag (D8); the goal edits in place with the SaveBar, Edit sprint and Close sprint go full screen (D9); **the phone header is built once in `SprintHeader`**, so Taskboard (SHIP-725), Capacity, Retro and Demo get it, and on phones the Taskboard's slim header shows the tabs too (D10); a state conflict shows as a toast and the row flashes (D11).

- **Header:** row 1 the picker (`Sprint 24 ▾`), the status chip and ⋯; row 2 the dates and time left; then the goal, clamped to two lines (tap to expand); then the tabs, 38px, scrolling sideways in their own box with the current tab scrolled into view. It scrolls with the page. Picking a sprint keeps the tab, as today.
- **Figures:** Committed `/ capacity` (or `/ velocity`), Completed, Remaining, Time left in one row; Committed opens Capacity. Under them the points by state category as one bar with a legend.
- **Burndown:** full width, about 118px tall. Tapping or dragging along it puts the day, points left and the ideal in its header.
- **Glance rows:** "Ready to pick up · n" with the titles, and "In progress now" with faces. Ready lists unassigned, not-started items in backlog order; In progress lists every member with their active items under their name. Tapping an item opens the item modal.
- **Row:** ▼ (stories with tasks), the type icon and title (up to two lines, opens the item modal), then key, the state pill (28px, 32px hit area) and tasks done; points and the assignee on the right. Tasks indent under their story with key, state pill and assignee; task points aren't shown.
- **Edits:** Edit goal swaps the goal for a 16px textarea and shows the SaveBar. Edit sprint (name, start, end, goal) and the Close sprint dialog (SHIP-549's content) are full screen with ✕ at the top left; Close sprint's button sits at the bottom.
- **Measuring:** no new events. With `viewport` on every web event (SHIP-805 rule 16), compare `work_item.updated` state changes per Sprint backlog `screen.viewed`, phone against desktop, per week over the 4 weeks before and after release.

## Sprint Taskboard on a phone (SHIP-725)

At 900px and below, the sprint Taskboard follows `screens/taskboard-touch.css` and `taskboard-touch.js`, which `taskboard.html` loads (images and review in [mobile/README.md](mobile/README.md#sprint-taskboard-ship-725)). Above 900px the Taskboard patterns still apply. The shared mobile rules are on SHIP-805 and aren't repeated here; SHIP-805 rule 7 needs to name this state pager too, as for SHIP-722. The board is the [Feature board on a phone (SHIP-722)](#feature-board-on-a-phone-ship-722) layout, built once in the shared Taskboard grid; the header is SHIP-724's shared phone `SprintHeader`.

**Decided 2026-11-07:** D1–D9 as SHIP-722 (state pager, ⋯ sheet plus long-press drag, tap opens the item modal, every story a lane on every page with None, one toolbar row, Filter sheet, filtered-out tasks counted, native story state select), with **closed stories one line each in backlog order, as on desktop** (D8, changed for both boards); the sprint picker, tabs, Close sprint and All sprints are SHIP-724's shared header and its ⋯ (D10, D11, D17); **Unparented is the last lane on every page**, even when empty (D12); **Pick up is always shown** on an unassigned task in a New-category state and is first in its ⋯ sheet (D13); "All tasks done → Move to Resolved" sits inside the lane's card on every page (D14); Taskboard settings opens full screen from the board's ⋯ (D15); grouped by People, everyone on the project is a lane, Unassigned first (D16); a teammate's move also pulses the chip of the state it landed in and never turns the page (D18); SHIP-722 builds the shared grid first and this story adds the extras, 5 points (D19); `work_item.moved` from `Taskboard.Move` gains `method`, as SHIP-722 D12, plus `pick-up` (D20).

- **Header:** SHIP-724's: picker · Current · ⋯ (Edit goal, Edit sprint, All sprints, Close sprint); dates and time left; the goal in two lines; the tabs row. The Taskboard's desktop header is slim; on phones it gets the goal and tabs like every sprint tab.
- **Toolbar:** Stories | People · Filter (n) · ⋯ · + Add. The board's ⋯ has Collapse all, Expand all and Taskboard settings. + Add adds a story or bug to this sprint.
- **Lanes:** as SHIP-722. Unparented is a dashed lane header ("Unparented · n tasks · no points") with its tasks, last on every page; Move to another story offers "No parent".
- **Pick up:** replaces the empty face on the card (28px button); assigns you and moves the task to the first In progress state, as on desktop.
- **Taskboard settings:** full screen (rule 4): ✕ top left, Fields · Styles · Tag colours as chips, one column of fields, a rule's clauses stacked (field and operator, then value and ✕), 32px swatches, the footer as the SaveBar (Discard, Save).
- **Measuring:** compare `work_item.moved` from the Taskboard per week by `method` and `viewport`: moves and pick-ups on phones against desktop, the 4 weeks before and after release.

## Sign in on a phone (SHIP-736)

At 900px and below, Sign in, Choose your own password, No projects yet and proxy sign-in follow `mobile/sign-in.html` (images and review in [mobile/README.md](mobile/README.md#sign-in-on-a-phone-ship-736)). Above 900px, `screens/signin.html` and the account patterns below still apply. The shared mobile rules are on SHIP-805 and aren't repeated here; nothing here changes them.

**Decided 2026-11-07 (every recommendation kept):** the card starts 16px under the bar, not centred, capped at 440px, with a 10vh top margin from 600px (D1); labels above the fields (D2); fields and buttons 40px on these screens only, since SHIP-805 rule 13 is a minimum (D3); the primary button spans the card under the fields on every card, and the help line goes in the footer under it (D4); **Sign in with Google comes first** on phones, above "or with your email", while the desktop order stays (D5); no autofocus at 900px and below (D6); a 48px bar with the mark and the instance name, which is left out when the instance is called ShipLean (D7); `auth.signed_in` gains `method` = `password` | `google` | `proxy` (D8).

- **Top bar:** `--mobile-bar-height` plus the top safe area, not sticky. The mark, then the instance name cut with an ellipsis. No Menu or Search, since there's nothing to open yet.
- **Card:** a heading at `--text-lg` with the instance under it, a body with 16px padding, and a footer for the help line or Sign out. On every card the one primary button is full width under the fields: Sign in, Save and continue, + New project, Try again. Any other buttons stack under it.
- **Fields:** a 14px label above each one; 40px tall, with 16px text. Show/Hide is 32px tall. Email uses `inputmode="email"`, `autocapitalize="off"`, `autocorrect="off"`, `spellcheck=false` and `enterkeyhint="next"`; Password uses `enterkeyhint="go"`. These attributes apply at every width.
- **Order (sign in):** the note if there is one, Sign in with Google, "or with your email", Email, Password, Sign in. Without Google the fields come straight under the heading.
- **Choose your own password:** the checks list goes under Confirm at full width; Sign out instead is a centred 32px link in the footer.
- **Measuring:** the page is anonymous, so its views and failed attempts aren't tracked. Compare phone `auth.signed_in` per week as a share of all sign-ins, and Google against password on phones per week, over the 4 weeks before and after release.

## Sprint retro on a phone (SHIP-727)

At 900px and below, the sprint Retro tab follows `screens/retro-touch.css` and `retro-touch.js`, which `sprint-retro.html` loads (images and review in [mobile/README.md](mobile/README.md#sprint-retro-on-a-phone-ship-727)). Above 900px the retro patterns still apply. The shared mobile rules are on SHIP-805 and aren't repeated here; nothing here changes them.

**Decided 2026-11-07 (every recommendation kept):** four category tiles pick the one category on screen (D1); the rail's Coverage, Action items and Recurring open as bottom sheets from the four numbers and from ⋯ More (D2); Written by and To decide go in the Filter sheet, and the "Points to decide" number also turns To decide on and off (D3); By work item shows one collapsed card per item with its counts, and a tap opens it (D4); New action item is full screen with Create at the top right, opposite ✕ (D5); Add stays inline, with 16px text (D6); the page opens on Went well, the tile is kept in the address as `cat`, and turning on To decide moves to the first category with points to decide (D7); the touch note, the dialog and the sheets are built in the shared retro components, so SHIP-728 to SHIP-731 get them (D8); no new analytics: `viewport` on the existing `retro.*` events (D9).

- **Header:** the shared sprint header and tabs (SHIP-724 D10, built once in `SprintHeader`): picker · status · ⋯, dates, goal, tabs. The four numbers become one row of 32px buttons (Retros, Recurring themes, Points to decide, Action items); ›  marks the three that open a sheet, and Points to decide shows pressed while To decide is on.
- **Toolbar:** sprint tabs on their own row, then By category | By work item · Filter (n) · ⋯. Not sticky.
- **Tiles:** the four categories in their fixed order, 2 × 2 on a phone and four in a row on a tablet. Each shows its count and "n to decide" (Went well says it never needs deciding). The picked one has its category colour.
- **Category:** one column, full width, still grouped by theme, with Add at the end. On a tablet its notes fill two columns.
- **Note:** "+ Action item" and "Not needed" are 32px buttons; ⋯ (your own points only) is a 32px target and opens Move to theme and Archive; # theme opens Move to theme; the Recurring chip opens the Recurring sheet. Text boxes are 16px; About is a native select.
- **By work item:** a card per item with type, key, title, the four counts, "n to decide" and progress. Opened, it shows its notes by category (empty categories hidden), the raw failure log collapsed and "Open KEY retro ›".
- **New action item:** full screen; ✕ top left, Create (Add for an existing item) top right, New | Add to existing under them; the "Starts in New" note at the end of the body. The title isn't focused on open.

## Retrospective insights on a phone (SHIP-731)

At 900px and below, Retrospective insights follows `screens/insights-touch.css` and `insights-touch.js`, which `retro-insights.html` loads (images and review in [mobile/README.md](mobile/README.md#retrospective-insights-on-a-phone-ship-731)). Above 900px nothing changes. The shared mobile rules are on SHIP-805 and aren't repeated here; nothing here changes them.

**Decided 2026-11-07 (every recommendation kept):** one card per theme with a heat strip, tap for the rest (D1); three equal tabs, Themes | Action items | Impact (D2); Range ▾ opens a sheet with By sprint and By week, and Merge themes… goes in ⋯ (D3); everything about a theme in one bottom sheet (D4); a What these mean sheet from any chip, the heading and ⋯, and the theme sheet explains its own chips (D5); action items as cards, open first, then Done (D6); impact one card a row, the explanation folded into "How verdicts work", tap a bar to read it (D7); Merge themes full screen with ✕ top left and Merge top right, also offered from a theme's sheet (D8); Rename… in the theme sheet with Discard and Save (D9); no new analytics: `viewport` on `retro.themes_merged`, `retro.theme_renamed`, `retro.merge_kept_apart` and `retro.action_created` (D10).

- **Toolbar:** three 40px tabs under the top bar, then Range ▾ · ⋯. ⋯ holds Merge themes…, Give unthemed points themes, What the statuses and verdicts mean, Search retrospectives and Retrospectives by Feature. Not sticky.
- **Callouts:** the recurring callout as on desktop; a proposed merge stacks its two themes over full-width Keep apart and Merge.
- **Theme card:** name and status chip; a heat strip of the shown sprints or weeks (12 cells at 12 weeks) with Total and "n no sprint"; action item chips or "+ Action item"; the last-change verdict. An axis line above the cards names the first and last column. Unthemed is last and dashed. Two a row on a tablet.
- **Theme sheet:** what its status means; mentions per sprint or week with labels; no sprint and total; action items with titles and "+ Action item on n open points"; the last change with its meaning and before/after averages, and See it on Impact; the three latest mentions and All n in Search; Rename… and Merge into another theme….
- **What keeps working:** a row per theme, the count on the right, the latest mention under it clamped to two lines.
- **Action item card:** key, state, points; title; # theme (↻ Recurring); fix, covers, raised; sprint or Pull into the next sprint, owner, impact. Tapping opens the item full screen (SHIP-714).
- **Impact card:** as desktop, one a row; tapping a bar outlines it and reads "S22: 3 mentions" under the chart.
- **Merge themes:** full screen; 40px checkbox rows with point counts; Into is a 16px native select; Merge is disabled until a source and a target are picked.
- **New action item:** the sprint Retro tab's full-screen dialog (SHIP-727 D5 and D8).

## Retrospectives › Features on a phone (SHIP-728)

Under 600px, Retrospectives › Features follows `screens/retro-features-touch.css` and `retro-features-touch.js`, which `retros-features.html` loads (images and review in [mobile/README.md](mobile/README.md#retrospectives--features-on-a-phone-ship-728)). From 600px to 900px it keeps the desktop table at touch sizes. Above 900px nothing changes. The shared mobile rules are on SHIP-805 and aren't repeated here; rules 1 and 7 there name this page's tablet exception.

**Decided 2026-11-07:** under 600px each row becomes a short block in one list (D1); the toolbar is one row, the Show filter plus a Search button that opens the field in that row with Cancel (D2); each row keeps a small fourth line with its retros and action items (D3); a legend names the four colours once, in the list's head (D4); **from 600px to 900px the page keeps the desktop table** (D5, Joel's choice over the recommended list; SHIP-805 rules 1 and 7 amended); no new analytics, just `viewport` on `screen.viewed` (D6).

- **Toolbar (phones):** All | To decide | No Feature retro yet, then Search. Search turns the row into a 16px field with Cancel (C9); Cancel clears the search. The button shows pressed while a search is set. `show` and `q` stay in the address. Not sticky.
- **List (phones):** a box with a head ("n Features with retros" and the legend), then one row per Feature, a "Stories and bugs with no Feature" heading, and their rows. The whole row is the link to `retros/items/KEY`, with › on the right. Line 1: type, key, state, the last retro on the right. Line 2: the title (two lines at most) and the "No Feature retro yet" chip. Line 3: the four counts in the fixed order, then "n to decide" and the Decided bar (or "nothing to decide") on the right. Line 4: "n retros · n action items".
- **Empty:** "Nothing left to decide." under To decide; a search with no match says "No Feature matches …" with Clear search.
- **Tablets (600–900px):** the desktop toolbar and table, with 32px Show buttons, a 16px search box and 32px rows; the whole row opens the item. The category heads wrap onto two lines and the Feature cell wraps (key and title, then the chip). The Feature column is pinned; what doesn't fit (Actions and Last retro at 768px) scrolls sideways inside the table's box. The toolbar doesn't stick.
- **Measuring:** per week on phones against desktop, the 4 weeks before and after release: the share of Features-page `screen.viewed` followed by an item retro page view.

## Web screens for the phone app (SHIP-907)

The phone app adds three things to the web app. Everything is in [`ship-907-web-screens.md`](ship-907-web-screens.md): the states, all 21 decisions (Joel, 9 Nov 2026) and the CT baselines.

- **`/mobile/sign-in`** (`mobile/device-sign-in.html`): the app opens it in the phone's own browser sheet, so it is a phone page in the SHIP-736 sign-in family. It asks "Sign in to ShipLean on ‹device›?" and shows As / On / To. Three lines say what signing in allows, and a warning comes before Sign in and Cancel. `/login` gets one line when it comes from the app (`mobile/sign-in.html?for=device`).
- **Your profile › Signed-in devices:** a panel before Connected agents, with rows like the agents' rows. Sign out asks first in the row. The Password and Sign out everywhere else copy now mention phones.
- **Health** (Features only): a pill after the state in the status band, and a control in Edit status. Any change moves Verified at. There's a Health column on the Features backlog, a dot (with label on Full cards) on the Features board, and a Health filter. Epics, stories and tasks never have it. The unbuilt Blocked state on the reference form goes (H8).

| Screen | Light | Dark |
|---|---|---|
| Confirm page (390) | ![Confirm page, light](mobile/images/device-sign-in-ios.light.png) | ![Confirm page, dark](mobile/images/device-sign-in-ios.dark.png) |
| Signed-in devices · Sign out | ![Signed-in devices, light](screens/profile-devices-signout.light.png) | ![Signed-in devices, dark](screens/profile-devices-signout.dark.png) |
| Feature form · Health menu | ![Health menu, light](screens/feature-health-menu.light.png) | ![Health menu, dark](screens/feature-health-menu.dark.png) |
| Features board · Health | ![Features board with health, light](screens/features-board.light.png) | ![Features board with health, dark](screens/features-board.dark.png) |

## Task changes (SHIP-1460)

A Task or Bug shows the commits it was done in, and **Review changes** opens their diff inside ShipLean with comments on lines. **Request changes** sends the open comments back with the work item to the next agent. Desktop only: under 900px the section isn't rendered, and the phone app never shows it. Everything is in [`ship-1460-task-changes.md`](ship-1460-task-changes.md): the states, the data model, the agent contract (`report_task` + `repo`, new `add_commits`, `open_code_comments` in briefs) and all 16 decisions (Joel, 14 Nov 2026). Not built.

| Screen | Light | Dark |
|---|---|---|
| Task page · Changes | ![Task page with Changes, light](screens/task-changes-task.light.png) | ![Task page with Changes, dark](screens/task-changes-task.dark.png) |
| Changes page | ![Changes page, light](screens/task-changes.light.png) | ![Changes page, dark](screens/task-changes.dark.png) |
| Request changes | ![Request changes, light](screens/task-changes-request.light.png) | ![Request changes, dark](screens/task-changes-request.dark.png) |

## Agent runs (SHIP-1463)

How an agent did a work item, read from the team's own trace and log stores (ClickHouse, or Tempo + Loki); ShipLean only reads. The item page gets an **Agent runs** section under Changes: one row per Claude Code, OpenAI CLI or Cursor run, with what it did (from its ShipLean tool calls, never prompt text), time, a mini timeline, tokens and errors. **Open** goes to the full-width **Run page**: an overview strip (click a turn to zoom), a waterfall of spans grouped by turn, and a panel with the span's input, output, attributes, joined logs and, for edits, **Open in Changes**. OpenAI CLI and Cursor send events rather than traces, so their runs are a flat event timeline on the same page. No cost or price and no comments on spans in v1. Desktop only: under 900px neither the section nor the Run page renders. Everything is in [`ship-1463-agent-runs.md`](ship-1463-agent-runs.md): the states and decisions D14–D22 (Joel, 14 Nov 2026). Not built.

| Screen | Light | Dark |
|---|---|---|
| Task page · Agent runs | ![Task page with Agent runs, light](screens/agent-runs-task.light.png) | ![Task page with Agent runs, dark](screens/agent-runs-task.dark.png) |
| Run page · traced run | ![Run page, light](screens/agent-runs.light.png) | ![Run page, dark](screens/agent-runs.dark.png) |
| Run page · zoomed to a turn | ![Run page zoomed to Turn 1, light](screens/agent-runs-zoom.light.png) | ![Run page zoomed to Turn 1, dark](screens/agent-runs-zoom.dark.png) |
| Run page · log-only run | ![OpenAI CLI run, light](screens/agent-runs-openai.light.png) | ![OpenAI CLI run, dark](screens/agent-runs-openai.dark.png) |

## Prompts (SHIP-744)

The built-in prompts agents get from ShipLean, made visible and overridable per project. **Ways of working** (side menu, under Inspection) lists them by workflow stage, says when each runs and who reads it, and lets an admin save a custom version that agents in the project get instead; members read only. A custom prompt can hold sections for one agent only (`<claude-code>`, `<codex-cli>`, `<cursor>`). When ShipLean ships a new built-in, the custom version stays in use and the admin can apply the built-in's change as a new version. Nothing is deleted: Use built-in keeps every version in History. Everything is in [`ship-744-prompts.md`](ship-744-prompts.md); how it works is in [`docs/prompts.md`](../docs/prompts.md). Built.

| Screen | Light | Dark |
|---|---|---|
| Ways of working | ![Ways of working, light](screens/prompts.light.png) | ![Ways of working, dark](screens/prompts.dark.png) |
| A stage with one prompt | ![One-prompt stage, light](screens/prompts-single.light.png) | ![One-prompt stage, dark](screens/prompts-single.dark.png) |
| Search | ![Search results, light](screens/prompts-search.light.png) | ![Search results, dark](screens/prompts-search.dark.png) |
| Customize | ![Editing the Lead brief, light](screens/prompts-edit.light.png) | ![Editing the Lead brief, dark](screens/prompts-edit.dark.png) |
| Agent-specific sections | ![Tags in the editor, light](screens/prompts-tags.light.png) | ![Tags in the editor, dark](screens/prompts-tags.dark.png) |
| Custom version in use | ![Task brief custom v2, light](screens/prompts-custom.light.png) | ![Task brief custom v2, dark](screens/prompts-custom.dark.png) |
| Built-in updated | ![Built-in update to apply, light](screens/prompts-merge.light.png) | ![Built-in update to apply, dark](screens/prompts-merge.dark.png) |
| Use built-in | ![Use built-in dialog, light](screens/prompts-revert.light.png) | ![Use built-in dialog, dark](screens/prompts-revert.dark.png) |
| History | ![History, light](screens/prompts-history.light.png) | ![History, dark](screens/prompts-history.dark.png) |
| What the agent gets | ![Layers and preview per agent, light](screens/prompts-assembled.light.png) | ![Layers and preview per agent, dark](screens/prompts-assembled.dark.png) |
| Member view | ![Read-only for members, light](screens/prompts-member.light.png) | ![Read-only for members, dark](screens/prompts-member.dark.png) |

## Inspection (SHIP-1398)

How the team is going on velocity, quality and cost, and the way down from each number to the work behind it. **Inspection** is a new side-menu item after Retrospectives with Overview, Lead time, Quality and Cost. A task's lead time runs from its first move to Active to its last commit (`committed_at`, new on `report_task`); the headline is the mean per sprint, with a dot per task so the long ones show. Click a sprint for its tasks, slowest first, each split into active, blocked and rework; a task opens its Feature timeline (SHIP-1465) and agent runs (SHIP-1463). One Feature in three waves: lead time, then escaping bugs (every Bug unless marked **Found before release**), then tokens. Everything is in [`ship-1398-inspection.md`](ship-1398-inspection.md). Not built.

| Screen | Light | Dark |
|---|---|---|
| Overview | ![Inspection overview, light](screens/inspection.light.png) | ![Inspection overview, dark](screens/inspection.dark.png) |
| Lead time | ![Lead time by sprint, light](screens/inspection-leadtime.light.png) | ![Lead time by sprint, dark](screens/inspection-leadtime.dark.png) |
| One sprint's tasks | ![Sprint 23's tasks with SHIP-194 selected, light](screens/inspection-period.light.png) | ![Sprint 23's tasks with SHIP-194 selected, dark](screens/inspection-period.dark.png) |
| Quality (wave 2) | ![Escaping bugs, light](screens/inspection-quality.light.png) | ![Escaping bugs, dark](screens/inspection-quality.dark.png) |
| Cost (wave 3) | ![Tokens per task, light](screens/inspection-cost.light.png) | ![Tokens per task, dark](screens/inspection-cost.dark.png) |

## Meetings (SHIP-2339)

Each meeting is kept in the project, linked to the work it touched, so people and agents can trace a decision back to the conversation. A meeting is not a work item: it has no state, assignee, estimate, sprint or board. Agents add meetings over MCP (`add_meeting`) with no links. People, or agents, then post-process them: redact the transcript (a hard overwrite that can't be undone), match attendees kept as text to members, attach the files shared in the call, and link the meeting to work. Linked meetings show in a **Meetings** group in the item's Links, and their summaries reach `get_brief` and `get_work_item`. **Meetings** is a side-menu item after Retrospectives, shown only when an admin has turned the feature on. Everything is in [`ship-2339-meetings.md`](ship-2339-meetings.md). Being built.

| Screen | Light | Dark |
|---|---|---|
| Meetings | ![Meetings list, light](screens/meetings.light.png) | ![Meetings list, dark](screens/meetings.dark.png) |
| Meeting | ![SHIP-181 with its transcript, light](screens/meeting-open.light.png) | ![SHIP-181 with its transcript, dark](screens/meeting-open.dark.png) |
| Match… an attendee | ![Match T. Okafor, light](screens/meeting-match.light.png) | ![Match T. Okafor, dark](screens/meeting-match.dark.png) |
| Overwrite the transcript | ![Overwrite dialog, light](screens/meeting-redact-confirm.light.png) | ![Overwrite dialog, dark](screens/meeting-redact-confirm.dark.png) |
| Meetings in a Feature's Links | ![Meetings group in Links, light](screens/feature-meetings.light.png) | ![Meetings group in Links, dark](screens/feature-meetings.dark.png) |

## First-time help (SHIP-2459)

Three pieces of first-time help, each shown once and stored in the `tours` user preference:

- **Welcome to ShipLean**, once per user
- the **project note**, once per project you open: a corner card with what's happening now, where to start and how to connect your agent
- **section welcomes**, the first time you open Sprints, Retrospectives, Inspection, Ways of working or Settings

A project's creator gets a setup checklist with agent prompts instead of the note. Everything is in [`ship-2459-welcome.md`](ship-2459-welcome.md). Not built yet.

| Screen | Light | Dark |
|---|---|---|
| Project note | ![Project note, light](screens/welcome-project.light.png) | ![Project note, dark](screens/welcome-project.dark.png) |
| First project ever | ![Welcome dialog, last panel, light](screens/welcome-first.light.png) | ![Welcome dialog, last panel, dark](screens/welcome-first.dark.png) |
| Creator's checklist | ![Set up Storefront, light](screens/welcome-setup.light.png) | ![Set up Storefront, dark](screens/welcome-setup.dark.png) |
| Sprints welcome | ![Sprints welcome, light](screens/welcome-sprints.light.png) | ![Sprints welcome, dark](screens/welcome-sprints.dark.png) |

## Design section (SHIP-2473)

A side-menu section after Boards, off until an admin turns it on. It reads a repo's `design/design-system.json` and shows how complete the design system is, with its tokens, components and current screens. Mock-ups are attachments on a Feature marked **Screen mock-up**, and the section collects them. Agents working in the repo are told where the files are. Everything is in [`ship-2473-design-section.md`](ship-2473-design-section.md). Not built yet.

| Screen | Light | Dark |
|---|---|---|
| Overview | ![Overview, light](screens/design.light.png) | ![Overview, dark](screens/design.dark.png) |
| Mock-ups | ![Mock-ups, light](screens/design-mockups.light.png) | ![Mock-ups, dark](screens/design-mockups.dark.png) |
| Mock-ups on the Feature | ![Mock-ups on the Feature, light](screens/design-feature.light.png) | ![Mock-ups on the Feature, dark](screens/design-feature.dark.png) |
| Attach and mark | ![Attach and mark, light](screens/design-attach.light.png) | ![Attach and mark, dark](screens/design-attach.dark.png) |
| Settings | ![Settings, light](screens/design-settings.light.png) | ![Settings, dark](screens/design-settings.dark.png) |

## Design review (SHIP-2551)

An HTML design on a Feature opens with a Review panel beside it. People answer the choices it shows, which settles the matching decision on the Feature, and comment on its parts. With an agent connected, they can send both to it, and the next version comes back with a reply to each comment. Off until an admin turns it on. The decisions, the contracts they change and what to bring across from Lavish are in [`ship-2551-design-review.md`](ship-2551-design-review.md). Not built yet.

| Screen | Light | Dark |
|---|---|---|
| An answer to confirm | ![An answer to confirm, light](screens/design-review-choice.light.png) | ![An answer to confirm, dark](screens/design-review-choice.dark.png) |
| A thread on its card | ![A thread on its card, light](screens/design-review-threads.light.png) | ![A thread on its card, dark](screens/design-review-threads.dark.png) |
| What goes in the batch | ![What goes in the batch, light](screens/design-review-send.light.png) | ![What goes in the batch, dark](screens/design-review-send.dark.png) |
| v4 with replies | ![v4 with replies, light](screens/design-review-v4.light.png) | ![v4 with replies, dark](screens/design-review-v4.dark.png) |

## Your profile on a phone (SHIP-733)

At 900px and below, Your profile follows `screens/profile-touch.css` and `profile-touch.js`, which `profile.html` loads (images and review in [mobile/README.md](mobile/README.md#your-profile-on-a-phone-ship-733)). Above 900px the page stays as it is, except Revoke (D4). The shared mobile rules are on SHIP-805 and aren't repeated here; nothing here changes them.

**Decided 2026-11-07 (every recommendation kept):** one long page of panels in the app's order: Profile, Password, Appearance, Your projects, Sessions and saved views, Connected agents (D1); Password is one row with Change password until it's tapped, at 900px and below only (D2); Leave asks first in the row, as on the desktop (D3); **Revoke asks first in the row, like Leave, at every width** (D4); the Claude Code line wraps, with a Copy button at 900px and below (D5); Density stays on phones (D6); no "Your profile" heading, since the top bar says it, and the intro line stays (D7); no new analytics: `viewport` on the existing events (D8).

- **Panels:** one column, 12px gutters. A panel's meta line goes under its heading, full width.
- **Forms:** labels above (`FormRow` at 900px and below, not only under 640px); fields full width, 36px, 16px text; buttons and segments 36px, segments equal width.
- **Profile:** a 56px avatar; 32px colour swatches, five to a row. Save and Discard move to the shared `SaveBar` (rule 15) while something is unsaved: "Unsaved profile changes" · Discard · Save, or "Enter a name to save" with Save off.
- **Password:** closed, the heading, its meta and Change password. Open: the three fields and the checks; Cancel and Change password share the footer row and "Forgot it?" goes under them. Cancel clears the fields and closes; a change closes it with the toast. Proxy and Google-only accounts still have no Password panel.
- **Your projects:** two-line rows: the key, then the name over the role; Leave (or "Only admin") on the right, always showing. The confirmation stacks its text over Cancel and Leave, equal width.
- **Connected agents:** three lines (name and host or unverified; scopes; last used and connected) and Revoke. Revoke opens a confirmation row like Leave's ("It stops working straight away, even mid-task"); Revoke there disconnects and shows the toast.
- **Measuring:** compare `profile.updated` per profile `screen.viewed` per week on phones against the desktop, and phone profile views as a share of all profile views, over the 4 weeks before and after release.

## Retrospectives search on a phone (SHIP-730)

At 900px and below, Retrospectives › Search follows `screens/search-touch.css` and `search-touch.js`, which `retros.html` loads (images and review in [mobile/README.md](mobile/README.md#retrospectives-search-on-a-phone-ship-730)). Above 900px nothing changes. The shared mobile rules are on SHIP-805 and aren't repeated here; nothing here changes them.

**Decided 2026-11-07 (every recommendation kept; full record with the options not taken in [mobile/search-decisions.md](mobile/search-decisions.md)):** one row per point on three lines: category and key, the point on two lines with the match marked, theme, sprint and author (D1); the whole retro opens full screen, ✕ at the top left, the retro named in the title slot, scrolled to the point (D2); the Filter sheet has choice chips for Category, Level, Written by and Decision, native selects for Sprint and Theme, and switches for No sprint, Unthemed and Recurring themes only (D3); each active filter is a chip under the bar with ✕, and Clear all with two or more (D4); ‹ › at the top right of the open retro step through the results, with “Result n of m” (D5); tablets get the phone layout (D6); no new analytics: `viewport` on `retro.searched` (D7).

- **Toolbar:** the search field alone on the first row, full width, 40px, 16px text, keyboard key Search; then Filter (n) and “n points in m retros”; then the filter chips. Not sticky.
- **Filter sheet:** changes apply as you pick and go in the address; the foot has Clear and “Show n points” with the live count.
- **Result row:** category · key; the point, two lines, the match marked; “Root cause: …” when it matched there, or “Match in the raw failure log”; # theme, ↻, sprint, avatar. The whole row opens the retro.
- **The open retro:** the desktop panel full screen: author, role and date, Open the item's retros and Sprint retro, the four categories stacked, the point outlined, Compiled from and the raw log. Opening adds a history entry (`selected`, `point`), so Back closes it; ‹ › replace it.
- **Notes:** SHIP-727's touch notes; the # theme opens Move to theme, ⋯ on your own point opens Move to theme… and Archive; New action item is the shared full-screen dialog (SHIP-727 D5 and D8).
- **No results:** says what was searched, with Clear search and filters.
- **Mock only:** `retros.html`'s desktop filters now match the real app (No sprint, Unthemed, Clear, Undecided / Actioned / Not needed, every filter in the address). `?theme=` is both the theme filter and `shared.js`'s light/dark switch; `shared.js` now takes only `light` or `dark`.

## Backlog patterns (`screens/backlog.html`, `screens/features.html`)

- **List and Planning are two modes of the Stories backlog.** List is the plain ranked backlog with Sprint and Assignee columns. Scheduled items stay in the list with a sprint chip, and the current sprint's chip is accent. Completed items are hidden unless **Completed** is ticked.
- **+ New work item** opens an inline row at the top with a type menu (only types at this level: User Story or Bug) and a title field. Enter adds it with the next key and keeps the row open (`N` and **+ Add** add where you are, see Planning many rows), and Esc closes it. A new item has no estimate, shown as a warn `?`.
- **Show parents** groups rows under Epic › Feature (› nested Feature) header rows. Header rows show their state and the open points under them, collapse with ▼, and aren't ranked here. Stories with no Feature collect under **No parent**. Dropping a row on a Feature header reparents it, and dropping it on a row in another Feature puts it just above that row and takes that row's parent. A toast confirms each move.
- **Filter** opens the Criteria builder: one group of `field · operator · value` clauses joined by **All** or **Any**, with fields from the fixed field list. Active clauses show as chips in the toolbar. While a filter is on, dragging is off (a banner says why) and `#` keeps showing each item's place in the full backlog.
- **Columns** is a per-user, per-level checklist. Key and Title can't be hidden.
- **Real time** (Preview panel actions): a teammate's edit flashes the row and a toast names who did it. When the connection drops, a warn banner offers Retry now, and on reconnect the screen refetches and says how many changes arrived. A **409** on a stale revision shows who changed what, with **Use mine** (resend against the new revision) or **Keep theirs**.
- **Features and Epics levels** have the same toolbar, without Planning mode. **Pts** shows the item's own estimate with the sum of everything under it greyed beside it, in warn when the sum is more than 25% over. **Progress** counts child stories and bugs by state category (done, in progress, not started), including those under nested Features. On the Epics level, a **Features** column counts Features including nested ones.
- **Empty project** (Preview panel): the first-run state offers **+ New user story** and **Import from Jira**, and links to creating Sprint 1.

## Board patterns (`screens/board.html`)

- **Columns are not states.** Each column maps to one state per type (Ready is New for a User Story and Triaged for a Bug). The header's second line shows the mapping, and dragging a card sets the column while the state follows. The toast names both: `SHIP-158 → In progress (state Active)`, or `(state stays New)` when two columns share a state.
- **WIP limits:** the header shows `count/limit` across every swimlane, counting both halves of a split column. Over the limit the count and the header turn danger. Drops are never blocked.
- **Split columns:** Ready is split into **Doing** and **Done** sub-columns that keep the same state. Done (dashed) means ready to be pulled into the next column.
- **Definition of done:** ⓘ on each column opens a popover with the state per type, the WIP note and the column's definition of done rendered from markdown, with a link to edit it in Board settings.
- **Swimlanes:** Expedite (criteria `Priority = 1`) sits above the Default lane. Each lane collapses with ▼ and shows its card count and open points. Dropping a card into the other lane writes the lane's criteria (Expedite sets Priority 1, leaving it sets Priority 2). Swimlanes can be switched off per user.
- **Cards:** type icon, key and points (warn `?` when unestimated), title, the parent Feature with the `☑ 2/4` task roll-up and the assignee, then tags in the board's tag colours. An unassigned card shows a dashed avatar, because work is pulled. **Compact** shows only the key, points, avatar and one line of title.
- **Card style rules:** first match wins. Tag Blocked tints the card pink and tag Spike purple, both mixed from tokens, with a 3px bar on the left.
- **Pull rule:** dropping an unassigned card into a column mapped to an In Progress state assigns it to whoever moved it, and the toast says so.
- **Moving and ordering:** drop on a card to put it just above (this also reorders within a column), or on the empty part of a cell to put it at the end. Alt+←/→ on a focused card changes column and Alt+↑/↓ reorders.
- **Done** shows the 4 most recent cards in each lane, then **Show older**. **+ New item** at the top of New adds a User Story with the next key.
- **Filter:** keyword, people (or Unassigned) and sprint. Hidden cards still count towards WIP, and the filter bar says so.
- **Real time:** a teammate's move slides the card to its new place, flashes it and names who moved it. A board settings change from a teammate flashes the column header. A dropped connection shows a warn banner with Retry now, and on reconnect the board refetches.

## Board settings patterns (`screens/board-settings.html`)

- **Same shell as the Taskboard settings:** a dialog over the dimmed board, with the nav grouped as **Cards** (Fields, Styles, Tag colours, Annotations) and **Board** (Columns, Swimlanes, Card reordering). It's wider (1080px) to fit the column state matrix. `?pane=` opens a section; Columns is the default. The columns, WIP limits, split and definitions of done are the same as `board.html`.
- **Changes are held until Save.** A dot marks each section with unsaved changes, and the footer names them. Save publishes `BoardSettingsChanged` and every open board updates. Cancel drops the changes, and closing with unsaved changes asks you to Save or Cancel first.
- **Columns are not states.** Each column has a name, WIP limit, Split into Doing / Done, a markdown Definition of done (shown behind ⓘ on the column header) and one state per work item type. Two columns can share a state; a state changed elsewhere moves the card to the first column mapped to it. The first and last columns stay in place and have no WIP limit or split.
- **Every state must be on a column.** Each unmapped state (Removed category excepted) gets a warn callout, such as "Bug state Triaged isn't on any column: cards in it would disappear from the board", with a one-click fix (Preview action **Unmap Triaged**). The Columns nav item and the footer show a warning too. It's a warning, not a block.
- **A column with cards can't be deleted;** an inline message says to move the cards first. New columns go in before the last one. Drag ⠿ or Alt+↑/↓ reorders.
- **Swimlanes** are ordered rule boxes: name, colour, and Criteria (field · operator · value, All or Any) or Manual. Criteria lanes are checked from the top and the first match wins; other cards stay in the manual lane they were dragged to, or go to the default lane, which can be renamed and moved but not deleted.
- **Fields** are set per type (User Story / Bug), with up to 10 extra fields from the fixed field list and a live preview card. **Styles** are ordered rules (first match wins) with a colour, bold, italic, underline, Enabled and criteria; preview cards say which rule won. **Tag colours** come from the semantic swatch set (`accent`, `ok`, `warn`, `info`, `danger`, `purple`, `muted`; purple is `--color-purple`, the Spike label colour); the backlog at the same level borrows them. **Annotations** turn on child roll-ups (on the Stories board only Tasks applies). **Card reordering** chooses whether dragging within a column changes backlog order.
- **409 on save** (Preview action): if a teammate saved other sections first, theirs are kept and yours apply on top.

## Features and Epics board decisions

These were decided while reviewing the Features and Epics boards on 2026-10-24.

1. **Roll-ups are counts per child type**, closed over total, with type icons: `S 3/6 · B 1/2 · F 0/1` on a Feature, `F 1/3 · S 7/10 · B 2/3` on an Epic. They count everything below, including under nested Features. Green when all are closed.
2. **A nested Feature is its own card** on the Features board, with its parent Feature on the parent line. The parent's roll-ups include it (`F 0/1`) and the stories and bugs under it.
3. **Clicking a roll-up lists the children inline** on the card (open ones first, then closed, each with its state), with **+ User story** and **+ Bug** (or **+ Feature** on the Epics board) at the bottom.
4. **Lanes on the Features board are a per-user toggle: None or By Epic.** By Epic shows one lane per Epic in backlog order, empty ones included. Dropping a Feature into another Epic's lane makes that Epic its parent. The Epics board has no lanes.
5. **The assignee on a Feature or Epic is its owner, set by hand.** There's no pull rule above the Stories level.
6. **Moving a card into Done with open children asks first.** The dialog lists what's still open, with **Move to Done anyway** or **Cancel**. A teammate's move arrives without asking. In Done, the roll-ups that aren't complete turn warn. (This went against the recommendation, which was to allow it with a toast.)
7. **When the last child closes, the card offers Move to Done.** Nothing moves on its own, the same as the Taskboard's Move to Resolved.
8. **Default columns:** Features board New · Shaping · In progress (WIP 3) · Releasing (WIP 2) · Done; Epics board New · In progress (WIP 3) · Rolling out · Done. Each board has one type, so each column maps to one state. They're editable in Board settings.

**Model changes for #1:** Card Annotation gains a `features` type (the Epics board, and nested Features on the Features board). The Lanes toggle is a per-user view preference, generated from the Epics rather than stored as Swimlane rows.

## Features and Epics board patterns (`screens/features-board.html`)

- **Cards:** type icon, key, the item's own points with the sum of the stories and bugs below greyed beside it (`20 · Σ26`, warn when the sum is more than 25% over), title, parent (Epic, or parent Feature), roll-ups, owner, tags in this board's tag colours. **Compact** drops the parent line and tags but keeps the roll-ups.
- **Feature states drive the Epics board's roll-ups**, so the two boards always agree. Closing a story on the Stories board ticks up its Feature's and Epic's roll-ups in real time (a plain `WorkItemUpdated`).
- **Filter:** keyword, owner (or No owner) and Epic. Features and Epics don't have sprints.
- Everything else works as on the Stories board: WIP counts and danger headers, ⓘ definition of done, drop-above ordering, Alt+arrow keys, Done showing the 4 most recent, + New Feature (or Epic) at the top of New, and the real-time states.

## Work item form patterns (`screens/work-item.html`)

- **A full page under Backlogs**, opened from any backlog row, with `← Back to Stories backlog`. `?key=SHIP-153` shows a Bug.
- **Save model, not real time:** every field edit marks the form dirty, puts an accent dot after that field's label and turns on **Save** and **Discard** in the header (Ctrl+S saves). One save writes one revision. Leaving with unsaved changes is blocked with a toast.
- **Field strip:** State (a menu grouped by state category, including the project's custom states), Assignee (empty means unassigned, because work is pulled), Sprint (Backlog, current and future sprints), Story points (empty shows a warn `?`), Priority 1 to 4, Parent (Features under their Epic, searchable, shown as the Epic › Feature path) and Tags.
- **Picking up:** moving an unassigned item into an In Progress state assigns it to you, with a toast.
- **Main column:** Description in markdown with View and Edit. A User Story has Acceptance criteria as a checklist with an `n/m met` chip; a Bug has Repro steps and Severity (1 Critical to 4 Low, separate from Priority). Then Tasks, where task points show as `—`, and Discussion with @mentions.
- **Saved straight away:** tasks, comments and attachments are their own records, so they don't wait for Save and don't add form revisions. Links are saved with the form.
- **Side column:** Links grouped by type with + Add link; Attachments; History, newest first, each revision listing who changed which field from → to, with Jira changelog revisions marked `from Jira`; and Imported from Jira with the external key when the item came from an import.
- **409 on a stale revision:** if someone saved first, Save is refused and an inline banner lists their changes (`Story points 5 → 8 by Mei Lin, revision 7`), flags fields you both changed, and lists yours. **Reload theirs** drops your changes. **Re-apply mine** puts them on top of the new revision, ready to save again.

## Feature form decisions

These come from [#2](https://github.com/joeldickson/ShipLean/issues/2) and the review of these screens on 2026-10-25.

1. **The Feature gains Goal, Status, Verified at, Blocked by and Parked reason.** Goal sits above the description. Status is one honest line. Verified at is set whenever Status is written or confirmed with **Still true**.
2. **Default Feature workflow: Idea (Proposed), Active, Blocked, Parked (In Progress), Done (Completed).** Blocked needs Blocked by (a person or free text, plus since when). Parked needs a reason and can say what would revive it. Save is refused until the required field is filled.
3. **The status lives in a band under the field strip**, full width, so it's the first thing you read and has room for Blocked by and Parked reason.
4. **Blocked and Parked keep the In Progress dot.** State colour still follows the category; the band is what looks different. Boards that want Blocked red use card style rules (Board settings · Styles), so nothing is hard-coded.
5. **Links move to a section in the main column** on the Feature form, with URL cards two across and bigger previews. The rail holds Attachments and History.
6. **A Markdown attachment opens rendered on its own page** under the work item, with a linkable URL.
7. **Attachments have no version history.** The same name again replaces the file and soft-deletes the old copy; only the description keeps revisions. Limits are **25 MB a file and 250 MB a Feature**. Markdown attachments are **searchable** in the same index as descriptions.
8. **Images resolve against the same work item's attachments.** External image URLs never render (tracking and leak risk); they show a placeholder, and the editor warns before Save. SVG is sanitised.
9. **Link previews:** GitHub pull requests and issues show live state; GitLab does too when an instance GitLab URL is configured. Other public pages get an Open Graph card fetched by the server (public addresses only unless an admin allow-lists the host, 5 s and 1 MB caps, no cookies). A host ShipLean can't reach gets a fallback card, and an agent can report its state with `report_link_state`; the card says who reported it and when.
10. **Versioned drafts collapse to the latest on import** (`design-v0.1…v0.4` → `design-v0.4.md`).

## Feature form patterns (`screens/feature.html`, `screens/attachment.html`)

- **The story form, one level up.** Same header, Save model, field strip and History. The strip swaps Sprint, Story points and Priority for **Epic**, **Slug** (the Feature's unique external key, shown read-only), **Started** and the stories-and-bugs count.
- **Status band:** state pill, the status line, `✓ Verified 2 days ago` (amber `⚠` after 14 days), who set it and whether through an MCP tool. **Still true** confirms it without editing (one revision, Verified at only). **Edit status** opens the band editor; picking Blocked or Parked opens it with the required field focused.
- **Main column:** Goal, Measure and Decisions and questions, each a closed panel with a border on every side, then Description (View/Edit; pasting an image attaches it and inserts `![](name)`), Links, Stories and bugs (the to-dos, each its own work item), then the **Log**: the Discussion, newest first, with agent entries marked `Agent · via MCP`. **⋯ → Mark superseded** strikes an entry through and keeps it.
- **Measure panel** (SHIP-3322), under Goal: what is measured, then Today, Target, By and Where the number comes from in one row (two by two on phones), then the result when there is one: a **Met** (ok) or **Not met** (warn) chip (none when that is not known), the value and the day. Empty it reads `No measure yet. Planning this Feature needs one.` **Edit** swaps it for seven fields (one column on phones) that are part of the form's draft; Save sends the measure whole, clearing every field removes it, and a refusal shows under the field it names. Changing a stored result's value clears its day and Met; changing the target or what is measured clears Met alone. The phone app does not show it.
- **Task board** (right of the Stories and bugs header) opens the Feature board for this Feature and the Features under it.
- **Links section:** work item links as rows, then URL cards grouped Code and Pages. A card shows the number, title, live state chip (Open, Draft, Merged, Closed), where it lives and where the state came from (`live · 4 min ago` or `reported by <agent> · 3 h ago`), plus the optional one-line note. **+ Add link** takes a pasted URL and shows the preview it will get before adding.
- **Attachments rail:** grouped by what opening them does: Markdown (opens rendered), Images (preview), Files (download). Dropping files anywhere on the form shows each file's outcome first; a name that already exists is flagged **Replace**.
- **Markdown attachment page:** the rendered file and its source fill the width beside the side panel, so wide tables get the room. Neither has a maximum width.
- **New Feature** (`features.html?dialog=new`): Title, Epic, Slug (suggested from the title until edited, checked live), Goal, Start as Idea or Active, and a first Status line. `create_feature` takes the same fields.

## Settings patterns (`screens/settings.html`)

- **One draft, one Save.** A tab list on the left (General, States, Members, Sprints & forecast, Integrations) edits one draft of the project's settings. The header shows `N unsaved changes`, which lists every change and jumps to it. Tabs with changes get a dot, changed rows get a warn edge, and Discard puts everything back. Ctrl/⌘+S saves, and Save with errors jumps to the first one.
- **General:** name and description are editable. The project key `SHIP` is shown locked, with the reason: it is set at creation and never changes, so `SHIP-123` links never break. The next item number (`SHIP-184`) is information only. Working days are Mon to Sun toggles, with at least one on.
- **States** (the only process customisation in v1): pick a type, then rename a state in place, change its category, drag to reorder (or Alt+↑/↓) and add or delete states. The dot's colour follows the category, never the name. The order is the order in state menus, and for Task the order of the Taskboard columns. SHIP's custom states are Bug `Triaged` (Proposed) and Task `In review` (Resolved).
- **Rules for states:** names are unique per type. Every type keeps a Proposed state (new items start in the first one) and a Completed state, so the last of either can't be deleted. Deleting a state that has items asks where to move them first, and the move happens on Save.
- **Board mapping on States:** each row shows the board column mapped to that state. A new state shows Not mapped with a link to Board settings.
- **Members:** role (Admin or Member), joined date and open items. Removing someone waits for Save and can be undone. The last admin can't be removed or made a Member.
- **Sprints & forecast:** links to All sprints. The velocity window (last N sprints, default 3) and the velocity override (blank uses the calculated velocity) show the resulting forecast velocity and which sprints are in the window.
- **Integrations:** the Jira connection summary with Test connection, managed in Jira import.
- **Prompts** (SHIP-744): the last tab, a page of its own that saves each prompt on its own versioned history rather than through the settings draft. See [Prompts](#prompts-ship-744).
- **Read-only for members** (Preview panel): someone who isn't an admin sees every tab with the controls disabled, and a banner naming who to ask.

## Jira import patterns (`screens/import.html`)

- **One Jira project into one ShipLean project**, never a whole Jira site. A stepper runs across the top: **Connection · Jira project · Project key · Mapping · Run**. Each step shows a one-line summary and can be clicked. Next is disabled until the step is valid.
- **Connection:** Jira Cloud (email and API token) or Server / Data Center (personal access token). The token is encrypted at rest and never shown again, so a saved one shows its last four characters and **Replace**. **Test connection** shows who you're connected as, or the error with what to check.
- **Jira project:** a searchable table with key, name, type, lead, issue count and last updated. A project imported before shows `Imported → MOB`, and picking it re-runs that job with its key fixed.
- **Project key:** suggested from the Jira key with digits removed and trimmed to 4 letters (`PLATFORM` → `PLAT`), checked live (2 to 4 letters A to Z, unique). The example shows `PLATFORM-123 → PLAT-123` and the next number after the highest imported one. The target is a new project or an existing empty one.
- **Mapping**, reviewed before the run, with a warnings strip first (warnings never block the run): **Issue types** (Epic → Feature, Story → User Story, Bug → Bug, Task → User Story, Sub-task → Task, or Don't import); **Statuses → States** grouped by ShipLean type, mapping to an existing state or **Create new state** with the category from Jira's status category; **Users** matched by email, with Create user, Same person as, or Attribute to "Jira import"; and **Fields** (story points field, tags, sprints, parent, links, comments, attachments, changelog).
- **Run:** progress overall and per entity, a live log, and an error log with **Retry** per row or **Retry all**. An item that keeps failing offers **Skip**.
- **Re-runnable:** a second run matches on External Ref and updates items instead of duplicating them, adds issues that are new in Jira, and never deletes anything. **Import jobs** lists each job with **Re-run**.

## Open questions from these pages

- Board: should dropping into a criteria swimlane write the field (as drawn), or should criteria lanes refuse manual drops?
- Board: should Done hide items closed in past sprints by count (as drawn) or by age?
- Settings: may members change board settings, or only admins (project settings are admin only as drawn)?
- Work item form: should comments, attachments and task changes appear in History, or only field changes (as drawn)?
- Jira import: should a re-run reuse the saved mapping as it is, or show Mapping again for new statuses and users?
- Board settings: changes wait for Save, while the Taskboard settings apply straight away. Which should both do?
- Work item form: Links moved to the main column on the Feature form. Should the story and bug form follow, so the two stay alike?
- Sample data: `shared.js` still gives Features the story states (New, Active). Moving them to the default Feature workflow changes the backlog and board screenshots, so it's left for the slice that builds it.

## Planning screen patterns (`screens/planning.html`)

- **A mode of the Stories backlog, not a separate screen:** a **List / Planning** switch next to the Epics · Features · Stories level picker. List (`backlog.html`) is the plain ranked backlog. Planning adds the sprint sections above it.
- **Sections:** the current sprint, then each future sprint, then **+ Create sprint**, then **Backlog**. Past sprints don't appear here; they live under All sprints. Every section is the same `backlog_order` filtered by `sprint_id`, so rank is the same everywhere. Numbers restart in each section.
- **Section header:** ▼ collapse, the name, a `Current` chip, dates and item count, then a capacity bar with `committed / team capacity pts` and either `n free` or `+n over` in danger. A sprint with no capacity entries shows a muted bar and a `velocity` chip. Over capacity is a warning only; drops are never blocked.
- **Moving work:** drag a row into another section to plan or unplan it (writes `sprint_id`). Drop on a row to put it just above that row (also writes `backlog_order`), or drop on a section header to change only the sprint. An empty sprint shows a dashed drop zone. With the keyboard, **Alt+↑/↓** on a row's ⠿ grip moves it past its neighbour, crossing into the next section at either end. A toast confirms every move.
- **Forecast** (toggle, on by default): shown in the Backlog section only. The header says `Forecast at velocity 21 (average of last 3 sprints)` and has **Override**. A labelled accent line (`→ Sprint 26`) marks the last item that fits each sprint.
- **Real time:** a teammate's move animates in place with a brief highlight and a toast naming who moved what. A stale write (409 on `revision`) refetches the row.

## Sprint screens patterns

- **Sprint header** (Sprint backlog, Capacity; the Taskboard uses a slim version): a sprint picker (`Sprint 24 ▾`), `Current` or `Ended` chip, dates, working days left, the goal with Edit, a link to All sprints, and **Close sprint** on a running or ended sprint nobody has closed. Tabs underneath: **Backlog · Taskboard · Capacity**.
- **Sprint backlog** (`screens/sprint-backlog.html`):
  - KPIs: `committed / team capacity pts` (with an edit link to Capacity), completed points, and a **burndown** (points remaining against a dashed ideal line, read from revisions).
  - The table lists stories and bugs in backlog order, with tasks expandable under each. State is changed in place from a compact menu. Task rows show `—` for points.
  - The rail shows **Ready to pick up** (unassigned and not started, with the parent), **In progress now** (each member and how many items they have active, with no comparison to capacity) and **Points by state** (grouped by category).
- **Capacity** (`screens/capacity.html`):
  - One row per member with a points field and an optional note. The footer total is the **team capacity**.
  - The summary shows team capacity, committed and velocity, a bar, the room left (or how far over), and a sense check against velocity: in line within 10%, otherwise a warn callout.
  - **Copy from Sprint 23** fills the numbers from the previous sprint; **Clear** goes back to velocity.
- **All sprints** (`screens/sprints.html`):
  - The velocity chart shows committed vs completed for the last five sprints, with the velocity line.
  - The table runs newest first, with Status computed from the dates. Team capacity shows `21 · velocity` when nobody has entered any, and a dotted underline when a member left a note.
  - The **New sprint** rail form defaults to the next number, starts the next working day after the last sprint, and has the same length as it. The checkbox copies each member's capacity. Overlapping dates are rejected inline.
- **Close sprint** (`screens/sprint-end.html`):
  - A person opens it with **Close sprint** in the sprint header, on every sprint tab. Nothing opens by itself. A sprint past its end date that nobody has closed just keeps the button (SHIP-549, decided by Joel on 4 Nov 2026).
  - With nothing unfinished it's a short confirmation instead of the list.
  - Closing a running sprint moves its end date to today, and the dialog says so. Status comes from the dates, so the sprint keeps its `Current` chip until midnight, without the button.
  - It lists each unfinished item with its state, points, open tasks and assignee, and a destination menu: **Move to Sprint 25** (default), **Back to top of backlog** or **Leave in Sprint 24**. **Set all to** buttons change every row at once.
  - A live callout shows the next sprint's total against its team capacity, as a warning when it goes over. A second callout explains that the ended sprint's history doesn't change.
  - **Close sprint** is done once for everyone, in real time, and can't be undone. **Cancel** leaves the sprint open and changes nothing. A sprint's dates can be edited until it has ended and been closed; after that they are locked. Sprints that had already ended when this shipped stay open with the button.

## Taskboard decisions

These were decided while reviewing the Taskboard on 2026-10-24.

1. **Columns are the Task states, one to one,** in state order with Removed left out. There's no separate column mapping on the Taskboard; to change the columns, edit the project's Task states. (SHIP's custom `In review` state in the Resolved category shows a fourth column.)
2. **Group by Stories or People,** plus a face filter. People rows show only the name and a task count, never points or anything compared with capacity.
3. **When a row's last task closes, the row offers Move to Resolved.** The story doesn't change on its own; the prompt can be dismissed.
4. **Rows for completed stories start collapsed** to one line, with per-column counts.
5. **Pick up** on an unassigned card assigns you and moves it to the first In Progress state.
6. **Dragging a task to another row changes its parent.**
7. **Slim sprint header:** name, Current chip, dates and days left on one line. No KPIs, burndown or goal; those stay on the Backlog tab, so the board gets the height.
8. **A Task's parent is optional.** Unparented tasks sit in their own row at the bottom of the board and carry no sprint points.

**Model change from decision 8:** issue #1's hierarchy table should read Task → parent User Story, Bug, or none.

**Still open:**
- The Sprint backlog screen doesn't list unparented tasks yet. They could go in a last "No parent" group there too.

## Paper cards decision

Decided in [issue #3](https://github.com/ShipLean/ShipLean/issues/3), and drawn on the Board, Features/Epics board and Taskboard screens (tokens above). Cards are paper in both themes, not themed surfaces: white index cards for stories, features and epics, pink for bugs, yellow post-its for tasks (paler than a stock canary so text stays easy to read), with the same light-theme ink in dark mode. A style rule tints the paper and keeps the 3px left bar. The task's type icon stays on its post-it. On the Taskboard the story or bug row header is drawn as an inset index card; the Unparented row and the People rows stay plain.

## Taskboard patterns (`screens/taskboard.html`)

- **Rows:** the sprint's stories and bugs in `backlog_order`, then **Unparented** (always last, even when empty, so there's somewhere to drop or add a task). **Columns:** the Task states. Header cells show the state dot and the count of visible cards.
- **Row header** is the story or bug card: ▼ collapse, type icon, key, points, title, state (changed in place from a menu), assignee and a `☑ done/total` bar. A collapsed row is one line, with counts in each column.
- **Task card:** type icon and title, then the fields turned on in settings (key, tags, points, assignee). Grouped by People, the card also shows its parent (or "No parent"). Style rules tint the card and can bold the title; tags use the Taskboard's tag colours. Unassigned cards show a dashed avatar, and **Pick up** on hover or focus.
- **Moving work:** drag a card to another cell. The column writes `state_id`; the row writes `parent_id` (Stories) or `assigned_to` (People; dropping on Unassigned clears it). Dropping on a card puts it just above that card. With the keyboard, **Alt+←/→** changes column and **Alt+↑/↓** changes row. Moving an unassigned task into an In Progress state assigns whoever moved it. A toast confirms every move.
- **+ Task** sits in the first column of each row (including Unparented). Enter adds the task and keeps the box open for the next; Esc closes it.
- **Toolbar:** sprint tabs, **Group by** Stories / People, the face filter (people plus Unassigned; hides other cards), Filter, **⚙ Settings** and **+ Add story or bug**.
- **Settings dialog** (same shell as Board settings; Card Field Setting, Card Style Rule and Tag Colour rows stored against the Taskboard): **Fields** as the built model: a Task / User Story / Bug switch, then Core fields and Additional fields (up to 10) side by side (one column at 900px and below), and Task progress under them for row headers (SHIP-1868); **Styles** as ordered rules (first match wins) with a colour, bold and Criteria clauses; **Tag colours** from the semantic token set. **Columns** is shown disabled, pointing at Task states. Changes apply to the board straight away.
- **Real time:** a teammate's move animates into place with a highlight and a toast naming who did what. Remote events carry state and parent, never a row. A stale write (409 on `revision`) snaps the card back and refetches it.

## Feature board decisions

These were decided while reviewing the Feature board on 2026-10-28.

1. **A Feature board is the Taskboard scoped to a Feature, not a sprint.** Rows are the Feature's stories and bugs in any sprint or the Backlog. Columns are the Task states, as on the Taskboard. It reuses the Taskboard's grid, row headers, cards and card settings (Fields, Styles, Tag colours); there is no second settings document.
2. **The entry point is Task board, right-aligned in the Stories and bugs header** on the Feature form. The page is called **Feature board**.
3. **A parent Feature gets one board section per Feature in its tree**, depth first and indented by depth, with its own stories first ("Directly under …"). The page header rolls up the whole tree, and jump chips go to each section.
4. **Grouped by People, it is one grid for the whole tree,** not one per section, so it answers "who's on what" in one place. On a tree with more than one Feature, each card shows Feature › story above its title.
5. **Same editing as the Taskboard:** drag between cells, + Task and the state select. **A move never changes a sprint**: the column writes the state, the row writes the parent (any story or bug in the tree) or the assignee.
6. **Closed stories and bugs start collapsed,** as on the Taskboard.
7. **No sprint filter.** Each row header shows a sprint pill (the current sprint tinted, `Backlog` dashed), and the header lists the sprints the tree spans.
8. **No Unparented row.** A Feature board holds only tasks that have a story or bug in the tree.

## Feature board patterns (`screens/feature-board.html`)

- **Header:** ← back to the Feature, type icon, key, title and state, `N Features under it` on a parent, then the roll-up for the tree: stories and bugs closed, points closed (bar), tasks closed and the sprints it spans.
- **Toolbar:** Group by Stories / People, the face filter, ⚙ Settings (the Taskboard's dialog) and + Add story or bug (added under this Feature). No sprint tabs.
- **Sections** (parent Feature only): a header with ▼ collapse, type icon, key, title, `in <parent>` when nested two deep, state, `closed/total stories`, `closed/total pts` and Open Feature ↗. Each section has its own column headers, sticky while it scrolls. A Feature with no stories or bugs yet shows one line.
- **Row header:** the Taskboard's story card plus the sprint pill after the key. A story with no tasks still gets a row, showing `No tasks yet` and + Task.

## Account and admin decisions

These were decided while reviewing the account and admin screens on 2026-10-24.

1. **The first admin comes from environment variables on first boot**: `SHIPLEAN_ADMIN_EMAIL` and `SHIPLEAN_ADMIN_PASSWORD`. There's no first-run setup page and no sign-up.
2. **Everyone can create projects**, and becomes the new project's Admin. An instance setting can limit it to instance admins.
3. **A new project starts from ShipLean's defaults or copies settings from a project you're in**: states, board and Taskboard settings, working days and the velocity window. Never work items, sprints, members or the Jira connection.
4. **Sprint 1 is optional on the New project page, and on by default**, with a start date and length. New sprints copy the length of the one before (which settles the open sprint-length question).
5. **Instance settings live in the user menu**, for instance admins only.
6. **Instance admins see every project in Instance settings** but open one only by joining it. **Join as admin** adds them to its Members, where everyone can see it.
7. **People created by Jira import are real users with no password** until an admin uses **Set up sign-in**.
8. **Forgotten passwords: an admin resets them and hands over a one-time password.** ShipLean sends no email in v1.
9. **Avatar: a colour, plus an optional uploaded photo.** The colour sits behind the initials, or behind the photo while it loads and wherever it can't be shown. (Went against the recommendation of colour only.)
10. **Only instance admins can change someone's email.** It's read-only on Your profile.

**Model changes for #1:** Instance settings gains `project_creation` (everyone | admins). User gains sign-in fields (password hash, `must_change_password`, `security_stamp`, failed attempts, `locked_until`, `disabled_at`, `last_sign_in_at`), `avatar_colour`, an optional avatar photo (stored like an attachment), and preferences (theme, density). A user created by Jira import has no password. Users are never hard-deleted; the last active instance admin can't be disabled or demoted, and nobody can do either to themselves. The screen table gains Sign in, New project, Instance settings and Your profile.

## Account and admin patterns

- **User menu:** the signed-in user at the bottom of the side menu is a button. It opens upwards with your name and email, **Your profile**, **Instance settings** (instance admins only, with an Admin chip) and **Sign out**. Pages that belong to the install or to you (New project, Instance settings, Your profile) start the breadcrumb at `ShipLean` instead of the project key and have no Live dot; the side menu keeps the project you came from.
- **Sign in** (`screens/signin.html`): email and password. No side menu; the top bar shows the instance name. No sign-up and no reset email: the footer says to ask your ShipLean admin. A failed sign-in always shows the same sentence (unknown email, wrong password, locked, disabled, rate limited). Signing in with an admin's one-time password goes to **Choose your own password** before anything else. Signed out and session ended (password changed or reset) show a note above the form. Someone in no projects gets **You're not in any projects yet**, with + New project and Import from Jira.
- **New project** (`screens/new-project.html`): opened from + New project in the project picker. The key is suggested from the name until you type your own (one word: its first 4 letters; several: initials), is forced to uppercase, and is checked live (2 to 4 letters, A to Z, unique). A key used by a project you're not in says only "another project". Up to three **other free keys** are offered. The rail shows `CSH-1` and says the key is permanent; the Create button names it (`Create CSH`). **Start from** ShipLean defaults or another project's settings (states, board and Taskboard settings, working days, velocity window; never work items, sprints, members or the Jira connection). You're the Admin. **Create Sprint 1** is optional and on, with start date and length. Create opens the empty backlog.
- **Instance settings** (`screens/instance.html`): General is one draft with Save (name, base URL checked against the address in use, who can create projects, and the fixed sign-in rules). On **Users** each action applies at once: + Add user and Reset password show a **one-time password once**, to hand over yourself, since ShipLean sends no email. Statuses: Active, One-time password not used yet, Locked (Unlock), Can't sign in yet (created by Jira import; **Set up sign-in**), Disabled. You can't disable yourself or remove your own admin rights, one active admin always remains, and there is no delete. **Projects** lists every project on the install, flags one with no active admin, and offers **Join as admin**.
- **Your profile** (`screens/profile.html`): display name, an optional photo (Upload, Replace, Remove; PNG, JPEG or WebP up to 2 MB, cropped to a circle) and a colour, with a preview on a card and in the presence stack, read-only email, theme and density (applied at once and stored on the account), password change (signs out other sessions), your projects with Leave (the only admin can't), Sign out everywhere else and Reset saved views.

## Retrospective decisions

These were decided while reviewing the retrospective screens on 2026-11-01 (SHIP-82, under the Retrospective epic SHIP-83).

1. **Retrospectives is its own side-menu item directly below Sprints**, with **Search** and **Insights** under it. **Each sprint gets a fourth tab, Retro**, after Capacity.
2. **The sprint Retro tab opens on By category, grouped by theme.** By work item is the other view.
3. **Four categories:** Went well, Went badly, Can be improved, Not in the plan.
4. **A sub-agent's raw failure log** (Blockers, Assumptions disproved, Friction) **is kept verbatim**, shown collapsed under its story retro, and searchable.
5. **ShipLean clusters the points into themes itself.** Agents send no theme. People can merge or rename a theme, or move a point to another one.
6. **Action item is a new work item type at the level of Story and Bug** (icon `A`, `--type-action`). It sits in the Stories backlog, carries points, is pulled into a sprint like a story, and links to the theme it addresses.
7. **Impact is worked out automatically**, with no confirm step: the theme's mentions per sprint after the action item closed against before. At most half is *Helped*, lower is *Some effect*, the same or higher is *No effect*, and no full sprint since is *Too early*.
8. **Agents and people both add points.** An agent's text is read-only; its theme can be changed.

## Retrospective patterns (`screens/sprint-retro.html`, `screens/retros.html`, `screens/retro-insights.html`)

- **Who wrote it:** every point shows the work item it belongs to (type icon and key), the person's avatar and, for an agent, its `agent_name` in a purple chip (`Claude Code · lane A`). A conductor's feature retro is marked **Feature** and has a blue left edge; Went badly points carry **Root cause**.
- **Sprint Retro tab:** the header KPIs are finished items with a retro, recurring themes, points to decide and action items raised. Columns run Went well, Not in the plan, Went badly, Can be improved; inside a column one group per theme, largest first, with a **Recurring** chip. **+ Action item** on a point opens the [action item dialog](#retro-improvements-ship-497); the point then shows the item's key and state. **Written by** filters All / Agents / People, and **To decide** shows only undecided points. **+ Add** under a column adds a person's point. The rail lists **Coverage** (finished stories, bugs and features, ✓ or *missing*; a feature is *waiting* until its last story closes), **Action items** (where each is planned) and **Recurring** themes with a mentions strip, a dashed line where a fix shipped.
- **Recurring:** a theme mentioned (in Went badly or Not in the plan) in 3 of the last 4 sprints, with no closed action item that Helped. Status per theme: Recurring, Being addressed (an open action item), Resolved (a fix Helped), Quiet.
- **Search:** one row per point. The search covers point text, root causes, theme names, the work item and the raw failure log; a retro that matches only in its log shows once. Filters: sprint or no sprint, category, theme, level (stories and bugs, or features), author (conductor, sub-agent, person), decision and Recurring themes only.
- **Insights:** a range select (last 6 or 3 sprints, all, last 6 or 12 weeks) and **Merge themes…**. Recurring themes is a table per theme with mentions per sprint, total, status, its action items and the last change's verdict, plus **What keeps working** (Went well themes). Action items lists key, theme, sprint raised, state, sprint planned (or **Pull into Sprint N**), points, owner and impact. Changes & impact has a card per closed action item: verdict, a bar chart of mentions per sprint with the before and after averages and a line where it closed, and the % change; a fix with No effect names the latest mention and its follow-up.

## Screenshots

```sh
design/screenshots.sh            # every screen, light and dark
design/screenshots.sh planning   # just one (variants such as taskboard-people work too)
```

This needs headless Chrome or Chromium. Set `CHROME=/path/to/chrome` if it isn't on `PATH`. If symbols such as ⓘ come out as boxes, the host has no symbol font: point `FONTCONFIG_FILE` at a config that adds one (Segoe UI Symbol or Noto Sans Symbols 2). The script loads each screen with `?shot&theme=<light|dark>` at 1440×900, 2× scale.
