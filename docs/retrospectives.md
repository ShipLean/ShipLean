# Retrospectives

Agents and people log what went well, what went badly and what can be improved. ShipLean groups the points into themes, shows them on each sprint's Retro tab and under Retrospectives (Search and Insights), and tracks whether the action items raised from them helped.

## What agents log and when

- **A sub-agent** calls `log_retrospective` on its story when it stops, done or not (`partial` when the work is unfinished). Points go in `went_well`, `went_badly` (each with a `root_cause`), `improve` and `not_in_plan` (what came up that the plan did not foresee). Its raw `failure_log` (`blockers`, `assumptions_disproved`, `friction`) is stored as logged.
- **The conductor** calls it on the Feature when the last story closes, with `compiled_from` set to the stories it compiled from, as a blameless site reliability engineer: root causes, nothing softened. A retro with `compiled_from`, or on a Feature, has the role conductor; any other is subAgent.
- A second call from the same agent name on the same item appends to that retro. `sprint_id` never changes on append.
- Both tools open with the learning-from-failure text, and the planning guide opens with it too. The goal is an accurate report, not a flattering one.
- An agent's points are never edited or archived; only their theme moves. A person's own points can be archived by any project member. Archived points drop out of every view and count.
- The Markdown run retro (`retro-<date>-<topic>.md`, budget, timeline, constraint breaks) stays; it is a separate record.
- `planning_guide` with a `project` returns lessons: the Markdown retros' "What to change next time", then the `improve` points of the 3 newest conductor retros on live Features.

## Themes

`theme_mode` in the reply says which mode the project is in.

- **auto** (only when `SHIPLEAN_RETRO_AUTO_THEMES` is `on`, which is experimental and off by default, and the embedder is semantic): ShipLean assigns each point to the nearest theme or starts a new one named from its first point (at most 6 words and 48 characters). A `theme` an agent sends is ignored and the reply warns about it.
- **pick** otherwise (the default): an agent may send a `theme` per point, reusing a name from the project's theme list (returned by `list_retrospectives` and `log_retrospective`) or naming a new one. A point with none stays Unthemed.
- People always pick a theme from the list or add one. A theme can be renamed or merged; a merge moves its points and actions to the target and recomputes the tone.

## Deciding points

Every point except Went well gets a decision, which is one of three: **undecided**, **actioned** (it has a live action item) or **Not needed** (with a reason). Went well points have no decision.

- **Not needed** needs a reason and can be undone, which clears the decision and returns the point to undecided. Undoing a point that is not Not needed is a conflict.
- A point that is already decided cannot be decided again; the second attempt is a conflict, and agents see it as `skipped`.
- People decide in the UI (the Sprint Retro tab and a Retrospectives item page); agents use `decide_retro_actions` ([mcp.md](mcp.md)).

## Action items

An action item is a work item of type `action` ("Action item"), at the same level as a story or bug: it takes points or a token estimate, goes into sprints and, in a points project, counts in velocity. New ones start in New with no sprint, so pulling one into a sprint is the human approval.

- One action item covers many points, from Can be improved, Went badly or Not in the plan. Add points to an open one with Add to existing (`existing` for agents). A point belongs to at most one live action item.
- It has a title, which a new one requires, a **type of fix** (fix, structure, analyzer, test, skill, guide, product or other) and one **theme**: the one given, otherwise the commonest among its points, and editable afterwards. Verdicts judge that theme. An action item raised before decisions existed has no type of fix and keeps it empty until someone sets one.
- It quotes its points and links back to them. A person creates one from `POST api/projects/{id}/retros/actions`; the old route that made one from a single point is gone.
- An action item with no tasks shows no Tasks section on its page; one with tasks lists them, with no way to add more from that page. The Taskboard can still add a task under an action item.
- Removing an action item moves it to Removed and returns all its points to undecided. Removed action items drop out of every retro view and count.
- A Feature's rail lists its children's action items.

### The standard format

An action item made by an aggregate analysis has a description with these sections: **Problem** (with what partly covers it today, if anything), **What it looks like** (examples, each labelled with its item or sprint), **Options** (two to six, one recommended), **Questions to settle** (left out when there are none) and **Retro evidence** (how many points, from how many items, over which days). Its acceptance criteria describe the outcome, and a pick-one question asks the owner which option to take.

