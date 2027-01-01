# Prompts

ShipLean tells agents how to plan, brief, review and report through built-in Markdown prompts. SHIP-744 makes them visible and lets a project change them. This page says what is built. The design is in [`design/ship-744-prompts.md`](../design/ship-744-prompts.md).

## Where it is

**Ways of working** is a side-menu item under Inspection, at `/p/:key/ways-of-working?prompt=<key>`; the old `/p/:key/settings/prompts` address redirects there. The prompts follow the workflow's stages (Intake, Shape, Plan, Build, Review, Retro, Sprint demo, Feature demo). One prompt is open at a time, full width. Each one shows when it runs, which tool serves it, who reads it, the placeholders ShipLean fills in, the Markdown source and a rendered view.

To find a prompt:

- **Stage strip.** Click a stage to open its first prompt. Each stage shows how many prompts it has and, in purple, how many are custom.
- **Chips.** Under the strip, a stage with two or more prompts has a chip per prompt; click one to open it. A dot marks a custom prompt (purple) or a built-in update (amber). A stage with one prompt shows no chips, only when it happens.
- **Search.** The box at the right of the header finds a prompt by its name, file, text in use or a placeholder. Enter opens the first match.

Moving to another prompt with unsaved edits in the editor asks first.

- Project members read.
- Project admins change. A write from anyone else is refused.
- On a phone the page is readable. Editing is meant for a desktop.
- The purple "N custom" pill in the page header is hidden at 0. It counts prompts that are Custom or Built-in updated, not ones that are Using built-in.

## The 14 prompts

| Stage | Prompt (key) | Served by | Read by |
|---|---|---|---|
| Intake | Issue proposal (`issueProposal`) | the issue intake round | the intake agent |
| Shape | Work from idea to done (`work`) | `planning_guide` part `work` | any agent at the start of a session |
| Shape | Design guide (`design`) | `planning_guide` part `design` | an agent making an HTML design |
| Plan | Planning and breakdown (`guide`) | `planning_guide` (default part) | the conductor |
| Plan | Plan reviewer (`planReviewer`) | `planning_guide` part `plan_reviewer` | a reviewer |
| Build | Lead brief (`lead`) | `get_brief` on a story, or `planning_guide` part `lead` | the lane lead |
| Build | Task brief (`brief`) | `get_brief` on a task, or `planning_guide` part `brief` | the implementer |
| Build | Report (`report`) | added to every task brief, or `planning_guide` part `report` | the implementer |
| Review | Code reviewer (`codeReviewer`) | `planning_guide` part `code_reviewer` | a reviewer |
| Review | Fix round (`fix`) | `planning_guide` part `fix` | the implementer |
| Retro | Run retro (`retro`) | `planning_guide` part `retro` | the conductor |
| Retro | Analyse retros (`retroAnalysis`) | `planning_guide` part `retro_analysis` | the agent running an aggregate retro analysis |
| Sprint demo | Sprint demo video (`sprintDemo`) | `create_sprint_demo` (the caller gets its own sections) and the demo session ShipLean starts (untagged text only) | the demo agent |
| Feature demo | Feature demo video (`featureDemo`) | `create_feature_demo` (the caller gets its own sections) and the demo session ShipLean starts (untagged text only) | the demo agent |

Two things stay built-in, and the page lists them as such: the 14 inserted parts of the sprint and Feature demo prompts (they depend on where the agent runs), and the server instructions (sent when the agent connects, before it picks a project).

## Versions

- Customize starts from the text in use. When a project is on Using built-in with a kept custom version, the button reads "Edit custom version" and starts from that custom text. Each save needs a change note (at most 200 characters) and becomes custom v1, v2 and so on.
- The text may not be empty and may not be over 64 KB (65,536 UTF-8 bytes).
- **Use built-in** stops using the custom version. The project then reads the built-in again.
- **History** lists every version, newest first. **Use vN** puts an earlier one back in use.
- Nothing is deleted. Versions stay forever; Use built-in and Use vN only move the pointer to the one in use.

## Files

