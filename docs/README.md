# docs

Working documentation for ShipLean that is too long for `AGENTS.md`. One file per topic.

| Doc | What |
|---|---|
| `features.md` | What ShipLean does, feature by feature, and the work item model. |
| `estimates.md` | Estimates in story points or tokens: sums, what is left, how numbers are written, switching, and estimates against actuals. |
| `configuration.md` | Every `SHIPLEAN_*` setting. The docs site checks its own list against the table here. |
| `architecture.md` | How the app is built: the choice made for each layer, and what each folder holds. |
| `testing.md` | The testing model: fixtures, the shared test database, test tiers and what each tier is for. |
| `auth.md` | Sign-in, sessions, the project access rule, how tests sign in, and how a feature declares access sweep rows. |
| `events.md` | Project events: the bus, the wire format, when each event is published, and the real-time hub. |
| `agents.md` | Connecting an agent: the browser sign-in and consent, scopes, tokens, revoking, and what the person sees. |
| `mcp.md` | The `/mcp` endpoint agents use: how it authenticates, the 401 and 403 answers, the limits, the Origin rule, how to connect, and how a tool is added. |
| `webhooks.md` | GitHub and GitLab pull request webhooks: turning them on, which events to tick, auto-linking by key, link card state and the close rule. |
| `github-issues.md` | GitHub issue conversations: the flow from a new issue to a closed one, setup (webhook events, token permissions, relay variables, the project setting), maintainers and `/shiplean`, rounds and the rate limit, what is posted and the public-data rule, and security. |
| `optional-features.md` | Every feature an admin turns on, what turns it on and how to tell, and how to find which version an instance runs. |
| `retrospectives.md` | Retrospectives: what agents log and when, themes, action items, and how verdicts are computed. |
| `design-review.md` | Design review: the project setting, the design mark, the review frame and its policy, the panel messages, answers, comments, the Send to agent loop and its contract with agent-relay, and the four measures. |
| `sprint-demos.md` | Sprint demos: what a person and an agent do, BAU explained, the project's logo and tokens, the upload and its limit, playback, YouTube and the live-spike steps (the YouTube check is not proven against Google yet). Also Feature demos, the video of a finished Feature in a project with sprints off. |
| `prompts.md` | Prompts: Ways of working (a side-menu page), the 14 prompts, versions, agent-specific sections and how the agent is recognised, placeholders, built-in updates, what the agent gets, runs, and the code map. |
| `search.md` | Advanced search: the `search_doc` row contract (fields, weights, chunking, staleness, what is never indexed) and the embedder, index and ranker pieces. |
| `tours.md` | Guided tours: when one runs, adding and changing one, steps, seen state, tests and look. |
| `navigation.md` | Routes, the shell, pages and their slots, and how screens link to each other. |
| `analytics.md` | Usage analytics: the three capture seams, the event catalogue, the property rules, delivery to Umami or PostHog, how a tracked action is added, and Core Web Vitals sent from signed-in browsers (the switch, what leaves the instance, first load versus in-app navigation). |
| `observability.md` | OpenTelemetry: turning it on, the spans, metrics and log fields emitted, what is deliberately left out, and the local Aspire dashboard profile. |
| `backups.md` | Scheduled backups: what is and isn't backed up, the bucket layout, setup in Instance settings › Backups, S3 permissions, passphrase generations, the restore runbook and troubleshooting. |
| `mobile-release.md` | Releasing the phone app: building for testers, grabbing the built files, changing the store listing, the Play closed test, going live, version bumps and failed runs, each with copy-paste `gh` commands. |
| `backup-file-format.md` | Where the `SLBK1` encrypted file format is described, for anyone writing their own decrypter. |
| `meetings.md` | Meetings: the hidden work item behind a meeting, the project setting, attendee matching, source and external ID, redaction and history, the code map and the tools. |
| `task-changes.md` | Task changes: commits on a Task or Bug, the diff review and code comments, the code hosts and the 24 hour patch cache, the commit queue and its retry schedule, the card migration and the code map. |
| `findings.md` | Findings, the counts other apps send: the endpoint, what is stored and what never is, limits and retention. |
| `inspection-metrics.md` | Inspection: lead time per task, escaped bugs and tokens per task, where each number comes from and what it can't say. |
| `local-environment.md` | `ShipLean.LocalHost`: a seeded ShipLean on your machine with one command, for F5, people and agents. |
| `agent-lsp.md` | C# compiler and analyzer errors for Claude Code and Cursor agents without a build: setup, sessions started outside the repo, when it says nothing, and troubleshooting. |
| `mobile.md` | Mobile web: what supporting mobile means for new work, the shared rules, and checking new UI at 390×844. |
| `third-party-notices.md` | Third-party notices: where ShipLean adapts text from another project, such as the sprint demo prompt's plain-writing rules. |
| `runbooks/` | Runbooks for one-off operations. Today one: `backfill-commit-times.md`, filling commit times on old commit links with the temporary `backfill_commit_times` tool. |

Elsewhere:

- [`AGENTS.md`](../AGENTS.md): house rules, layout and commands.
- [`design/README.md`](../design/README.md): design tokens and the reference screens.
- [`db/README.md`](../db/README.md): schema, migrations and seed.
- [Issue #1](https://github.com/joeldickson/ShipLean/issues/1): the work item model. [Issue #7](https://github.com/joeldickson/ShipLean/issues/7): the build plan this was built from.

Markdown render (`POST /api/markdown/render`) does not render images: an image drops out of the HTML.