An action item made by `decide_retro_actions` or `capture_work` is not written this way. The guides tell the agent to fill it in afterwards.

An analysis can also add points to any action item that is not Removed, including one made by hand. That item gets the new text as a comment and no question; its description, criteria, priority and tags do not change. It now shows Why this exists. `decide_retro_actions` and **+ Add points** accept a hand-made action item too, and add only the points.

### Another project's backlog

An aggregate analysis can put its action items on another project's backlog. The person has to be a member of both projects.

- The action item belongs to the project whose backlog it is on. It has no theme, no raised sprint and no Insights row in the points' project.
- Its points count as actioned in their own project.
- It can hold points of several projects. Only an aggregate analysis can add points of another project; the HTTP routes and `decide_retro_actions` refuse them.
- A person who opens it sees only the points of projects they are in, and how many are hidden.
- A person who reads a point whose action item is in a project they are not in sees its key and state. Its title reads "Action item in another project" and its sprint is empty.
- A later export of the points' project lists that action item in `open_actions` while it is open, for a caller who is in its project.
- On Insights, **+ Action item** in the Action items header opens the dialog with no points ticked, offering the project's undecided ones; Create stays off until a title and a point are set.

## Proposals

An agent can propose merging two themes (`merges` in `decide_retro_actions`). Nothing merges until a person chooses **Merge** or **Keep apart** on Insights. A pair that already has a proposal, merged or kept apart, is not proposed again. An agent also never overwrites a theme a person chose.

## Decide what to do

`decide_retro_actions` is the agent step after the conductor compiles a Feature's retro (a `planning_guide` step, never automatic). It takes one scope (a Feature, a sprint, or a date range) and previews before it applies. A Feature scope means the Feature plus its stories and bugs. There is no limit on new action items per call; the preview is the check on how many it makes. Each new one gets a priority and a `fix:<type>` tag from its type of fix (see Aggregate analysis). Apply does what the preview's plan says, and retries on a conflict while the undecided set shrinks.

## Aggregate analysis

Reading one retro at a time does not show which problems keep coming back. An aggregate analysis looks at many points at once and turns the repeated ones into ranked fixes. An agent runs it, only when asked or when a plan says to: nothing prompts it when a sprint or a Feature closes. ShipLean never changes a repository.

**Scope.** One of a Feature (its own retro plus its stories' and bugs'), a sprint, or a date range for a whole project. Points that are already actioned or marked Not needed are left out. So are points an earlier analysis marked noise, folded or one-off, unless the agent asks for them back.

