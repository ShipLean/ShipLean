# How ShipLean is built

| Layer | Choice |
|---|---|
| API | ASP.NET Core on .NET 10. Controllers are one-liners over feature services; every error is an `ApiError { error, code }` (plus `field` when one request field is at fault). |
| Data | Postgres 18 through Npgsql and Dapper with parameters. Schema, additive migrations and seed under [`db/`](../db/README.md), applied by DbUp. No ORM. |
| Client | React SPA with Vite, built into the API's `wwwroot`. Inter, design tokens from [`design/tokens.css`](../design/tokens.css), light and dark, compact by default. |
| Real time | Writes go through REST; boards, backlogs and the taskboard subscribe to project events for presence and live updates. |
| Time | UTC everywhere. The clock is `TimeProvider` (the static clocks are banned at build time) and timestamps travel with a server-formatted label. |
| Deletes | None. Rows are archived or moved to a Removed state, and a guard-rail test keeps it that way. |

| Path | What |
|---|---|
| `src/ShipLean.WebApi` | Host, controllers, error mapping, health. Serves the SPA. |
| `src/ShipLean.Application` | Commands and queries per feature, the database helper, identity. |
| `src/ShipLean.Contracts` | Interfaces, DTOs and events shared across features. |
| `src/ShipLean.Core` | Dependency-free helpers (dates, labels). |
| `src/ShipLean.Client` | The React SPA. |
| `src/ShipLean.TestSupport`, `*.Tests`, `ShipLean.AcceptanceTests`, `ShipLean.UnitTest` | Fixtures, API tests, browser tests, unit and guard-rail tests. |
| `db/` | Schema, migrations, seed. |
| `design/` | Tokens, the logo, the reference screens and their screenshots. |
| `docs/` | Testing, auth, events, navigation, MCP and agent write-ups. |
