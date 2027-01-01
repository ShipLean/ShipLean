# ShipLean

Self-hosted lean planning tool (backlogs, boards, sprints, a sprint taskboard) built around one work item model. ASP.NET Core on .NET 10 with Npgsql + Dapper over Postgres 18, and a React/Vite SPA served from the API's `wwwroot`. It exists as a small-team replacement for the heavyweight Agile board tools: the model is [issue #1](https://github.com/joeldickson/ShipLean/issues/1), the build plan it was built from [issue #7](https://github.com/joeldickson/ShipLean/issues/7).

**UI work** (any screen, component, colour, spacing or theming): read `design/README.md` first; when a screen changes, check its tour (`docs/tours.md`).

## Behavioural norms

- **Don't assume.** Don't hide confusion. Surface tradeoffs and ask before guessing.
- **Simplicity first.** Minimum code that solves the problem. Nothing speculative.
- **Surgical changes.** Touch only what you must. Clean up only your own mess.
- **Goal-driven execution.** Define success criteria up front. Loop until verified.

## Project layout

| Path | What |
|---|---|
| `src/ShipLean.slnx` | Solution (XML format: build/test this, there is no `.sln`) |
| `src/ShipLean.WebApi/` | Host and controllers; error mapping and `MvcServices` in `Infrastructure/` |
| `src/ShipLean.Application/` | Commands and queries per `Features/<Feature>/`, `Database/`, `Identity/`. Embeds `db/**` |
| `src/ShipLean.Contracts/` | Interfaces, DTOs, events. `Features/<A>` reaches `Features/<B>` only through here |
| `src/ShipLean.Core/` | Dependency-free helpers (`DisplayDate`) |
| `src/ShipLean.LocalEnvironment/` | Testcontainers, database templates and named databases, AppHost (the real app on Kestrel, test or local profile). No test frameworks |
| `src/ShipLean.LocalHost/` | Console host: a seeded ShipLean on a fixed port for F5, people and agents (docs/local-environment.md) |
| `src/ShipLean.TestSupport/` | Fixtures, `SeedIds`, builders, test ids, pinned JSON shapes. Production never references it |
| `src/ShipLean.WebApi.Tests/` | API tests: real app on Kestrel over a cloned Postgres database |
| `src/ShipLean.AcceptanceTests/` | Playwright (.NET) against the built SPA. CI shards on namespaces `Harness`, `Journeys`, `Lanes.<Area>` |
| `src/ShipLean.UnitTest/` | Last resort: pure helpers and architecture guard rails (see its `CLAUDE.md`) |
| `src/ShipLean.Client/` | React SPA (`shiplean-client`) in the pnpm workspace rooted at `src/` (one lockfile, `src/pnpm-lock.yaml`). `pnpm run build` writes into `ShipLean.WebApi/wwwroot`. `*.spec.tsx` = Playwright CT, `*.test.ts(x)` = vitest |
| `src/ShipLean.Core.Client/` | `@shiplean/core`: the platform-neutral API layer (`@shiplean/core/api/<module>`) the SPA and the phone app share. No React, no DOM (tsconfig lib and eslint enforce it). Checks: `cd src/ShipLean.Core.Client && pnpm run format:check && pnpm run lint && pnpm run typecheck && pnpm test` |
| `db/schema`, `db/migrations`, `db/seed` | Applied in that order by DbUp. Migrations are additive: `<yyyyMMddHHmm>_<area>_<name>.sql` |
| `.claude/skills/` | Repo skills referenced below (testing, UTC, API view models, IoC, …). `.agents/skills` is a link to this folder, so a harness that looks there finds the same skills |

## Build and test

On the shared agent host run `source ~/.local/shiplean-env.sh` first and run every `dotnet test` through `shiplean-test` (one at a time, `timeout 300`).

CI runs on GitHub-hosted runners (about 12 jobs per pull request), so:

- Verify locally before pushing; never push to see if CI passes. Batch work into few pushes.
- Run only the tests your change touches (`--filter "FullyQualifiedName~<Class>"`, your feature's namespace, the spec next to your component). The full suite is only for shared contracts, the shell, schema/seed, CI or Dockerfiles. Never the full acceptance suite locally.
- Touched C#: build Release. Touched the client: `format:check`, `lint`, `typecheck`.

```bash
dotnet build src/ShipLean.slnx -c Release                                   # warnings are errors
shiplean-test src/ShipLean.WebApi.Tests --filter "FullyQualifiedName~HealthTests"
(cd src && pnpm install && cd ShipLean.Client && pnpm run build)          # pnpm workspace at src/; acceptance tests serve this bundle; rebuild after client changes
shiplean-test src/ShipLean.AcceptanceTests --filter "FullyQualifiedName~ShipLean.AcceptanceTests.Lanes.Board."
cd src/ShipLean.Client && pnpm run format:check && pnpm run lint && pnpm run typecheck && pnpm test && pnpm run test-ct
```

**C# language server.** `.claude/settings.json` enables the `roslyn-adapter` plugin ([lahma/claude-roslyn-lsp](https://github.com/lahma/claude-roslyn-lsp)): Microsoft's Roslyn language server, so analyzer errors (S2094, AG0009, …) come back to you after an Edit or Write, about 30 s after the first one while the solution loads. The official `csharp-lsp` plugin (`csharp-ls`) reports no analyzer diagnostics and is turned off. Headless sessions (`claude -p`) skip marketplaces declared only in project settings, so install it once per machine: `claude plugin marketplace add lahma/claude-roslyn-lsp && claude plugin install roslyn-adapter@claude-roslyn-lsp`. It needs the .NET 10 SDK (`dnx`) on PATH. `CLAUDE_ROSLYN_LSP_SHARE=off` stays set: with sharing on, the LSP attaches to the Roslyn of the plugin's MCP server and loses the solution when that one restarts. Check a machine with `dnx claude-roslyn-lsp@1.1.0 --yes doctor`.

**Cursor** gets the same errors from a hook (`.cursor/hooks.json`): after you write a `.cs` file, its compiler and analyzer errors come back. Nothing back does not mean the file is clean, so still build. Set it up once per machine with `bash scripts/agent-lsp.sh` (`--check` shows what is missing); `docs/agent-lsp.md` has the rest.

To check your work in a running app: `dotnet run --project src/ShipLean.LocalHost -- --database shiplean_<name> --port 0` (a name of your own, lowercase letters, digits and `_` only) and wait for `SHIPLEAN_LOCAL_URL=`.

## Pull requests

- Keep it in draft while you're still working on it. Mark it ready only when it's finished and ready to review.
- If the UI changes, put before and after screenshots in the description. The screenshot test baselines from `main` and from your branch will do.
- If no screenshot test shows the UI you're changing, add one. A page-level screenshot is fine; it doesn't have to be of the component itself.

## Experiment and Measure

New feature should have analytic events in them, we should be measuring impact of new features by looking at these analytics. Always have something to compare against, never say "this feature is used X times" that is meaningless on it's own, you need to have something to anchor it against, a B variant is best, number of usage of a feature next to it or the page its on is better. Also we need to look at data over time to measure incrementality, never say "data is X" alone, need to meantion a time component, e.g. X per second vs X per year is very different, never talk about X alone. 

## Links

- [`docs/testing.md`](docs/testing.md): fixtures, one database and host per test class, doubles, registries, test ids, traces.
- [`docs/auth.md`](docs/auth.md): sign-in, sessions, the project access rule, how tests sign in, the access sweep.
- [`docs/events.md`](docs/events.md): project events and the `X-ShipLean-Client` header.
- [`docs/analytics.md`](docs/analytics.md): usage analytics: how events are captured, how to track a new action, the property rules, and running against a local Umami.
- [`docs/findings.md`](docs/findings.md): Findings, the counts other apps send: the endpoint, what is stored, limits and retention.
- [`docs/tours.md`](docs/tours.md): guided tours: adding one to a screen, versions, targets, tests.
- [`docs/mobile.md`](docs/mobile.md): what supporting mobile means for new work; check new UI at 390×844 and add its route to the sweep.
- Debugging production: query Seq, VictoriaMetrics and Grafana from the arr host; recipes in home-setup `docs/sg-observability.md` (the OpenTelemetry settings are in [`docs/observability.md`](docs/observability.md)).
- [`db/README.md`](db/README.md): schema rules. [`design/README.md`](design/README.md): tokens and reference screens.
- [`docs/configuration.md`](docs/configuration.md): every `SHIPLEAN_*` variable.

## Important notes

- **Frozen files** (conductor only; stop and report if you need a change): `src/ShipLean.slnx`, `Directory.Build.props`, `*.csproj`, `src/BannedSymbols.txt`, `.editorconfig`, Dockerfiles, `docker-compose.yml`, `.github/workflows/*`, `package.json`, `pnpm-lock.yaml`, `vite.config.ts`, `tsconfig.json`, `eslint.config.js`, `playwright-ct.config.ts`, `playwright/index.tsx`, `Program.cs`, `appsettings*.json`, `AGENTS.md`, `db/schema/*`, `db/seed/*`, `SeedIds.*`.
- **Banned** (use the alternative): sleeps/`WaitForTimeout` (wait for a locator or response); `DateTime.Now`/`UtcNow`/`new Date()` for display (`TimeProvider`, server labels); `[Retry]`, `[Ignore]`, `NoWarn`, `#pragma warning disable`, `eslint-disable`, `@ts-ignore` (fix it); test-only branches in production (`ConfigureTestServices`, `page.route`, fixtures); non-`data-testid` selectors; string-built SQL; EF Core; `DELETE FROM` in `src/` or `db/` (soft delete: `archived_at` or the Removed state; `NoHardDeletesTests`); compensating for a wrong contract or editing another owner's file (stop and report); `--force`, `--amend`, `git reset --hard` on pushed history, pushing to `main`. A name from another product fails `NoForeignProductNameTests`.
- **Errors:** throw `ApiException.NotFound(...)`/`Conflict`/`Validation`/… and let `ApiErrorServices` map it to `ApiError { error, code }`. Never build error bodies by hand. The one other error body is the work item `ConflictDto` (409 on a stale revision). Enums cross the wire as camelCase strings.
- **Access first:** every command or query taking a project id calls `IProjectAccess.RequireAsync(...)` before validating the body; non-members get `not_found`, and instance admins get no implicit access.
- **Endpoints and DI:** never edit `Program.cs`. Features register via `IServiceModule` and expose HTTP through one-line controllers on `ApiControllerBase` with full `api/...` attribute routes and `[ProducesResponseType]`. `IEndpointModule` is only for non-MVC endpoints (hub, health). Own types use Agoda.IoC attributes; each `ShipLean.Contracts` interface gets exactly one registration in its own `IServiceModule` (`ServiceModuleTests`). Read configuration at resolve time, not in `AddServices`, or test overrides miss it.
- **HTTP context access (AG0009):** the analyzer exists so that all access to the current request lives in one place, where it can be controlled. Don't inject `IHttpContextAccessor`, `HttpContext` or a `Func<HttpContext?>` into services, filters or tools, and don't pass them around as arguments. Put the access in one class that wraps `IHttpContextAccessor` and exposes only what callers need (a header, the user, the origin) through an interface, then inject that interface. If it lacks what you need, add a member to that one class instead of reading the context yourself. That class is `CurrentRequest` behind `ICurrentRequest`, and it is the one file allowed `#pragma warning disable AG0009` (the exception to the banned list); never suppress AG0009 anywhere else, and no direct uses are left: keep it that way.
- **Breaking down a ShipLean item** (a Feature or Epic into stories and tasks, any size, including a pasted `…/items/SHIP-n` link): follow the planning guide (`planning_guide` over the `shiplean` MCP) and capture the plan with `capture_plan`. Without the MCP, read `src/ShipLean.WebApi/Features/Mcp/Planning/Guide/guide.md` and ask the person to connect the MCP (`/mcp`) before creating any items. Never hand-build the tree over `/api`.
- **Agents (MCP):** `/mcp` takes a bearer token, never the cookie; `/api/*` and `/hubs/*` accept only the device-session bearer (`shl_dev_…`, on `/hubs` also as `access_token`; docs/auth.md), which never works on `/mcp`; `/mcp` tokens never work on `/api`. The `/oauth/*` and `/.well-known/*` controllers must stay `[AllowAnonymous]`, or the cookie fallback policy refuses an agent with no session.
- **Dapper:** maps columns onto record constructors by name and exact type: cast in SQL (`count(*)::int`); pass timestamps as UTC (Npgsql rejects other offsets).
- **Reuse, don't rewrite:** `MarkdownRenderer` (server-side Markdig + sanitizer), `DisplayDate` for every date label, in the viewer's zone from `IViewerZone.Zone` (`Relative`, `ShortDay`, `DayLabel`, `DayTime`, `Time`, `DayAt`; `Format` for agent text in explicit UTC; tests expect literal labels, not `DisplayDate` output), `IRequestOrigin.ClientId` for which tab sent a request.
- **UTC everywhere**, no `Date` objects in the SPA (`.claude/skills/utc-everywhere/`). Zones exist only in `DisplayDate`: inject `IViewerZone` (the user's `app_user.time_zone`) and use its standard formats; agent prompts stay UTC through `DisplayDate.Format`. One request per screen with view models (`.claude/skills/api-response-for-browser/`).
- One top-level type per file. Outbound HTTP through a named `HttpClient`. Env vars are `SHIPLEAN_*` read through `IConfiguration`, never `Environment.GetEnvironmentVariable`. `TODO:` marks temporary behaviour and names its replacement.
- Tests: `Method_WhenCondition_ShouldOutcome`; never weaken or delete one (`.claude/skills/preserve-existing-tests/`).
- Playwright screenshot baselines only regenerate inside `mcr.microsoft.com/playwright:v1.62.0-resolute`; local mismatches on unchanged code are expected.