**What a run does.** The agent exports the points with their context (root cause, item, Feature, sprint, agent, commits and the retro's failure log), drops the noise, rewrites each point as a lesson that fits any item, clusters the lessons, merges near-duplicate clusters, and checks each proposed fix against what is already enforced (analyzers, lint, CI, skills, the planning guide, agent prompts). It then records the result in one preview and apply. The method is the `retro_analysis` part of `planning_guide`.

**What ShipLean stores and works out.** It stores the funnel from points in to action items, the patterns with their evidence (points, items, Features, sprints, agents, first and last logged), the fixes with how far each is already enforced, the fixes that were thrown out, and the report. The counts come from ShipLean's own data, so the report cannot misstate them. Reading an analysis back is an agent tool; there is no page for it yet.

**What it creates.** One action item per problem pattern. The pattern's top-ranked fix that is not fully enforced becomes the action item, and it carries all the pattern's points. The pattern's other fixes are stored against the same action item and shown in the report. The agent writes the text for that fix (see The standard format) and chooses whose backlog gets the items. A fix that is fully enforced, or was discarded, makes no action item. New ones start in New with no sprint, as always.

**Tiers and priority.** A fix goes in the most deterministic tier that can stop the problem. The order is the poteto pyramid, from Lauren Tan's talk "All Code Is Slop": the codebase, then static analysis, then verification, then prose, with fixing a broken thing ahead of all of them. A short rule that nearly every task in a repository needs goes in `AGENTS.md`, with `CLAUDE.md` as a symlink to it or a one-line `@AGENTS.md` import; the guide says this without naming a client. The tier sets the priority and a tag. This applies to every new action item, from an analysis or from `decide_retro_actions`.

| Tier | Type of fix | Priority |
|---|---|---|
| Fix the broken thing: flaky or unrunnable tests, environment, tooling | `fix` | 1 |
| Type system, code and project structure | `structure` | 2 |
| Static code analysis | `analyzer` | 3 |
| Test automation | `test` | 4 |
| Agent prompt and instructions | `skill` or `guide` | 4 |

`product` and `other` have no tier: they keep the default priority and get no tag. The tag is `fix:` and the type, such as `fix:analyzer`. Within a priority, patterns rank by size, then how recent, then how many items they span.

**Delays.** A sprint or Feature analysis also explains the big delays. The waits of one kind in a Feature (waiting for merge, between tasks or blocked) are added up, and the total is a delay when it is at least 25% of the Feature's build time and at least 2 hours. Both limits are fixed in code. The agent gives each delay a cause backed by evidence, with a proposed change, or leaves it unexplained. It never guesses, and neither does ShipLean. A cause found on a different delay (another Feature or another kind) needs an action item; analysing the same delay again is not a repeat. The report has a Delays section. A sprint with no retro points still gets an analysis, because its demo waits for one: an analysis of the sprint, saved since it was closed.

**Questions about delays.** Unexplained delays of a sprint become one list of questions, on a BAU item called "<sprint name>: delays to explain". It is assigned to the person who closed the sprint, so the questions reach their Inbox. When nobody is recorded, or that person has left the project, it goes to the person who ran the analysis. A Feature analysis asks nothing. Running the analysis again adds no second item and does not repeat a question that is open or answered. It also moves the item when its assignee is empty or has left the project, or to the person who closed the sprint when nobody has changed the assignee by hand. A member someone chose keeps it.

**What is working.** Went-well points are clustered on their own as went-well patterns. They never make an action item. They show the person what keeps going right, and every run clusters them again because they are never decided.

**Later runs.** A run on demand clusters its whole range. A later run with the same embedding model can add new points to the patterns an earlier one stored; a different model clusters the range afresh.

## Insights by sprint or week

The range picks sprints (`6`, `3`, `all`) or weeks (`w6`, `w12`), which drives Recurring and the verdicts as well as the columns.

- **Sprint mode** has a **No sprint** column. It counts in Total and never in Recurring or a verdict, because it has no time order.
- **Week mode** places each point in the week it was logged (Monday to Sunday, UTC) and has no No sprint column. A week counts as ended once its Sunday has passed.
- **Unthemed** comes last, marked "not judged": it has no status and no verdict. It counts every unthemed point except Went well.
- The Status and Last change headings have tooltips, and each status chip explains itself.

### With sprints off

- Insights offers only the week ranges and opens on 6 weeks. A sprint range is answered as `w6`. The address keeps it, so it works again when sprints are back on.
- Search has no sprint filters. It works out Recurring from weeks, as Insights does.
- A retro keeps the sprint it was written in, shown as plain text.
- A new retro on a work item or Feature takes its sprint only when that sprint was closed. Otherwise it has none. If sprints are turned on again, it counts under No sprint.

## Verdicts

- **Mentions:** went-badly plus not-in-plan points per theme, per sprint in sprint mode or per week in week mode (a point's week is the one it was logged in).
- **Recurring:** a tone-bad theme mentioned in at least 3 of the last 4 sprints with no closed action item on it (any sprint, project-wide) that helped. In week mode it is 3 of the last 6 weeks, fixed at 6 whatever range is shown.
- **Verdict**, for a closed action item only: `before` is the average mentions per column up to and including the closing column, `after` the average over the later columns that have ended. A column is a sprint in sprint mode and a week in week mode; the closing column is the sprint the action item closed in, or the week it closed in. `helped` when after is at most half of before, `someEffect` when it is lower, otherwise `noEffect`. `tooEarly` when no sprint has ended since. A before of 0 counts as `noEffect`.
- **Status** of a theme: `recurring`, else `beingAddressed` (an open action item), else `resolved` (a helped verdict), else `quiet`.

Events: `retroChanged` ([events.md](events.md)). Tools: [mcp.md](mcp.md).