A prompt can have files next to its text, such as Markdown notes or a script. The text tells the agent to open one by its name. The agent then reads it at the step that needs it, not at the start. The built-in Sprint demo video and Feature demo video prompts have the same five ([sprint-demos.md](sprint-demos.md#what-is-in-which-file)). The other built-ins have none.

Project admins edit the files under the prompt's text in Ways of working, one at a time: **+ Add file**, rename, edit and Remove. Members read them. One save covers the text and the files, so **Use vN** and **Use built-in** bring back that version's files too.

A prompt with no files is served exactly as its text.

### Writing the text

The agent gets the text, then a `## Files` section that ShipLean adds. So the text only has to say when to read which file.

- Name the file at the step that needs it, by its exact name: "Before you record, read `recording-clips.md`."
- Write "read", not the name of a tool. Some agents open the file with `prompt_file`, others get its text inside the prompt, and "read" is true for both.
- For a script, say what to do with it: "Save the text of `stage.py` as a file."
- Keep in the main text what every run needs, such as the final checks. An agent that never opens a file never sees its rules.

`## Files` takes one of two forms:

- **A list.** Each file's name and size, and the project, prompt, version (and item) to pass to `prompt_file` ([mcp.md](mcp.md#planning)). It tells the agent to stop if the tool is missing or fails. The version is the one served, so a save made while the agent works does not change its files.
- **The text.** Each file under its name, in a code fence. This is for agents that have no `prompt_file` tool.

| Who is served | `## Files` holds |
|---|---|
| `planning_guide`, `get_brief`, `create_sprint_demo`, `create_feature_demo` | the list |
| A demo session ShipLean starts | the text, until `SHIPLEAN_DEMO_PROMPT_FILE_TOOL` is `true` ([configuration.md](configuration.md)), then the list |
| The issue intake round and design review sessions | the text |

Demo, design and issue sessions that get the text get all of every file in their prompt. Very large files (about 490 KB together) can make such a session too big for agent-relay to accept.

### Limits

- At most 20 files on a prompt, each at most 64 KB (65,536 UTF-8 bytes).
- A name is at most 80 characters. It starts with a letter or a number, uses letters, numbers, `.`, `-` and `_`, and has an extension, such as `stage.py`.
- Names are unique in a prompt, ignoring case.
- A file may not be empty or hold a NUL character.

### What a file can't do

- **Blanks are not filled.** ShipLean fills `{{name}}` placeholders in the main text only. The editor warns about one in a file. Keep it in the main text.
- **Agent sections** work in `.md` files only, with the same rules as in the text. In any other file a tag is part of the file.
- **Copy Markdown** on a prompt's page copies the main text only, not its files.

## Over MCP

An agent working for a project can read the prompts and, for an admin, change them. The tools are `prompts`, `save_prompt`, `use_prompt_version` and `keep_prompt`, and `prompt_file` opens a file of a prompt the agent was given. The full arguments are in [mcp.md](mcp.md).

- **Who.** Any project member can read with `prompts`. Only a project admin can call `save_prompt`, `use_prompt_version` or `keep_prompt`. Anyone else is refused before anything is read or written.
- **Read first.** `prompts` lists every prompt, or returns one prompt with its versions, the text of the version in use (or of the version asked for) and the names and sizes of its files. Pass `file` to read one of them. It shows which version is in use.
- **`based_on`.** A save names the version the agent read as in use: a number, or `built-in`. The agent sends a change note and only what changes: the full new text, the full text of each file to add or replace, and the names of files to remove. It never sends a diff. Every file it does not name is kept.
- **Preview, then apply.** The first call writes nothing. It returns the next version number, a patch against the text in use and one for each changed file, the size and any warnings, with a plan. The second call repeats the same arguments and adds the plan, and then it saves. The apply call must resend the same `prompt`, `text`, `files`, `remove_files`, `note`, `based_on` and `took_in_built_in` as the preview. If any of them changed, the save is refused and the agent previews again. A change only in line endings (CRLF or LF) does not count as a change, because the save normalises line endings the same way.
- **Same checks as the browser.** The note is optional (an empty note is stored as empty) and at most 200 characters. The text may not be empty or over 64 KB, a broken agent section is an error, and files have the [limits above](#limits).
- **Warnings.** A missing placeholder, an unknown placeholder, a placeholder in a file, a tag that is close to a known one (such as `<cludecode>`) and a waiting built-in update the save does not say it took in (`updateWaiting`) are warnings. They say so, and the version still saves, as it does in the editor.
- **Stale refusal.** If the version in use is no longer the one in `based_on`, the save is refused with the version now in use. The agent reads the prompt again and saves again. The check runs at the preview and again under the lock when the save is applied, so a save that races another is refused too.
- **Use a version.** `use_prompt_version` puts a saved version, or the built-in, in use. Nothing is deleted.
- **History.** A save from an agent is a version like any other, with source MCP and the agent's name. History shows both.
- **Built-in updated.** `prompts` returns the waiting change as `update`: the built-in's patch, and the version in use with it merged in. An admin's agent then answers it in one of two ways. It saves the merged text and files with `save_prompt` and `took_in_built_in`, which is the editor's tick box; a save without it leaves the prompt flagged, and the preview says so. Or it keeps the project's own text with `keep_prompt`, which is **Keep mine as it is**. Both name the built-in the agent read, so a newer one is never dismissed unread. See [Built-in updates](#built-in-updates).
- **Stays in the browser.** The **Apply** button: an agent saves the merged text itself. An agent cannot delete a version either.

## Agent-specific sections

A line of text on its own, `<claude-code>`, `<codex-cli>` or `<cursor>`, opens a section. The matching closing tag on its own line ends it. Only that agent gets the lines between. Any other agent gets the untagged text.

- Tags sit on their own line and do not nest.
- Tags inside a code fence are text, not tags. An unclosed fence is not a fence.
- An unknown tag is kept as typed. When it is close to a known tag (within 3 edits, such as `<cludecode>`), the editor warns and offers "Did you mean `<claude-code>`". Any other unknown tag (such as `<summary>`) is plain text and passes silently.
- An unclosed, nested or stray closing tag is an error. It blocks Save.
- A stored text that has such an error (a migrated Issue proposal, say) fails closed: every agent gets only the untagged text, and a region that was opened ends only at its own close tag, so nothing inside it reaches another agent. Ways of working flags the error until an admin fixes it.

The pinned cases are in `src/ShipLean.TestSupport/DtoFixtures/prompts/prompt-sections.json`. The server (`AgentSections`) and the editor follow them.

### How the agent is recognised

ShipLean copies what DropMCP does. It reads these signals in order and takes the first one present:

1. The `clientInfo.name` the MCP client sent when it connected. The MCP transport is stateless, so ShipLean keeps it on the OAuth authorization (one per user and client): `oauth_authorization.mcp_client_name`.
2. The `originator` header.
3. The product in the `User-Agent` header (the part before the `/`).
4. The OAuth client name.

The value is made lowercase, other characters become `-`, and it is matched by substring: OpenAI's coding CLI (`codex-cli`), `cursor`, then `claude` with `code` (`claude-code`). Anything else is `other`.

The match is self-reported. It picks sections and labels. It is never used for access. Background sessions that ShipLean starts itself (the issue proposal round, and every demo session ShipLean starts) have no OAuth client, so they get the untagged text only.

## Placeholders

Four prompts carry placeholders that ShipLean fills when it serves them:

- Task brief: `{{common_brief}}`, `{{task_key}}`, `{{task_title}}`, `{{task_brief}}`, `{{shared_branch}}`, `{{report_template}}`.
- Lead brief: `{{feature_key}}`, `{{story_key}}`, `{{wave}}`, `{{lane}}`, `{{tasks}}`, `{{contracts}}`, `{{shared_branch}}`.
- The Sprint demo and Feature demo prompts have their own `{{name}}` tokens and the seven inserted parts (intro, tools, models, level, ffmpeg, return, start).

The editor checks them. If a placeholder is missing, it warns and offers **Put back**. The version still saves: the admin may mean to drop it.

## Built-in updates

Every version records the hash of the built-in (its text and files) it started from (`prompt_built_in`, filled at startup by `PromptBuiltInSnapshotter`). When ShipLean ships a new built-in, the custom version stays in use and the prompt shows **Built-in updated**. The admin sees only what changed in the built-in, as a patch, and chooses:

- **Apply** saves a new version with the change merged in (source `builtInUpdate`). It is offered only when the change applies cleanly.
- **Apply and edit** opens the merged text in the editor. When the merge has conflicts, this is the only way to take the change.
- **Keep mine** (the button reads "Keep mine as it is") declines the change. `POST …/update/keep` records the hash, so the flag clears until the next built-in change. Later saves and **Use vN** don't bring it back.

An update is **waiting** while the version in use did not start from the current built-in and nobody has kept the project's own text against it. Saving the prompt does not by itself deal with it:

- **Ticked** ("I have taken in the ShipLean update"): the new version starts from the new built-in, as Apply does. The text may be unchanged, for a change that was already merged by hand.
- **Unticked:** the new version keeps the old starting point, so the update stays waiting. This also holds after **Edit custom version**: the save keeps the starting point of the version the text came from.

**Use vN** on a version that never took the update brings it back, unless that update was kept.

A save names the ticked built-in as `tookInBuiltIn` (`built-in@<hash>`), and the version the text came from, while the built-in is in use, as `fromVersion`. A `tookInBuiltIn` of another form is a validation error, one that is no longer current is a conflict, and an unknown `fromVersion` is not found. `update/keep` checks a built-in it is given the same way.

The page says **Applies cleanly** when the merge needs no help. Otherwise the merged text carries conflict markers (`<<<<<<< yours`, `=======`, `>>>>>>> built-in`) to resolve in the editor.

Files are merged one by one, matched by name ignoring case. A file only one side changed takes that change. The page shows each file the built-in changed, and marks it **Applies cleanly** or **Needs you**:

| Needs you because | In the editor |
|---|---|
| You and the built-in both changed the file | resolve the conflict markers |
| You removed it and the built-in changed it | it is put back: choose Keep or Remove |
| The built-in removed it and you changed it | yours is kept: choose Keep or Remove |

**Apply** is offered only when the text and every file apply cleanly and the merged result can be saved. When it can't (more than 20 files, say), the page says why.

A version saved before the built-in had files has none. Applying the update adds them.

## Issue proposal

The Proposal instructions box under Integrations moved here. Existing text was migrated as custom v1 (source `migrated`). The built-in is the one line intake served before when a project had no text of its own. See [github-issues.md](github-issues.md).

## What the agent gets

**What the agent gets** shows the layers in order, and the exact text for each agent id (`claude-code`, `codex-cli`, `cursor`, `other`), with placeholders unfilled:

1. Server instructions.
2. The prompt in use, untagged text.
3. The agent's own sections. There is no such layer for `other`.
4. Files, when the prompt has any: the `## Files` list. For Issue proposal and Design guide, whose agents have no tools, the files' text.
5. Ways of working (SHIP-568). Planned, not built. Shown only for Work, Planning and breakdown, Task brief and Lead brief.
6. Client notes (SHIP-246). Planned, not built.

## Runs

Each time ShipLean serves a prompt, it writes a `prompt_serving` row: project, prompt, version (null for the built-in), the built-in hash, agent, the client name and which signal gave it, the item key, the person and the time. Each `prompt_file` call that names a project writes one too, with the file's name. Inspection shows, on a run's header, the prompts served to the run's items to the same agent as the run, from 5 minutes before the run started to its end (newest 20). It is not a link from one session to one serving, so two runs of the same item by the same agent at the same time share a list. Opened files are listed too, such as `sprint-demo-prompt.md custom v4 › stage.py`: one line a file, the newest 40. Files put inside a prompt are not opened, so they have no line.

## For developers

- `IBuiltInPrompts` (`ShipLean.Contracts.Prompts`, class `BuiltInPrompts` in `src/ShipLean.WebApi/Features/Prompts`) is the only reader of the built-in prompts and their files (`Files(key)`). A guard test (`BuiltInPromptReadsTests`) enforces it.
- Everything that gives an agent a prompt goes through `IPromptResolver`. Five places serve one, and each serves the files too: it calls `ResolvedPrompt.WithFiles` after it has filled the blanks, so nothing in a file is filled in. `PromptRequest.InlineFiles` picks the text over the list.

  | Place | Serves | Files |
  |---|---|---|
  | `GuideTools` | `planning_guide` | list |
  | `BriefTools` | `get_brief` | list |
  | `RoundJobWorker` | the intake round | text |
  | `DesignBatchCommands` | a design review session | text |
  | `DemoRunStarter` | the sprint demo | list for `create_sprint_demo`; text for a session ShipLean starts while the setting is off |
  | `FeatureDemoRunStarter` | the Feature demo | list for `create_feature_demo`; text for a session ShipLean starts while the setting is off |

- `PromptFilesBlock` writes the `## Files` section. `prompt_file` is `PromptFileTools`, which reads through `IPromptFileReads`.
- `IConnectedAgent` (`RequestConnectedAgent`) is the one place that names the agent. Resolution off a request takes the person from `PromptRequest.UserId`.
- Routes (`ProjectPromptsController`, `api/projects/{id}/prompts`): `GET` (page), `GET mark` (`{ count }`: the prompts waiting on a built-in change; 0 unless the caller is an admin), `GET {prompt}/history`, `GET {prompt}/assembled?agent=`, `POST {prompt}/versions`, `POST {prompt}/use-built-in`, `POST {prompt}/versions/{number}/use`, `POST {prompt}/update/keep`. Reading routes need a member, writing routes an admin. The page's usage posts are `POST api/projects/{id}/usage/prompts-opened`, `…/prompts-search-picked` and `…/prompt-customize-opened` in `ProjectUsageController`.
- Tables (`db/migrations/202611211200_prompts_versions.sql`): `prompt_built_in`, `prompt_version`, `project_prompt`, `prompt_serving`. `202612310900_prompts_files.sql` adds `files` to the first two and `file` to `prompt_serving`.
- Analytics: `prompts.opened`, `prompt.file_opened`, `prompt.customize_opened`, `prompt.saved`, `prompt.update_applied`, `prompt.update_kept`, `prompt.built_in_used`, `prompt.version_restored`. How to read them each week is in [analytics.md](analytics.md#prompts-weekly).
