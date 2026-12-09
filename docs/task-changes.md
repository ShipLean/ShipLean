# Task changes

A Task or Bug lists the commits it was done in. **Review changes** opens their diff inside ShipLean, where people comment on lines. **Request changes** sends the open comments back with the item to whichever agent picks it up next. This page says what is built (SHIP-1460, with the commit queue from SHIP-2460). The design is in [`design/ship-1460-task-changes.md`](../design/ship-1460-task-changes.md).

## What it does

- A Task or Bug has a **Changes** section with one row per commit, the totals, and a Review changes button. A Story or Feature has none; a commit sent for one is `not_task_or_bug`.
- Commits arrive from `report_task` and `add_commits` (at most 25 a call), or from the section's Add commit form, which takes a repository and a sha or a commit URL. The call is all or nothing: if any commit is missing or unreadable, nothing is added.
- The Changes page (`/p/<key>/items/<key>/changes`) shows files, the diff and comments. A comment is tied to a line of one of the item's commits.
- **Approve** moves the item to its first Completed state and records the approved commits in History. **Request changes** moves it to its first Proposed state and unassigns it, or keeps the assignee and moves it to its first In progress state when "Keep the assignee and move to Active" is ticked. Either can post a note as a comment.
- The page and the section need a screen wider than 900px. The phone app leaves commits out.
- Viewed marks for files are kept in the browser, not in the database.

## Code map

| Path | What |
|---|---|
| `src/ShipLean.Application/Features/TaskChanges/Commits/` | `TaskCommits` (`ITaskCommits`): validate, read, write, queue. `TaskCommitRows` is the storage. |
| `.../Repos/` | `RepoAddresses`: reads a repository or commit address in any form people paste and decides GitHub or GitLab. Any other host is refused. |
| `.../Hosts/` | `ICodeHost` readers: `GitHubCodeHost`, `GitLabCodeHost`, `CodeHostRouter`, `CachingCodeHost`, `CodeHostHttp`, `CodeHostServices`. |
| `.../Queue/` | `CommitQueueWorker`, the hosted loop `CommitQueueService`, `CommitQueueRows`, `CodeHostPause`. |
| `.../Migration/` | `CommitCardMigration`: the startup job. |
| `.../Reads/Section/`, `.../Reads/Page/` | The section's view model (no host calls) and the page's (`TaskChangesPage`, `GitDiffSplitter`). |
| `.../Comments/` | `CodeComments`, `HunkOverlap` (outdated marks). |
| `.../Review/` | `CodeReview`: approve and request changes. `SentBackRows`. |
| `.../Endpoints/` | What each route does: access check first, then the body. |
| `src/ShipLean.WebApi/Features/TaskChanges/` | `TaskChangesController` and `CodePatchCacheServices`. |
| `src/ShipLean.WebApi/Features/Mcp/Tools/Code/` | `add_commits`. `report_task` is in `Tools/Planning/`; `get_work_item` and `get_brief` carry `commits` and `open_code_comments`. |
| `src/ShipLean.Client/src/features/taskChanges/` | The section, the three columns, the review bar and the comment composer. |

Routes, all under `/api/work-items/{id}`: `GET commits`, `GET changes`, `POST commits`, `POST code-comments`, `POST code-comments/{commentId}/replies`, `POST code-comments/{commentId}/resolve`, `POST changes/approve`, `POST changes/request`.

## Code hosts

`GitHubCodeHost` reads from the REST API at `SHIPLEAN_GITHUB_API_URL` with `SHIPLEAN_GITHUB_TOKEN`; `GitLabCodeHost` reads the v4 API of `SHIPLEAN_GITLAB_URL` with `SHIPLEAN_GITLAB_TOKEN` (both can also be set under Instance settings › Integrations, which wins). The token is sent only over https. GitLab returns a diff per file as JSON, so the reader rebuilds the unified text with git headers.

Each host has its own named `HttpClient` with a pinned connector and no redirects, so the token only goes to the configured address. GitHub's client checks that the address is public. GitLab's allows any address, because the GitLab an admin configures is often on a private network.

GitHub answers 404 for a missing repository and a missing commit alike, so after a commit 404 the reader asks for the repository: a 404 there is `Unreadable`, anything else `Missing`. A read has three answers: `Found`, `Missing` and `Unreadable`.

## What is stored and what is cached

No patch is stored. A commit's metadata (parents, subject, author, counts and the paths it touches) is read once, when it is added, into `code_commit`. The section's totals and files-viewed count come from there and never call the host. The diff is fetched when the page opens.

`CachingCodeHost` keeps a patch for 24 hours and a `Missing` answer for 5 minutes, because the commit may be pushed a moment later. An `Unreadable` answer is never kept, so a fixed token or network works at once. Commit metadata and file contents are not cached. The cache is Redis when `SHIPLEAN_REDIS_CONNECTION` is set, so every instance shares a read, and otherwise the memory of the instance (500 entries).

