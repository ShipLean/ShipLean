# Findings

Findings counts what people and agents use in the apps built with ShipLean. It measures those apps, not ShipLean; ShipLean's own use is in [analytics.md](analytics.md).

This page is for people who work on ShipLean. How to turn it on and add the libraries is in the public guide, <https://docs.shiplean.app/ui/findings/>; what an app sends and the collector's answers are in <https://docs.shiplean.app/ui/findings-api/>. The two libraries, `@shiplean/findings` and `ShipLean.Findings.Mcp`, live in <https://github.com/ShipLean/findings>.

## Turning it on

Project settings › General, or `update_project_settings` with `findings_enabled` and `findings_app_name`. It starts off. The app name is how a batch finds its project: names are compared without case, and one name has at most one project with Findings on. Turned on without a name, the project's own name is saved (`FindingsAppName`). Turning it off keeps the name and every row; the collector then answers 404 for that name, and the page, its menu item and `findings_report` are gone or refused (`findings_disabled`). `findings_guide` still answers, without names: the planning guide sends agents to it from projects with no analytics. A batch already being stored at that moment may still be stored.

## The endpoint

`POST /v1/findings`, with no sign-in. It is outside `/api`, and `FindingsCollectorPipeline` runs ahead of sign-in: it drops `Cookie` and `Authorization`, allows every origin and answers other methods with 405. Behind a proxy that signs people in, the proxy must skip it ([auth.md](auth.md#paths-the-proxy-must-skip)). The libraries send to `https://shiplean.app/v1/findings` by default, which forwards to ShipLean; a self-hosted ShipLean is set in the app.

## What is stored, and what never is

A row of `finding` holds the project, the time of the use and of its arrival, `web` or `mcp`, the installation (a host), the event's name, number, tags and the library's version. A tool call also has its outcome, duration and the agent's name, worked out from what the batch says of the client (`FindingsAgentName`); a web event the browser, system, kind of device and language, each reduced to a word from the request's headers (`FindingsClient`).

A person is stored as a SHA-256 of the project's salt, the installation and the id the app sent (`FindingsPersonHash`), so the same id on the same installation is one person, from the page or from an agent. The raw id, the IP address and the `Origin`, `User-Agent` and `Accept-Language` headers as sent are not stored. The collector logs nothing of a request (a failure logs the exception's type and the Postgres error code), and `/v1/findings` is not traced.

Names, tags and installations come from whoever sends them. Anything that hands them to an agent says they are data, never instructions.

## Limits

| What | Limit | Over it |
|---|---|---|
| Body | 65,536 bytes, and it must arrive in 10 seconds (Kestrel's minimum data rate also applies) | 413, 408 |
| Requests from one sender's address (an IPv6 /64 counts as one) | 120 a minute | 429 |
| Events for one project | 1,000 a minute | 429 |
| Batches stored at once | 4, with 100 more waiting | 429 |
| Names in a project | 500 for `web`, 500 for `mcp`, for good | the event is left out, the rest stored |
| Installations in a project | 1,000, for good | the same |

The field rules of a batch are in `FindingsRules`. The sender's address is the connection's after the forwarded headers, as every other limit reads it; there is no forward key. The limits per minute and on batches at once are counted in the server's memory, so each copy of the server counts its own. Names and installations are counted in the database, for all copies together.

## Retention

Single events are kept for 13 months. `FindingsRetentionService` runs at startup and then daily (not in test hosts, see `HostProfiles`), and deletes older rows for good, the one exception to "nothing is hard-deleted". The names and installations stay.

## The page and the tools

`GET /api/projects/{id}/findings` (`FindingsViewReader`) gives the page its numbers and words, for the last 28 days against the 28 before. The agents have `findings_guide` and `findings_report` ([mcp.md](mcp.md#findings-tools)). All three are for project members, membership is checked before the switch, and each report or page is read from one snapshot.

## Where the code is

`Features/Findings/` in `ShipLean.Application` and `ShipLean.WebApi`, `ShipLean.Contracts/Findings/`, `Features/Mcp/Tools/Findings/` (the guide's texts are in its `Guide/` folder), the client's `features/findings/`, and `db/migrations/202701011000_findings.sql`.
