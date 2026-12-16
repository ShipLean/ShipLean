# The `/mcp` endpoint

How an AI agent (Claude Code, Cursor, Claude Desktop) talks to ShipLean. This is the door the tools sit behind. Code: `src/ShipLean.WebApi/Features/Mcp/{Transport,Scopes,Errors}`. Connecting an agent, consent, revoking and the token rules are in [`agents.md`](agents.md).

## Connecting

```sh
claude mcp add --transport http shiplean <base_url>/mcp
```

The agent calls `/mcp`, gets a 401 with a `resource_metadata` link, and the person is bounced to ShipLean's consent page in the browser (the OAuth flow served by the agents feature). The agent keeps the token it is given. `<base_url>` is `instance_settings.base_url`. Changing it changes the token audience, so every agent has to reconnect.

## Who gets in

A valid agent **bearer token** (`Authorization: Bearer ...`). The cookie is never consulted on `/mcp`, and a bearer is never accepted on `/api/*` or `/hubs`: the `agent` authorization policy names its own scheme, and everything else keeps the cookie scheme.

On every request that carries a bearer, the token goes through `IAgentTokens.ValidateAsync(bearer, resource)`, with `resource` = `<base_url>/mcp` (or the request's own origin when `base_url` is blank), both canonicalised by `AgentUrls` (lowercase host, default port dropped, path dropped) so a token issued for `https://ShipLean.Example:443` is valid at `https://shiplean.example`. There is no cache: a revoked token, a disabled user, a changed security stamp or a different audience is a 401 on the next call. The bearer is never logged. A bearer that does not validate is `invalid_token`, unless the request carries a usable gateway email header (below), which is checked first.

A valid token becomes a principal for the token's user: `ClaimTypes.NameIdentifier` is the user id exactly as for a cookie user, so `ICurrentUser` and `IProjectAccess` work unchanged. The granted scopes ride as `shiplean:scope` claims. The request's `ICurrentAgent` is the client as consent showed it (`AgentIdentity`); everywhere else it is none. Stores stamp `AgentStamp.Of(agent)` on revisions and comments.

When `SHIPLEAN_MCP_GATEWAY_EMAIL_HEADER` is set and the request carries that header, one non-blank value of it is the caller and any bearer is ignored: a gateway that signs people in with its own identity provider forwards that provider's token, which is not a ShipLean one. ShipLean finds or creates the `app_user` (a new name is the part of the email before `@`; a later call passes no name, so a name the person has changed stays). The principal has read, write and plan, and no agent, so a comment or edit is the person's own. Project membership is unchanged: someone who is not on the project gets `not_found`. A blank header, a header sent more than once, or a value that is not an email is the same as no header: the bearer is checked as usual, and with no bearer it is a 401 with no `invalid_token`. The header value is never logged. Unset, the header is ignored.

The variable does not make the header trustworthy. Set it only when a sidecar, policy proxy or ingress writes the header and removes any copy the client sent, and no client can reach `/mcp` with a header it wrote itself. Startup logs the header name when the variable is set.

## What a refused request gets

All bodies are the usual `ApiError` JSON (`{ "error", "code" }`, plus `"field"` when a request field is at fault), not JSON-RPC.

| Status | When | Headers |
|---|---|---|
| 401 | No bearer and no usable gateway email header, or a bearer that does not validate | `WWW-Authenticate: Bearer realm="shiplean", resource_metadata="<issuer>/.well-known/oauth-protected-resource/mcp", scope="shiplean:read shiplean:write"`, plus `error="invalid_token"` when a bearer was sent |
| 403 `forbidden` | `Origin` is not the server's own | none |
| 403 `forbidden` | The tool's scope is not granted (the step-up) | `WWW-Authenticate: Bearer error="insufficient_scope", scope="<granted + required, sorted>", resource_metadata="..."` |
| 405 | GET, HEAD, PUT, PATCH or DELETE (the transport is stateless: no stream, no session) | `Allow: POST` |
| 400 | Any `POST` body that is not one valid JSON-RPC message, read the way the SDK reads it: a JSON array (the spec dropped batching), malformed JSON, a `tools/call` with no usable `name` | none |
| 413 | Body over the cap: one attachment at the file limit, base64-encoded, plus 64 KB | none |
| 429 `rate_limited` | A limit below | `Retry-After` on the lookup limit |

The 405 comes from `McpMethodsController`, because the SDK maps only `POST` while `Stateless = true`. If `Stateless` is ever set false the SDK maps `GET` and `DELETE /mcp` itself and that route becomes ambiguous: remove the controller then.

A challenge is never a redirect to `/login`. `GET /.well-known/oauth-protected-resource` and `.../mcp` are anonymous (the SDK's `AddMcp` handler): `resource` = `<base_url>/mcp`, `authorization_servers` = `[<base_url>]`, `scopes_supported` = read, write, plan.

## Origin

A request with an `Origin` header is refused (403, before the token is even looked up) unless its scheme, host and port equal `<base_url>`. `Origin: null` is foreign. No `Origin` (a non-browser agent) passes. This stops a web page from driving a signed-in user's agent through DNS rebinding. **It needs `base_url` set.** With a blank `base_url` the server only knows its own name from the `Host` header, which a rebinding page controls, so a browser `Origin` cannot be verified: every request that carries an `Origin` is refused (403). Set the base URL to use browser-based clients. Agents that are not browsers send no `Origin` and are unaffected.

## Scopes

| Scope | Meaning |
|---|---|
| `shiplean:read` | Always granted. Reads, and every preview. |
| `shiplean:write` | Capture and update work. |
| `shiplean:plan` | Sprint planning applied for real. |

Every tool declares `[McpScope(scope)]` on its method or its `[McpServerToolType]` class (the method wins). A tool that previews before it applies also sets `PreviewScope = McpScopes.Read`: a call without a non-null `plan` argument then needs only that. `McpPipeline` (after authentication, before the SDK) buffers the body, parses it with the SDK's own reader and types (`JsonRpcMessage`, then `CallToolRequestParams` with `McpJsonUtilities.DefaultOptions`, so a BOM and property-name case bind exactly as the SDK binds them), finds the tool by name in the registered tools, and answers the 403 step-up **before the tool runs** when the token lacks the scope. A body it cannot read is a 400, never passed through. An unknown tool name passes through and the SDK answers it. A registered tool with no `[McpScope]` fails closed (500, the tool does not run; a guard-rail test fails on it earlier).

The call-tool filter (`ToolScopeFilter`) is the backstop: it re-checks the scope against the tool the SDK actually matched and the arguments the SDK actually bound, and that the gate counted a writing call against the write limit. If the two ever disagree the call is not run and comes back as a `forbidden` `McpError`, logged.

## Limits

- **Failed token lookups: 20 a minute per client network** (`AgentFailureLimiter`, fixed window, in memory; an IPv6 client is counted by its /64). The token is validated first: a valid token always gets in, and only a request whose token is invalid gets 429 once its network is over the limit, so someone behind a shared address cannot lock real agents out. The count is atomic and expired windows are dropped by a timer. It needs the real client address: behind a reverse proxy, list the proxy in `SHIPLEAN_TRUSTED_PROXIES` or every client shares the proxy's address.
- **Writing tool calls: 120 a minute per user** (the `agent` rate-limit policy). A writing call is one whose required scope is not read, so a preview does not count. Reads are not limited.
- **Body: one max attachment, base64-encoded, plus 64 KB** (`McpBodyLimit`). The default file limit is 25 MB, so the body cap is about 33.4 MB. The gate buffers that whole body. Kestrel's default of 30 MB is raised for `/mcp` only, up to the cap.

The client address is the connection's, after forwarded headers (`docs/auth.md`, "Behind a proxy").

## Tool results

Every tool result, errors included, is built by `McpToolResult.Of`. `content` is text blocks in this order: one summary line, then the Markdown the result is about (only `get_brief`, `planning_guide` and `create_sprint_demo`), then the result serialized as JSON. `structuredContent` is the same JSON object. A client that shows the model only `content` still gets the whole result: a preview's `plan` token, item keys, tags, a brief, `plan_status`'s waves. This is the spec's backwards-compatible shape ([Structured Content](https://modelcontextprotocol.io/specification/2025-06-18/server/tools#structured-content)); the cost is that a client showing both copies reads the result twice. A summary line that leads to a second call names what it needs from the JSON, as a preview names its `plan` value. `McpToolRulesTests` fails for any type other than `McpToolResult` that builds tool-result content.

## Tool errors

A tool throws `ApiException` and never catches it. The call-tool filter turns it into a result with `isError: true`, `structuredContent` = `McpError` (`{ "ok": false, "error": { "code", "message", "field", "candidates" } }`, `field` and `candidates` from `ApiException.Field` and `.Candidates`), the message as the summary line and the `McpError` as the JSON block. A wrong argument name or shape answers `validation` with `field` set: when the SDK can't bind the arguments (it throws `ArgumentException` for a missing required one, `JsonException` for a wrong JSON type), `ToolArgumentCheck` compares them with the tool's input schema and names the missing or wrongly typed parameter with the type the schema expects, plus any names the schema doesn't define (``get_brief needs `item` (string). Unknown argument: `url`.``). If the arguments fit the schema, the exception was the tool's own and stays `internal_error`. Any other exception becomes `internal_error` with the fixed message and is logged; the detail never reaches the agent. A missing scope is not a tool error: it is the HTTP 403 above.

## Tool index

Every tool, one line each. The scope is the one the call needs ([Scopes](#scopes)); a tool that previews first needs only read for the preview. The tool's own description, which the agent reads, has the arguments.

| Tool | Scope | Does |
|---|---|---|
| `search` | read | Finds work items, sprints and projects by words, type, state, assignee, sprint, tag or parent. |
| `list_projects` | read | Lists the projects you are in, with your role and the running sprint. |
| `get_work_item` | read | One item by key: fields, parents, children, links, attachments, recent comments, commits and open code comments. |
| `whats_changed_since` | read | Edits and comments since you last looked, grouped by item, with a cursor for next time. |
| `create_feature` | write | Creates a Feature when an idea first comes up. |
| `set_status` | write | Writes a Feature's one-line status. |
| `capture_work` | write | Puts up to 100 new epics, features, stories, bugs or tasks in the backlog. |
| `break_down` | write | Splits a story, bug or action item into tasks, a feature into stories, or an epic into features. |
| `refine_work_item` | write | Rewrites an item's title, description or acceptance criteria and sets its points, tags, priority or parent. |
| `update_progress` | write | Moves any item to a state by name, with a note, a link and points. |
| `comment` | write | Adds a comment to an item. |
| `link` | write | Links an item to another item or to an outside page. |
| `report_link_state` | write | Reports the title and state of an address ShipLean cannot read, such as a private merge request. |
| `attach_file` | write | Attaches any file to an item. |
| `attach_markdown` | write | Attaches Markdown findings, plans or retros to an item. |
| `read_attachment` | read | Reads a Markdown attachment by name. |
| `create_payload_upload` | write | Gives a one-time upload URL for another tool's large arguments. |
| `planning_guide` | read | How work moves from idea to done, and how to break a Feature down for several agents. |
| `capture_plan` | write | Puts a plan in the backlog: a Feature, its stories by wave and their tasks. |
| `get_brief` | read | The brief for one item of a captured plan. |
| `plan_status` | read | How a captured plan is going, by wave. |
| `report_task` | write | Hands in a task's report, with its commits and answers to code comments. |
| `log_review` | write | Logs one review of a task: verdict, who and when. |
| `add_commits` | write | Puts commits on a Task or Bug for review ([task-changes.md](task-changes.md)). |
| `find_work_to_pick_up` | read | Lists work nobody has taken in a sprint, top first. |
| `pick_up` | write | Assigns an item to the person and starts it. |
| `hand_back` | write | Unassigns an item and returns it to its first not-started state, with a note. |
| `review_backlog` | read | Flags what is unestimated, has no acceptance criteria or has no parent at the top of a backlog level. |
| `move_to_sprint` | plan | Moves up to 25 items into a sprint or back to the backlog (previews first). |
| `reorder` | plan | Moves an item above or below another in the backlog. |
| `plan_sprint` | plan | Fills a sprint from the top of the backlog. |
| `create_sprint` | plan | Creates the next sprint. |
| `end_sprint` | plan | Closes a sprint, like the Close sprint button. |
| `sprint_status` | read | The stand-up picture: goal, days left, points against capacity, burndown. |
| `sprint_review` | read | What the review and the retro need: points done against committed, carry-over, scope added. |
| `feature_progress` | read | How a Feature or Epic is going: open and closed children, points done. |
| `feature_timeline` | read | How a Feature was delivered, drawn from state history. |
| `create_sprint_demo` | write | Makes a narrated demo video of a sprint ([sprint-demos.md](sprint-demos.md)). |
| `log_retrospective` | write | Logs what happened on an item ([retrospectives.md](retrospectives.md)). |
| `list_retrospectives` | read | Reads the retrospectives others logged. |
| `decide_retro_actions` | plan | Turns undecided retro points into action items (previews first). |
| `decide_theme_merges` | plan | Lists proposed retro theme merges and accepts or rejects them. |
| `export_retro_points` | read | Pages the retro points of a Feature, a sprint or a date range for analysis. |
| `record_retro_analysis` | plan | Saves an aggregate analysis and makes its action items. |
| `get_retro_analysis` | read | Reads a saved analysis. |
| `record_decisions` | write | Records the decisions you made on an item for its owner to confirm. |
| `ask` | write | Asks the item's owner a question. |
| `answer_decision` | write | Confirms, changes or withdraws a decision. |
| `answer_question` | write | Answers a question with a comment. |
| `prompts` | read | Reads the project's prompts ([prompts.md](prompts.md)). |
| `save_prompt` | plan | Saves a new version of a project prompt (previews first). |
| `use_prompt_version` | write | Chooses which prompt version agents get. |
| `inspection_metrics` | read | A project's lead time per task, as on the Inspection page ([inspection-metrics.md](inspection-metrics.md)). |
| `agent_setup` | read | The files that make one agent send telemetry tagged with a work item. |
| `list_runs` | read | Lists the agent runs linked to an item. |
| `get_run` | read | Reads one run, errors first, a page at a time. |
| `get_agent_session` | read | One agent session of an item: how it ended, its activities and deliveries. |
| `backfill_commit_times` | write | Instance admins only; temporary ([runbook](runbooks/backfill-commit-times.md)). |
| `add_meeting` | write | Records a meeting ([meetings.md](meetings.md)). |
| `get_meeting` | read | Reads a meeting, with the transcript only on request. |
| `list_meetings` | read | Lists a project's meetings. |
| `update_meeting` | write | Edits a meeting. |

## Search

`search(words?, project?, type?, state?, assignee?, sprint?, tag?, parent?, include_closed = true, limit?)` (scope read) is the one search tool (#35). Code: `Features/Mcp/Tools/Orient/{SearchTool,SearchResult}.cs`; the ranking is `ISearchRanker` (`docs/search.md`).

- **With `words`** the call goes to `ISearchRanker`: an exact key first, then lexical and semantic matches fused. Titles, descriptions, tags, comments and Markdown attachment text are searched, and sprints and projects can come back too. `project` is optional and **means every project you are in when left out** (it used to default to your most recent project; that changed on purpose, and the tool description says so). `type` and `tag` (one whole tag, ignoring case) work across projects.
- **With `words`, `state`, `assignee` and `sprint` need one project**, given as `project` or implied by `parent`. Without one the answer is `validation` (field `project`) naming the projects you are in. They travel to the ranker as `Criteria`, which the ranker only accepts with exactly one project. Without words these filters keep today's behaviour: no project means your most recent one.
- **A named `state` sets `IncludeClosed`**, because the ranker drops completed-state items otherwise even when the criteria name such a state. Removed items (`state.category = 'removed'`) are never searchable, whatever you ask. `include_closed = false` drops completed items from a words search; it has no effect on a call without words.
- **Without `words`** the call is today's filter search (`OrientReads.SearchAsync`): one project (the named or implied one, else your most recent), newest change first, ILIKE-free. `limit` trims it.
- `limit` defaults to 10 with words and 25 without (today's filter-search size), and is capped at 25 either way (a larger value is clamped, not refused). `more` says there were others.
- **The result** is `{ project?, open_url, semantic, matches[], more }`. `project` is set when one project was searched; with no project, the top-level `open_url` is the issuer (the instance root). `semantic` is false when the ranker fell back to words only. Matches are items, then sprints, then projects, each with `kind`, `title`, `project` and `open_url` (item: its page; sprint: its taskboard; project: its stories backlog). An item hit adds `key`, `type`, `state`, `parent` (the nearest ancestor), `assignee`, `sprint`, `points`, `tags`, `matched_in` (`title`, `tags`, `body`, `comment` or `attachment`), `snippet` (plain text; the comment or file text for those hits) and `attachment` (the file name when an attachment matched). A sprint hit has `title` = `name: goal`, `goal` and `dates` (`yyyy-MM-dd to yyyy-MM-dd`). Filter-only hits have no `matched_in` or `snippet`.
- Tests: `Mcp/Orient/Search/SearchRoutingTests.cs` runs the tool against a `RecordingSearchRanker`; `OrientItemTests` and `SearchAttachmentTests` run the word searches end to end after `POST /api/admin/search/reindex?full=true`.

## Planning

Tools for running a plan of several agents working in parallel (#43). Code: `src/ShipLean.WebApi/Features/Mcp/{Tools/Planning,Planning}` and `src/ShipLean.Application/Features/Mcp/Planning`. The server instructions tell an agent to use ShipLean from the first idea (`planning_guide` part `work`) and to call `planning_guide` before any breakdown of a feature or epic into stories and tasks, whatever its size, naming the words people use ("break down", "breakdown", "plan this", "split into tasks"). The guide picks the mode (Direct for one story), so a small breakdown is not exempt.

The instructions only reach an agent whose MCP is connected. For one that is not, `AGENTS.md` points at the guide file (`src/ShipLean.WebApi/Features/Mcp/Planning/Guide/guide.md`) and tells the agent to ask for the MCP before creating items, rather than building the tree over `/api`.

Agents on REST, not MCP, follow the same rule: progress, reports, decisions and brief changes for a plan belong in ShipLean (comments, task descriptions, `attach_markdown`, `report_task`), not in files under the person's home directory.

**A plan's shape.** A plan is a Feature, one Story per lane of a wave (one Story for a wave with no lanes), and one Task per agent brief. Wave, lane, model role and context size are tags, not fields (`PlanTags`): `branch:<shared branch>` on the Feature, `wave:<w>` and `lane:<l>` on a story, the story's wave and lane plus `model:<role>` and `ctx:<n>k` on a task, and `orphan` on a task made from a report's "left undone". Waves compare as dotted numbers (`0.2` < `1` < `1.1` < `2`), and stories rank in wave order. The Feature carries the plan's `## Contracts` section in its description, and `common-brief.md` and `PLAN.md` as Markdown attachments. Every read of a plan goes through `IPlanReads`: its stories are the Feature's Story children, and Removed items are left out. A story without a `wave:` tag (one made by hand) is a wave of its own after the tagged waves, in backlog order, so `plan_status`, `get_brief` and `report_task` work on a plan nobody captured. A wave is done when every story in it is Completed or Removed; the startable wave is the first wave not done.

| Tool / prompt | Scope | What it does |
|---|---|---|
| `planning_guide` | read | One part of the guide as Markdown (`part`: `work` for idea-to-done, `guide` the default for planning, or the templates brief, report, plan_reviewer, code_reviewer, fix, lead, retro; and `retro_analysis`, the method for an aggregate retro analysis) and the names of every part. With `project`, `lessons` holds the "What to change next time" section of that project's 3 newest retros, read from the Features' `retro-<yyyy-mm-dd>-<topic>.md` attachments and `Retro · ` comments, followed by the "Can be improved" points of the 3 newest conductor retrospectives logged on live Features (`lessons` entries whose `retro` reads `retrospective <date>`). The built-in guide is embedded in WebApi and versioned with the code, but the text served is the project's version in use ([prompts.md](prompts.md)): the same for `get_brief`, whose `brief`, `report` and `lead` templates are the project's too. Without `project`, `planning_guide` serves the caller's most recent project's version, and the built-in only when the caller has no project. Lines between `<claude-code>`, `<codex-cli>` or `<cursor>` tags go only to that agent, recognised from the MCP `clientInfo.name`, then the `originator` header, the `User-Agent` product and the OAuth client name; self-reported, used for sections and never for access. |
| `read_attachment` | read | A named attachment on a work item. Markdown up to 200 KB returns as text. Anything else (an image, a PDF, Markdown over 200 KB) returns metadata, the UI link and a download URL (`download_url`, `expires_at`, and the `command` `curl -o <file> '<url>'`), so the bytes never pass through the model ([Download URLs](#download-urls)). |
| `capture_work`, `break_down`, `plan_sprint` | write; preview read (`capture_work`, `plan_sprint`) | At most `BulkLimits.MaxRows` (100) items, children or planned rows per call, the same cap as the bulk endpoint; more is `validation` (`plan_sprint` stops at 100 and warns). An apply is all or nothing in one transaction. A full 100-row apply took about 0.5 s on the dev laptop; a preview or answer runs 25 to 95 KB because `content` and `structuredContent` carry the same JSON. `report_task`'s limit of 25 commits and 25 left-undone items is separate. |
| `capture_work`, `refine_work_item` (`found_before_release`) | write | A Bug only: `true` marks it found before the release it belonged to went out, so Inspection does not count it as escaping. Off by default. On any other type the write is `validation`. An agent that files a bug during its own review sets it (the code_reviewer and fix guide parts say so). |
| `capture_plan` | write; preview read | A whole plan in one call: the feature (an existing one by `key`, or a new one from `title`, `goal` and `description`), `shared_branch`, `common_brief`, `plan_markdown` and the stories with their tasks (`title`, `brief`, `model`, `context_k`, `points`). Without `plan` it is a preview: the shape rules run, an error refuses it, warnings ride on it, and nothing is written. Called again with the same arguments plus the `plan` the preview returned, it writes the tree in one transaction (`IWorkItemTreeWriter`) with the claim on the plan, then, on an existing Feature, its goal, description and `branch:` tag, then the attachments. A plan the claim refuses never touches the Feature. The token seals a digest of the arguments, not the tree, so changed arguments are refused (`validation`, field `plan`); each preview applies once (`mcp_capture_plan_apply`), and a retry of the same apply returns the same plan, finishing only what is missing (the Feature patch, files the Feature lacks), so it never overwrites what a person changed since. |
| `get_brief` | read | For a task, its agent's whole prompt: the common brief, the task's brief, the shared branch and the `report` template, from the `brief` template. For any kind, a "## Decisions and questions" section (decisions and questions on the item and its plan parents, withdrawn left out) comes after the comments and before the brief. For a story, the lead's prompt from the `lead` template: its tasks with keys, model roles, context sizes and states, and the Feature's Contracts section. For a feature, the conductor's view: the waves in order with their stories and whether each is done (`waves`), and `startable_wave`. |
| `report_task` | write | A task's report (status `done`, `blocked` or `partial`, and the report template's fields) as a `Report · ` comment; an earlier report on the task is marked superseded. Each commit (`sha`, `subject`, `url`, and optionally `committed_at`, an ISO 8601 time stored once as UTC on the commit's link for lead time; a time already stored is never changed) and the PR become links, saved without reading the address (the cards' refresh reads them later). Each `left_undone` item is one line, since it becomes a title. The state moves by category, since states are per project: done → first Completed, and a done report with no `tests_run` is refused as `validation` on `tests_run` before anything is written; blocked → unassigned and first Proposed, with the reason; partial → first InProgress if it has not started or was Completed, else unchanged. Each `left_undone` item becomes an `orphan` task under the same story. Answers, commits, links and orphans are written first (each safe to send again); the report comment and the state move then commit in one transaction, so the task never moves without its report. At most 25 commits and 25 left-undone items a call. |
| `plan_status` | read | The status table: waves → stories (state, assignee) → tasks with state, category, assignee, model, context size, `started_at` and `finished_at` (from revision history; finished only while Completed), commits (from the task's commit links), `review_rounds` (its `Review · ` comments) and `orphan`. Plus `startable_wave`. |
| `feature_timeline` | read | `key` of a Feature (any other type is `not_found`). The Feature timeline page's view model as JSON (SHIP-1465 D11, D17): key dates, gaps, the execution, the scale in hour offsets, one bar per task with its state periods and review events, edges, the critical path once the Feature is Done, and the tasks never started. Same fields as the page's API in snake_case, with snake_case enum values (`changes_requested`, `execution_started`); times are ISO 8601 UTC and labels are made on the server. Result: `project`, `open_url` (the Feature) and those fields. No findings. Counts as `feature.timeline_viewed`. |
| `inspection_metrics` | read | `project?`, `range?` (`last6` default, `quarter`, `lastQuarter`, `all`), `cut?` (`none` default, `feature`, `who`), `period?` (a sprint id from the result's `periods`). The Inspection page's lead-time view model as JSON (SHIP-1398 K2): headline, one entry per sprint with its mean and a dot per task, quarters, the slowest tasks, the tasks left out for want of a start, and with `period` that sprint's tasks and Features as `period_detail`, escaping bugs as `quality` and `bugs`, and tokens per task from the agent runs as `cost` (null when Inspection's agent runs are off for the instance or the project; `available` false with a `note` when the store cannot total tokens per task; tokens only, never money). A project you are not in, or an unknown key, is `not_found`; a bad `range`, `cut` or `period` is `validation`. Same fields as the page's API in snake_case, with snake_case enum values (`last_commit`); times are ISO 8601 UTC and labels are made on the server. Result: `open_url` (the Inspection page) and those fields; `project` is the view's own `{id, key, name}`. No findings. Counts as `inspection_metrics.tool_read`. |
| `backfill_commit_times` | write; instance admins only (anyone else is `not_found`) | Temporary (item D13): fills `committed_at` on commit links made before times were stored. No `commits`: lists commit links with no time (`sha7`, `url`, `item`), `limit` (default 200, at most 500) and `after` (the previous `next_cursor`) to page. With `commits` (`[{sha, committed_at}]`, 1 to 500): sets the time on every live commit link whose first 7 sha characters match and whose time is null, never overwriting; returns `updated`, `already_set` and `not_found`. Only commit links need it: commits of readable repositories live in `work_item_commit` and take `code_commit.authored_at`. Runbook: `docs/runbooks/backfill-commit-times.md`. |
| `log_review` | write | `item` (a task; any other type is `validation` naming "task"), `verdict` (`approved` or `changes_requested`; anything else is `validation` on `verdict`), `note?` (at most 2000 characters). Appends one `review_event` row (never edited or removed) stamped with the caller and the agent name, and changes nothing else; the review agent logs one per round after its `Review · ` comment. Result: `key`, `verdict`, `at` (ISO 8601 UTC) and `round` (the number of reviews on the task, this one included). Counts as `review.logged`. |
| `prompts` | read | `project?`, `prompt?` (a prompt key such as `guide`; an unknown key is `validation` on `prompt` listing the valid keys), `version?` (a whole number of 1 or more within 32-bit range, as a JSON number or a numeric string, or `built-in`; zero, a negative, a fraction, a number out of range or any other value is `validation` on `version`, and a number that was never saved is `not_found`). Any project member may call it. Without `prompt`: `prompts` (one line per prompt: `key`, `name`, `stage`, `status`, `in_use_version`, `versions`, `placeholders`), `can_edit` and `custom_count`. With `prompt`: `key`, `name`, `file`, `when_runs`, `served_by`, `read_by`, `status`, `in_use_version`, `placeholders`, `inserted_parts`, `text_of` (`v3` or `built-in`), `text`, `can_edit` and `versions` (newest first: `number`, `note`, `by`, `agent`, `at`, `source`, `in_use`). `version` picks which text to return; it defaults to the one in use, which is the built-in when no custom version is. The text is also in the Markdown body. `open_url` is the project's Ways of working page (`?prompt=<key>` when a prompt is named). Counts as `prompts.mcp_read`. |
| `save_prompt` | plan; preview read | Project admins only: a member who is not an admin is `forbidden`, and nothing is read or written first. `project?`, `prompt`, `text` (the full new text, not a diff), `note` (what changed and why, at most 200 characters) and `based_on` (the version the caller read as in use: a whole number of 1 or more within 32-bit range, as a JSON number or a numeric string, or `built-in`; zero, a negative, a fraction, a number out of range or any other value is `validation` on `based_on`). An unknown `prompt` key is `validation` on `prompt`, and the message lists the valid keys. Without `plan` it is a preview and writes nothing. It runs the same checks as a save, in this order: `note` (empty or too long, `validation` on `note`), `text` (empty, over 64 KB, or a broken agent section, `validation` on `text`), then `based_on` (`conflict` when the version in use is no longer the one named: "The version in use changed since you read it..."), then "Nothing changed" (`validation` on `text`). The result is `applied: false`, `key`, `based_on`, `next_version`, `patch` (a unified diff against the text in use, the built-in when none is), `bytes`, `warnings`, `plan` and `expires_in_minutes`. Each warning has `kind` (`placeholderMissing`, `placeholderUnknown` or `unknownTag`), `message`, and the `placeholder`, `tag` or `line` it is about. A warning does not stop a save. Called again with the same arguments plus the `plan`, it saves. The plan seals `prompt`, `text`, `note` and `based_on`: a change to any of them is `validation` on `plan` ("The arguments changed since the preview. Preview again."). Only a change in line endings may pass, since a save normalises them the same way. The save goes through the same path as the web (one row lock, one number sequence), checks `based_on` again under the lock, and records source `mcp` and the agent's name. Result: `applied: true`, `key`, `version`, `status` and `warnings`. Counts as `prompt.mcp_save_called`; an apply also counts as `prompt.saved`, with surface `mcp`. |
| `use_prompt_version` | write | Project admins only (a member who is not an admin is `forbidden`). `project?`, `prompt` and `version` (a whole number of 1 or more within 32-bit range, as a JSON number or a numeric string, or `built-in`; zero, a negative, a fraction, a number out of range or any other value is `validation` on `version`, and a number that was never saved is `not_found`). An unknown `prompt` key is `validation` on `prompt`, and the message lists the valid keys. Moves the pointer to that saved version, or back to the built-in. Nothing is deleted. Result: `key`, `status` and `in_use_version` (null for the built-in). Counts as `prompt.mcp_version_used`; the change also counts as `prompt.version_restored` or `prompt.built_in_used`, with surface `mcp`. |
| `plan_feature` (prompt) | none | One user message that starts planning a feature (`feature`, a key) or a description (`description`). Prompts are not tool calls: they need a valid token, read scope is enough, and the tool-access gate does not apply to them; the tools the message leads to check their own scopes. |
| `research_idea` (prompt) | none | One user message to research an idea (`feature`, a key) or a description (`description`): search or create a Feature, read attachments and the log, attach findings, update the body, then `comment` and `set_status`. |

**Shape rules** (`PlanShapeRules`, checked on every preview, so a plan the apply would refuse never previews):
- a wave with no lane has exactly one story, lane names are unique within a wave, and every story has at least one task;
- `shared_branch` and `common_brief` are required. The branch is put in every brief's git commands, so it is a plain git name: letters, digits, `.`, `_`, `-` and `/`, at most 200 characters, not starting with `-`, `.` or `/`, with no `..` or `//`, and not ending with `/`, `.` or `.lock`;
- titles (feature, story, task) are one line of at most 255 characters; `lane` and `model` are short words (letters, digits, `.`, `_`, `-`; at most 64), since they become tags and land in briefs;
- a plan has at least one story; every task has a `title`, a `brief`, a `model` role and a `context_k` of at least 1, which is a warning over 100 and an error over 150;
- at most 150 items (the Feature when new, the stories and the tasks);
- sizes in UTF-8 bytes: a brief up to 10 KB, the common brief up to 64 KB, `plan_markdown` up to 200 KB, and descriptions within the Markdown render limit. A plan still has to fit in one `/mcp` body.

**Markers** (`PlanMarkers`): comments start `Report · `, `Review · ` or `Retro · `, and links are titled `commit <sha7> <subject>` or `PR <title or url>`. A reviewer records each review round as a `Review · ` comment, and a lead closes its story with `update_progress` once every task has passed review, which is what moves the plan on to the next wave.

## Feature editor tools

The tools the richer Feature editor added. Each slice that adds a tool appends its row.

| Tool | Scope | Does |
|---|---|---|
| `set_status` | write | Writes a Feature's status line (and optionally its state), stamps it verified by the caller via `set_status`, returns status, verified label and revision. |
| `create_feature` | write | Creates a Feature from title and goal, with optional epic, slug (defaults to `Slugs.FromTitle`), status and state. |
| `attach_markdown` | write | Attaches a `.md` file (name, content) to an item, stamped with the agent and `attach_markdown`; the same name replaces the old file. Its text is searchable. |
| `create_sprint_demo` | write | Hands an agent the sprint-demo prompt as Markdown and a one-use upload link. Args `project?`, `sprint?` (`current`, `next` or a name; default the most recently closed sprint that has never had a demo video delivered, else the current one; a named sprint is used whatever its demo state, so a demo can be remade). Result: `project`, `open_url` (the sprint's Demo tab), `sprint`, `demo_item`, `item_url`, `upload_url`, `upload_expires_at`, `max_video_bytes`, `command` (the curl that sends `chapters`, `script` and `video`) and `brand` (`logo_is_default`, `logo_url`, `logo_content_type`, `logo_url_expires_at`, `tokens_are_default`, `logo_fallback_reason`). Fails like `attach_file` when the only host is a cluster service name, and with a conflict when an agent session is already making this demo. It needs no agent connection and no closed sprint. ShipLean never renders the video; the agent does. See [sprint-demos.md](sprint-demos.md). |
| `sprint_status` | read | The stand-up picture for a sprint. Args `project?`, `sprint?` (`current` default, `next` or a name). Result: `project`, `open_url` (the taskboard), `sprint`, `goal`, `start_date`, `end_date`, `days_left`, `time_label`, `committed`, `completed`, `remaining`, `capacity`, `velocity`, `working_days`, `capacity_members`, `trend`, `burndown`, `states`, `blocked`, `unparented_tasks` and `demo_status`: the sprint's demo status as the Demo tab shows it (`none`, `closable`, `requested`, `working`, `ready`, `failed` or `blocked`; `ready` means its video is delivered). Reading it never requests a demo, so check it before `create_sprint_demo`. |
| `attach_file` | write | Attaches any file, stamped with the agent and `attach_file`. **Without `base64` it returns an upload URL** (`upload_url`, `expires_at`, and the `command` `curl -T <file> '<url>'`) and attaches nothing yet; the agent runs the command in its shell and the bytes never pass through the model. With `base64` the file is sent in the call itself. The `/mcp` body cap is the per-file limit in base64 plus 64 KB, so a file the upload form accepts fits that way too. Either way the per-file limit is checked before anything is kept, and the same name replaces the old file. `search` also matches Markdown attachment text and names the file in `attachment` (see Search). |
| `report_link_state` | write | Reports the title and state (open, draft, merged, closed) of an address ShipLean can't read, as of a time. Applies to every link with that exact address in projects you are in; the card shows it as reported by the agent. `not_found` when no link matches. |
| `link` | write | (Feature editor addition) `url` links take optional `title` and `note`, and go through the link-card checks: `link_invalid_url`, `link_duplicate`. A URL link no longer bumps the item's revision. `type` also takes `caused_by`: the item is a Bug and `to` is the Task that introduced it (shown as Caused by on the bug and Caused on the task); any other pair is `validation`. |
| `add_meeting` | write; payload | Records a meeting in a project with Meetings on (`meetings_disabled` otherwise). Args `title`, `started_at` (ISO 8601 with an offset), `project?`, `duration_minutes?` (more than 0), `source?` (`plaud`, `scribeworks` or `other`, any case; anything else is `validation`), `external_id?` (its ID in the tool it came from, such as a Plaud file ID or a ScribeWorks recording id; `conflict` naming the meeting that already has it in the project), `summary?` (Markdown), `transcript?` (stored exactly as given, never in history) and `attendees?` (names as transcribed). A name becomes a project member only when exactly one member matches it by display name, first name or email (case-insensitive, no prefixes); otherwise it stays text. Result: `key`, `title`, `matched_attendees`, `unmatched_attendees` (a name that matched several members says how many). No links: use `link`. A large transcript goes by `create_payload_upload` and `payload`. |
| `get_meeting` | read | One meeting by `key`: title, start, duration, `source` (`plaud`, `scribeworks`, `other` or null), `external_id`, `external_url` (the original in its tool: `https://web.plaud.ai/file/<id>` for a Plaud meeting with an external ID, the `f_` prefix left out; `<SHIPLEAN_SCRIBEWORKS_URL>/recordings/<id>` for a ScribeWorks one when that is set; otherwise null), summary, attendees, link and attachment counts. The transcript only with `include_transcript: true`. `not_found` for an unknown key, a non-meeting key or a project you are not in; `meetings_disabled` when the project has Meetings off. |
| `log_retrospective` | write | Logs the retrospective of a work item: went_well, went_badly (with root_cause), improve and not_in_plan points (each `{text, theme?}`), a raw `failure_log`, `compiled_from` item keys and `partial`. Returns the retro id, role (conductor for a Feature or a compiled retro, otherwise subAgent), points added, theme mode, the project's themes and warnings. The description opens with the learning-from-failure text. Guidance for agents is in [retrospectives.md](retrospectives.md). |
| `list_retrospectives` | read | Lists the retrospective points of a project (filters: sprint, feature, category, theme, since, `undecided`, `no_sprint`) with theme, item, role and agent name, plus the theme mode and theme list. Each point carries `decision` (`undecided`, `actioned`, `notNeeded`, or null on a Went well point), `action` (`{key, state}` or null) and `not_needed_reason`. `undecided: true` leaves out Went well points; `no_sprint: true` keeps points whose retro has no sprint and cannot be combined with `sprint`. `feature` means the Feature plus its stories and bugs, nothing else. |
| `export_retro_points` | read | Exports the retro points of one scope (a Feature, a sprint, or `from` with `to`) for an aggregate analysis, a page at a time. Each point carries its text, root cause, theme, item, Feature, sprint, agent and the item's commits; each retro on the page comes once with its failure log. Pages are 50 points by default (`limit` 1 to 100); pass `next_cursor` as `cursor` until it is null. The first page also lists the project's open action items and, with `with_patterns_from` (`latest` or an analysis id), the patterns of an earlier analysis. Points already actioned or Not needed are left out, and so are points an earlier analysis recorded as noise, folded or oneOff unless `exclude_covered` is false. `include_went_well` false leaves went-well points out. Nothing is written. |
| `record_retro_analysis` | write; preview read | Records an aggregate analysis: `points` (each with an outcome), `patterns` (problem or wentWell), `fixes` (each for a problem pattern, with how far it is already enforced), `embedding_model`, `rewrite_model`, `report_markdown` (at most 200 KB), and the same scope and `exclude_covered` as the export. Without `plan` it previews: the funnel and each pattern's evidence as ShipLean works them out, the ranking, the action items it would create or add to, and warnings for points in scope that were not sent. With `plan` and the same arguments it applies: it makes one action item per problem pattern from its top-ranked fix, then stores the analysis. Changed arguments are refused. Large arguments go by `create_payload_upload` and `payload`. |
| `get_retro_analysis` | read | Reads one analysis by `id`: scope, funnel, ranked patterns with evidence and fixes, went-well patterns, fixes by tier with the action item each rides on, discarded fixes and the report. Without `id` it lists the project's newest 10. |
| `decide_retro_actions` | write; preview read | Decides the undecided points of one scope. Scope, exactly one: `feature` (the Feature plus its stories and bugs), `sprint` (current, next or a name) or `from` with `to` (yyyy-MM-dd, UTC days, inclusive, by the day the point was logged); otherwise `validation` on `scope`. Other arguments: `project`; `actions` `[{title, fix_type, points, theme?, existing?}]` (`fix_type` is fix, structure, analyzer, test, skill, guide, product or other, and sets the new action item's priority and `fix:<type>` tag; `existing` adds the points to an open action item instead of creating one); `not_needed` `[{point, reason}]`; `themes` `[{point, theme}]` (a theme a person chose is never overwritten); `merges` `[{from, into, reason}]` (proposals only: a person merges or keeps them apart); `plan`. There is no limit on new action items per call; the preview is the check. New action items start in New with no sprint. A point already decided goes in `skipped`, at preview and again at apply; a point outside the scope, a Went well point or a point named twice is `validation`. Without `plan` it previews and returns `would_create` (title, fix_type, theme, covers, possible_duplicates), `would_add`, `would_mark_not_needed`, `would_theme`, `would_propose_merges`, `skipped`, `left_undecided`, a `plan` and `expires_in_minutes`. With `plan` it applies exactly what the preview's plan says, including the theme sealed into each new action, and ignores the other arguments; it returns `created` keys. If a point is decided by someone else meanwhile, apply re-reads and retries while the undecided set shrinks. |

### Upload URLs

`attach_file` without `base64` checks the item (Member), the name and the content type, then issues a token and replies with the URL. The reply's `upload_url` is absolute, built like every other link the MCP returns. When `base_url` is set, that is the host. When it is blank, the host is the one the request came in on: the last `X-Forwarded-Host` from a trusted proxy (and `X-Forwarded-Proto` for the scheme), unless that name is a cluster service (`*.svc`). Otherwise it is the request's own host. If that host is still a cluster service name, the call fails and tells the agent to send `base64` or to set `base_url`. It does not return a URL a laptop cannot open. `Request.Host` is not rewritten, so a redirect still uses the app's own host. See [Behind a gateway](#behind-a-gateway).

- **Token:** 32 random bytes, base64url. Only its SHA-256 is stored (`transfer_token`, with the item, file name, content type, user, agent stamp and agent authorization). It lives 10 minutes.
- **`PUT /api/uploads/{token}`** takes the raw bytes as the body, so `curl -T file.png '<url>'` needs no headers, cookie or bearer, and the `X-ShipLean-Client` guard doesn't apply. The content type given to `attach_file` wins over whatever the client sends. It is rate limited per client address (60 a minute).
- **Runs as the user who asked for the URL.** Member is checked again on use, and the URL stops working if the agent is revoked, the user is disabled or the member is removed.
- **Limits** are the web upload's: `SHIPLEAN_ATTACHMENT_MAX_BYTES` per file and the per-item total, enforced while the body streams; SVG is sanitised. The `/mcp` body cap is that same per-file limit written as base64, plus 64 KB.
- **One use.** The token is claimed before the body is read, so of two concurrent PUTs only one stores (the other is 404). If the upload then fails (too big, dropped connection, item full), the claim is released and the same URL can be retried until it expires.
- **Answers:** 200 with `{ id, name, sizeBytes, replaced }`. An unknown, expired, spent or no-longer-allowed token is 404, and the response never says which.
- Behind a proxy, `/api/uploads/` must be skipped like `/mcp` ([`auth.md`](auth.md#paths-the-proxy-must-skip)).

**Demo uploads.** `create_sprint_demo` issues a link of its own kind, for one sprint's demo:

- **`POST /api/uploads/demo?token=`** takes `multipart/form-data` with three file parts in this order: `chapters` (JSON), `script` (Markdown) and `video` (an MP4); the `command` in the tool result is the `curl -F` that sends them. The token is in the query string, not the path, because the path reaches the error log and the request log scope. It lives 24 hours (not 10 minutes), covers that one demo, and is spent by a successful upload; a failed one releases it. A new `create_sprint_demo` or Create demo revokes the old one. A `demo` token is 404 on `PUT /api/uploads/{token}` and an `upload` token is 404 here.
- **Runs as the user who asked.** Member is checked again on use and before a byte is read; a removed member, a revoked agent or a disabled user gets the same 404 as any link that isn't live.
- **Limits:** `chapters` at most 1 MiB, `script` at most 100,000 characters, `video` at most `SHIPLEAN_DEMO_MAX_BYTES` (200 MiB by default). The three files and the sprint's pointers commit together or not at all. Rules and answers are in [sprint-demos.md](sprint-demos.md#the-upload).
- Behind a proxy it is skipped like `/api/uploads/`, and the proxy's body limit must allow the demo size there.

**Demo logo URLs.** When a project has its own demo logo, the prompt carries `GET /api/downloads/demo-logo?token=`, a link of its own kind that lives 24 hours, reads that project's current logo and nothing else, and isn't spent. It dies with a retry, an expiry, a revoked agent or a disabled user, and answers 404 once the logo is removed. It sets `nosniff`, `Cross-Origin-Resource-Policy: same-origin` and a sandboxing CSP, and is served as an attachment. Behind a proxy, `/api/downloads/` is skipped as for `read_attachment`. See [A project's logo and tokens](sprint-demos.md#a-projects-logo-and-tokens).

### Payload uploads

Six tools take a `payload` argument for large arguments: `capture_plan`, `capture_work`, `break_down`, `attach_markdown`, `refine_work_item` and `create_feature`. The rule agents are given: upload when the content is already in a file or is over about 20 KB, otherwise send it inline. With no shell, send inline and keep each call small.

1. The agent calls `create_payload_upload` with the tool it is for and gets a one-time `upload_url`, a `curl -T` command and a payload id.
2. It sends the file (a JSON object of the tool's arguments, or the raw text of one field) with `PUT /api/uploads/payloads/{token}`. Like `PUT /api/uploads/{token}` it needs no header, cookie or bearer.
3. It calls the tool with `payload` set to the id, in place of the large arguments.

- **Limits:** the URL lives 10 minutes to upload; the stored payload lives 60 minutes after upload. A payload holds at most 2 MiB.
- **Inline wins:** an argument sent inline replaces the same argument in the payload.
- **No `plan` inside:** the preview's `plan` token is always sent as its own argument. For `capture_plan` and `capture_work` the same payload serves the preview and the apply.
- **Rate limit:** shared with attachment uploads (60 a minute per client address).
- **Usage:** the six tools' events carry `input` = `payload` or `inline` ([`analytics.md`](analytics.md)). A payload id, token or content never goes in an event or a log.
- Behind a proxy, `/api/uploads/` is already skipped ([`auth.md`](auth.md#paths-the-proxy-must-skip)); the payload path is under it.

### Download URLs

`read_attachment` on a file it cannot return as text (any non-Markdown file, or Markdown over 200 KB) issues a download token for that attachment and adds `download_url` (absolute, built like `upload_url`), `expires_at` and `command` to its reply. Small Markdown keeps returning its text and no URL. This is how an agent fetches a pasted screenshot: run the command, then read the saved file.

- **Token:** the same `transfer_token` table and 10-minute life as upload URLs, kind `download`, tied to the attachment id. It is never spent: it works for any number of GETs until it expires.
- **`GET /api/downloads/{token}`** needs no header, cookie or bearer, and is rate limited per client address (60 a minute). It goes through `AttachmentStore.OpenServedAsync` and the same `AttachmentFileResult` as `GET /api/attachments/{id}/content`, so the content type, `Content-Disposition` (inline only for stored image types), `nosniff` and CSP headers are identical.
- **Runs as the user who asked for the URL.** Member is checked again on use; the URL stops working if the agent is revoked, the user is disabled or the member is removed.
- **Answers:** the file, or 404 for an unknown or expired token, an attachment archived or replaced since the URL was issued, or a user no longer allowed. The response never says which.
- Behind a proxy, `/api/downloads/` must be skipped like `/api/uploads/` ([`auth.md`](auth.md#paths-the-proxy-must-skip)).
- The same cluster-service rule as `upload_url`: when the only host is `*.svc`, `read_attachment` fails instead of returning `download_url`, and the message names `base_url`.

**Retrospective tools.** `log_retrospective` and `list_retrospectives` carry the learning-from-failure text first, then say what to log: every agent logs on its own story when it stops, with a raw failure log; the conductor compiles the Feature's retro with `compiled_from`. `decide_retro_actions` follows it as a `planning_guide` step; it is never automatic. For many points at once, `export_retro_points`, `record_retro_analysis` and `get_retro_analysis` run an aggregate analysis, and the `retro_analysis` part of `planning_guide` is its method (see [retrospectives.md](retrospectives.md#aggregate-analysis)). It is run only when asked or when a plan says to. The server instructions mention them in one sentence, and the planning guide's `work`, `guide`, `report` and `lead` parts say the same. What the points mean, the theme modes and how verdicts are computed are in [retrospectives.md](retrospectives.md).

## Agent session tools

An agent asked why a run failed can answer from MCP alone. `get_work_item` lists the item's newest five sessions (`agent_sessions`: `id`, `connection`, `state`, `started`, `ended`, `end_reason`, `end_text`); `get_agent_session` reads one. Code: `src/ShipLean.WebApi/Features/Mcp/Tools/Agents` and `src/ShipLean.Application/Features/Mcp/Agents`.

| Tool | Scope | Does |
|---|---|---|
| `get_agent_session` | read | Exactly one of `session` (a session id) or `item` (a key: its newest session), else `validation` naming `session` or `item`. `before` (the `next_before` of a previous call; it names its session, so one from another session, say after the item's newest session changed, is `validation` on `before`) and `limit` (default 50, 1 to 100; otherwise `validation` on `limit`, checked after access). Result: `session` (`id`, `item`, `connection`, `state`, `started`, `ended`, `end_reason`, `end_text`, `end_detail`, `run_log`), `activities` newest first (`id`, `type`, `body`, `action`, `parameter`, `result`, `truncated`, `at`) with `next_before` (absent on the last page), and `deliveries` oldest first (`action`, `attempt`, `at`, `http_status`, `error`, `duration_ms`, `next_attempt_at`). Every activity text is cut at 4 KB of UTF-8 between characters and `truncated` says so. A caller outside the item's project, and an unknown session id, both get the same `not_found`; an item with no session gets `not_found` saying so. Counts as `agent_session.viewed`. |

Who sees what is `AgentSessionVisibility.Apply`, by the caller's project role: every member gets `end_reason` and `end_text`; `end_detail` for `deliveryFailed`, `deliveries` and `run_log` (`attachment` is the attachment name for `read_attachment`, with `size_bytes`) are for project admins only. A live session (`submitted`, `working`, `inputRequired`) has no end fields, no run log and no deliveries for anyone, as in the agent panel. A stale session has no `ended`.

## Decisions and questions tools

Agents record the decisions they made and the questions they need answered on a work item, and answer them as the item's owner. The key names the project, so there is no `project` argument, and the agent is stamped from the token (no `agent_name`). The next agent to pick the item up reads the answers; nothing waits for them. Each `open_url` ends with the anchor of what it touched (`#D3` or `#Q2`; for `record_decisions`, the first decision).

| Tool | Scope | Does |
|---|---|---|
| `record_decisions` | write | `item`, `decisions` `[{number?, question, recommended, alternatives?, settled?: {by, on, answer}}]`. No number takes the next D-number; a free number takes exactly it; an open number is edited; a settled or withdrawn number is `validation` on `decisions` and nothing is written (each message starts `D3: `, or `Decision 2: ` for an unnumbered record). `settled` backfills a decision already answered: `by` is a member (`me`, email, name), `on` is `yyyy-MM-dd`, `answer` is `recommended`, `alternative:<n>` (1 is the first alternative) or the owner's own words. Result: `key`, `created`, `updated` (numbers, input order; an open decision re-sent unchanged is in neither). The Markdown has a line per decision: `- D3 (new\|updated\|unchanged): question → answer · state`. |
| `ask` | write | `item`, `text`. Asks the owner a question. Result: `key`, `number`, `label` (`Q2`). |
| `answer_decision` | write | `item`, `number`, `action` (`confirm`, `change` or `withdraw`), `answer?` (change only: `recommended`, `alternative:<n>` counting from 1, or own words), `note?`. A confirm on a decision that isn't open, and a change or withdraw on a withdrawn one, are `conflict`; an unknown number is `not_found`. Result: `key`, `number`, `state`, `current_answer`. Counts as `decision.answered`. |
| `answer_question` | write | `item`, `number`, `answer` (Markdown). Posts the answer as a comment tagged to the question and marks it answered; a question that isn't open is `conflict`. Result: `key`, `number`, `comment_id`. |

## Meeting tools

Meetings are written up in [meetings.md](meetings.md). `add_meeting` and `get_meeting` are in the [tool index](#tool-index); the list and edit tools:

| Tool | Scope | Does |
|---|---|---|
| `list_meetings` | read | Lists a project's meetings, newest first, with the Meetings page's filters: `from`, `to`, `attendee`, `unlinked`, `words` (title and summary only), `external_id` (exact; finds the meeting an import already added). Each entry carries `external_id`. Never returns a transcript or summary. `meetings_disabled` when the project has Meetings off. |
| `update_meeting` | write | Edits a meeting by `key`: `title`, `started_at`, `duration_minutes`, `source` (`plaud`, `scribeworks` or `other`; empty clears it), `external_id` (empty removes it; one another meeting has is a `conflict`), `summary`, `transcript`, `attendees` (a `position` and a `member_id`, or null for plain text) and an optional `revision` (stale: `conflict`). A transcript or summary change is a hard overwrite that can't be undone; the history says only "edited", and the result says "Transcript replaced. The old text is gone for good." Takes `payload` for large text. |

## Behind a gateway

An MCP gateway that dials ShipLean on its in-cluster service name (`shiplean.<namespace>.svc`) does not, by itself, tell ShipLean the public host. Set `instance_settings.base_url` to that public origin. That is enough. Changing it changes the token audience, so every agent has to reconnect.

To leave `base_url` blank, do both of these:

1. Add the gateway's address to `SHIPLEAN_TRUSTED_PROXIES`. In a cluster the gateway is another pod, not loopback, so the default ignores what it sends.
2. Have the gateway send `X-Forwarded-Host` (the public host) and `X-Forwarded-Proto` (`https`). The forwarded host must not itself be a `*.svc` name.

If `base_url` is blank and an agent request that reads the agent address (an OAuth or discovery call, or any request that builds an agent URL) falls back to a `*.svc` host, ShipLean logs one warning per process naming the cause (no `X-Forwarded-Host`, the peer is not in `SHIPLEAN_TRUSTED_PROXIES`, or the forwarded host is `*.svc`). From then on, until someone saves the instance settings with no cluster service name as the base URL, or a request arrives with `base_url` set, `GET /health` and `GET /api/health` report `publicOrigin` as `unknown: set base_url`, and the instance settings General tab shows a warning in words that agent links are on a cluster service name and that the base URL should be set, or the gateway should send `X-Forwarded-Host`. `attach_file` without `base64` and a `read_attachment` download URL fail. `open_url` still uses the cluster host until `base_url` is set.

## Adding a tool

1. A class marked `[McpServerToolType]`, **internal**, under `Features/Mcp/Tools/<Area>/`, with `[McpScope]` on each tool or on the class.
2. No Dapper and no Npgsql in the tool: it calls the contracts (`IWorkItemStore`, `IProjectAccess`, ...) or a read in `Application/Features/Mcp/<Area>/`.
3. Do not catch `ApiException`. Return the result through your area's reply helper (`WorkReply`, `PlanningReply`, ...), which calls `McpToolResult.Of`; never build a `CallToolResult` by hand.
4. A sweep-rows file `WebApi.Tests/Mcp/<Area>/<Area>McpRows.cs` implementing `IMcpSweepRows`, with a row per tool. `McpAccessSweepTests` fails for a tool without one, and calls each row as Joel; a row's arguments name an entity in the seeded `PART` project (Joel is not a member), and the call must answer `not_found`. A tool that names no project at all (`create_payload_upload`) sets the row's `NoProject` to the reason instead, and the sweep does not call it; the sweep fails a `NoProject` row with a blank reason, whose tool takes a `project` argument, or whose tool is not in the reviewed `McpSweep.ProjectFreeTools` set (a tool addressed by a key has no `project` argument but is still project-scoped); adding a name to the set needs a reason in review.
5. Tests go through `McpTestClient` and `ShipLeanHost.IssueAgentToken`. A tool that only the tests need is registered through `ConfigureTestServices` (`services.AddMcpServer().WithTools<T>()`), never in production code.

The server also sends `instructions` (naming rules, previews, errors, the result shape, how to run a captured plan, and that these tools are the only way in): `McpServerServices.Instructions`.