On the page, `all` merges commits that follow one another in a repository (each one's first parent is the one before) into one combined diff, and lists each commit's diff in turn for the rest. A commit is chosen by its `work_item_commit` id, never by its sha.

## Data

| Migration | What |
|---|---|
| `202611141200_code_task_changes.sql` | `code_repository` (instance-wide, made when a commit first names it), `work_item_commit` (a commit on an item, in order, with how it was added), `code_commit`, `code_comment`. Nothing is deleted: rows get `archived_at`. |
| `202611271300_links_commit_migration_checked.sql` | `work_item_link.commit_migration_checked_at`, for the startup job. |
| `202612061200_code_commit_queue.sql` | `work_item_commit_queue`. |

`work_item_commit.added_via` is `report_task`, `add_commits`, `form` or `migration`. A commit appears once per item while live (`ux_work_item_commit_live`). The sha is checked as 40 or 64 hex characters.

A `code_comment` is either a top-level comment anchored by repository, sha, path, side (`old` or `new`) and line (`ck_code_comment_anchor`), or a reply that has only `parent_id`. It keeps the line's text for when it goes outdated, and has `resolved_at`, `outdated_at` and `sent_back_at`.

## Code comments

A comment names its commit by repository path and a sha of 7 or more characters, and must match one of the item's live commits. When a later commit is added, `MarkOutdatedAsync` reads its patch and marks an open comment outdated if a hunk covers the comment's lines on the same side (`HunkOverlap`; context lines count). An outdated comment shows its old line.

Request changes sets `sent_back_at` on the open comments. Agents read them as `open_code_comments` in `get_work_item` and `get_brief`, and answer each one in `answered_comments` of `report_task`. Approve leaves open comments open and says how many.

## The commit queue

A code host that is rate limiting ShipLean should not make an agent's report fail. When a host answers 429 (or GitHub's 403 with `Retry-After` or `x-ratelimit-remaining: 0`), `CodeHostPause` remembers per host when it may be asked again: the wait the host gave plus 5 seconds, between 5 seconds and 1 hour, or 1 minute when it gave none. It lives in memory, so a restart forgets it and the next read finds the limit again.

`TaskCommits` still reads every commit on a host that has not limited it, so a missing commit or an unreadable repository fails the call. A commit on a limited host is not read. After the other reads succeed it goes into `work_item_commit_queue`, and the call answers at once with the commit under `queued`. A commit the item already has is skipped, and sending one that is waiting queues nothing new (`ux_work_item_commit_queue_waiting`). A migration never queues; it stops and waits for the next start.

`CommitQueueService` runs `CommitQueueWorker.RunDueAsync` every 15 seconds. The worker claims up to 25 due rows at a time under a lease of 5 minutes, skipping paused hosts, and reads each one:

| Answer | What happens |
|---|---|
| Found | The commit is inserted as the original call would have, and the row ends `added` (or `skipped` if it got there another way). One commits revision is written, outdated marks run, and `commitsChanged` is published. |
| Rate limited | The row waits until the host's pause ends. It does not use up a try. |
| Missing | The row ends `missing` at once. |
| Unreadable | The row retries after 1, 5 and 15 minutes, then every hour, and ends `unreadable` after the sixth try. |

When a row ends `missing` or `unreadable`, the worker posts one comment on the item as the agent `ShipLean`, written as the person who sent the commit, saying why and asking them to send it again. The call that sent it has already answered, so the item is where they find out. Rows are never deleted: `resolved_at` and `result` say how each ended. A restart resumes where the last process stopped, since a claimed row is free again when its lease runs out. The worker logs the queue depth after each pass, as a warning when the oldest commit has waited 30 minutes.

## The card migration

Before the Changes section, commits were link cards. `CommitCardMigration` is a background service that moves commit link cards on Tasks and Bugs into `work_item_commit` and archives the card. It starts after the app is listening, takes a Postgres advisory lock so one instance does the work, and reads one commit at a time with a 250 ms pause.

A card the host answers for finally (private or missing repository, no such commit, not a commit URL) stays a link card and gets `commit_migration_checked_at`, so it is not read again. A network failure or a 5xx leaves it unmarked. A rate limit stops the run. Either way the next start carries on with what is left. Moved items get a `linksChanged` event.

## Events and analytics

`commitsChanged` and `codeCommentsChanged` go on the project bus ([events.md](events.md)); the section and page refetch on them. The usage events are `task_changes.viewed`, `task_commits.added`, `task_commits.queued`, `task_commits.queue_resolved` (property `reason` is the result, with the seconds waited), `code_comment.added`, `.replied`, `.resolved`, `task_changes.approved` and `task_changes.requested` ([analytics.md](analytics.md)).

## MCP tools

| Tool | Scope | Does |
|---|---|---|
| `add_commits` | write | Puts commits on a Task or Bug: `item` and up to 25 commits, each a repository and a full sha. Answers `added`, `skipped` and `queued`. |
| `report_task` | write | Takes `commits` for a task of a plan and `answered_comments` ([mcp.md](mcp.md)). |
| `get_work_item`, `get_brief` | read | Return `commits` and `open_code_comments` for a Task or Bug. |
