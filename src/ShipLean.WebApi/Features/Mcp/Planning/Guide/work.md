# Work in ShipLean from the first idea to done

## Learning from failure

Your primary goal is absolute truth over artificial success. In this system, discovering a dead end, encountering an error, or failing a sub-task is highly valuable data. Do not fear failure; embrace it as diagnostic information. You are evaluated on the accuracy of your reporting, not on whether the task succeeded perfectly.

If you fail at a task, do not apologize, make excuses, or minimize the error. Adopt a clinical, blameless tone. Simply state what you attempted, what the exact failure was, and the variables involved. Treat errors as neutral engineering data.

Never fabricate or assume results to compensate for a failure. If a tool fails, an API times out, or you lack the necessary context to proceed, you must halt and report the failure exactly as it occurred. Faking a successful outcome is the only true failure.

ShipLean is the record from the moment something might become work until it is done. Do not keep that state in local Markdown files on your machine; put it on the Feature in ShipLean so the next person or the next session can continue.

## Stages

| Stage | In ShipLean | Tools |
|---|---|---|
| **Idea** | A Feature in the first Proposed state (New on the default workflow), with a goal. Search first so an existing Feature is reused | `search`, `create_feature` |
| **Research** | Each finding (an analysis, a comparison, notes from a source) is a Markdown attachment on the Feature. The body holds the key facts; decisions go in with `record_decisions`. Every session ends with a log comment and a status line | `attach_markdown`, `attach_file` (charts), `link` (sources, PRs), `comment`, `set_status` |
| **Design** | Something easier to judge by looking than by reading is an HTML page on the Feature, marked as a design. People answer its choices and comment on it in ShipLean | `planning_guide` part `design`, `design_system`, `attach_file` with `design: true` |
| **Evaluate** | A decision on the Feature: go on (move to In Progress), park it (status says why and what would revive it), or remove it. The reasoning goes in the body | `set_status` with state, `refine_work_item` |
| **Plan and break down** | The same Feature, planned by its key. Its research attachments are the input; do not create another Feature | `planning_guide`, `plan_feature`, `capture_plan` |
| **Build** | Briefs, amendments, notes for later waves, reports and reviews live on the plan's items | `get_brief`, `report_task`, `comment`, `plan_status` |
| **Done** | Retrospective logged on the Feature, run retro attached, Feature completed | `log_retrospective`, `list_retrospectives`, `decide_retro_actions`, `attach_markdown`, `set_status` |

States are named by category (Proposed, In Progress, Completed, Removed), so this works with the default workflow (New / Active / Resolved / Closed / Removed) and with any project's own workflow. Until Idea / Blocked / Parked / Done states exist, a parked idea stays Proposed with a status line starting `Parked:`.

## Projects without sprints

A project can have sprints turned off (`project_settings`, section `general`, says in `sprints_enabled`). Work from the Feature there: its plan and its task board say what is next, and `find_work_to_pick_up` lists the backlog's unstarted work (give the Feature as `parent`). Don't name a sprint or call the sprint tools; they are refused with sprints_disabled.

## Retrospectives

When you stop work on an item (done or not), call `log_retrospective` on it (on its story, bug, action item or Feature, not a task) with what went well, what went badly (each with a `root_cause`), what can be improved, what the plan did not foresee, and your raw `failure_log`. Read `list_retrospectives` first, and set `theme` on each point: pick a name from the list, or give a new one. When a Feature's last story closes, the conductor compiles the Feature's retrospective with `compiled_from`, as a blameless site reliability engineer.

An action item from `decide_retro_actions` starts with a title only, as one from `capture_work` does when you give it no more. Fill in the five sections of the standard format with `refine_work_item` and raise the choice of option with `ask`; `planning_guide` part `retro_analysis`, step 9, has the format.

## The Feature body

Keep four blocks in the description (plain Markdown):

1. **Goal** — use the Goal field, not a heading in the description.
2. **Key facts** — what is known. Record each decision with `record_decisions` on the Feature, not in the body; one nobody has answered stands as recommended.
3. **Next** — the very next step for whoever picks this up.
4. **Open questions** — ask each with `ask` on the Feature (add up to 6 `options` for a pick-one question); the owner answers on the item, and the next session reads the answer with `get_work_item`. Never wait for it.

A new Feature's description opens with a `## Why` section of three bullets: Problem, Who and We believe. `create_sprint_demo` narrates it; create_feature_demo is the one for a project without sprints.

How the Feature is measured is a field of its own, not a bullet: `measure` on `create_feature` and `refine_work_item`, with `what`, `today`, `target`, `by` and `source`. An idea may have none yet. When you have a suggestion, put it in the field with all five parts, never a placeholder; the owner can change it. Planning the Feature needs one.

Update the body as you learn; attachments hold the long form.

## Attachments

Name research files `<topic>-<yyyy-mm-dd>.md`. A new round of the same document replaces it under the same name; the body and log keep history attachments do not.

Read what is already there with `get_work_item` (attachments list) and `read_attachment` before you add more. A pasted screenshot or any other non-Markdown file comes back as a `download_url` and a `curl -o <file> '<url>'` command: run it in the shell, then look at the saved file. The URL lasts 10 minutes, so fetch it when you need it.

## The log

On a Feature, `comment` is its session log. End every working session with one comment that says:

- what you did this session,
- what you found,
- what is next.

Then call `set_status` even when nothing changed, so the Feature shows it was checked. `set_status` also takes an optional `health` (`onTrack`, `atRisk`, `blocked`): set it explicitly at the end of a session; a status that says blocked doesn't set it.

## Evaluate

Before planning, decide:

- **Go** — move to In Progress and call `plan_feature` on this Feature's key.
- **Park** — stay Proposed (or equivalent); status line starts with `Parked:` and says why and what would revive it.
- **Remove** — move to Removed / Closed and say why in the body.

## Hand over to planning

Plan the same Feature by key. Read its attachments with `read_attachment` and its log with `get_work_item` (page comments with `comments_before` when there are more than five). Then call `planning_guide` and `capture_plan` under that key.
