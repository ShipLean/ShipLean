# Usage analytics

ShipLean can send usage events to Umami or PostHog so an operator can see what people and agents do. It is off by default and chosen per instance in Instance settings → Analytics. Usage events are sent by the ShipLean server only, so browser ad blockers do not affect them, and no cookie or CSP change is involved.

The same tab can also turn on Core Web Vitals readings from signed-in browsers. Those readings have their own pipeline and are described in [Web vitals](#web-vitals). With web vitals on, the browser loads one first-party module and sends its readings only to ShipLean. An ad blocker that blocks that module stops web vitals; it does not affect usage events.

The code is the source of truth. `UsageEventNames`, `ActionUsageMap` and `ToolUsageMap` define what is tracked; the table below is a copy of their current state and can go stale.

## What is tracked

- **Events count actions, not objects.** `work.captured` is one event even if it made five items. Object counts live in the database.
- **People and agents are tracked side by side.** The same action has the same event name whether a person did it in the web app or an agent did it over MCP. Every event says which kind of actor did it (`actor_kind`: `user`, `agent` or `system`) and on which surface (`surface`: `web`, `mcp`, `system` or `app`).
- **`app` is the phone app.** Tracked actions (the action filter) and `device_session.*` events carry `app` when the request was made with a device bearer, told by the device-session claim on the authenticated principal, never by a header. `device_session.created` is tagged `app` at the anonymous exchange, which only the app calls, because that request has no bearer yet. Other self-emitted events (`project.created`, `project.joined`) and screen views stay `web` for now.
- **Every event carries its project** (`project_id`, `project_key`) when the request touched exactly one project, and `project_count` says how many it touched.
- **What is not tracked:** reads that a screen view already counts, helper calls, protocol noise and webhooks (counted as system events where handled). Each is listed in `ActionUsageMap` with a reason. Requests refused before the action runs (a 403 from the MCP gate, a web authorization failure, a model-binding failure) never reach a capture filter and are not tracked.

## How capture works

Three seams, so a feature never has to remember to track itself:

1. **MCP tools.** `ToolUsageFilter` (`src/ShipLean.WebApi/Features/Mcp/Usage/ToolUsageFilter.cs`) wraps every tool call. It looks the tool up in `ToolUsageMap` and emits one event with the agent as actor, the outcome, the error code and the duration. A tool with no entry emits nothing. A canceled call has outcome `cancelled`.
2. **Web actions.** `UsageActionFilter` (`src/ShipLean.WebApi/Features/Usage/UsageActionFilter.cs`) is a global MVC action filter. It looks `Controller.Action` up in `ActionUsageMap`, whose entries are `Track` (the filter emits the event), `SelfEmitted` (the action emits its own) or `Untracked` (with a reason). Anonymous requests emit nothing.
3. **Direct `Track` calls**, only where neither filter can see the fact: system events (`agent_session.*`, `import.*`, `webhook.received`), `screen.viewed` (`ScreenViews`), and the self-emitted web actions, which use `SelfEmittedUsage.TrackOk` (`src/ShipLean.WebApi/Infrastructure/SelfEmittedUsage.cs`).

**The project stamp.** `UsageStampingProjectAccess` (`src/ShipLean.Application/Identity/UsageStampingProjectAccess.cs`) decorates `IProjectAccess`. Every project-scoped command already calls `RequireAsync`, so after a successful check it tells `IUsageScope` which project the request touched. The filters read `IUsageScope.ProjectId` (set only when exactly one distinct project was touched) and `ProjectCount`. Neither filter parses routes or arguments. A refused check throws before the stamp, so a project the caller cannot see is never stamped. `IUsageScope` does nothing outside a plain HTTP request.

**Events that carry no project:**

- `search.performed`, `projects.listed`, `auth.*`, `instance.*`, `profile.*`, `agent.connected`, `agent.consent_denied` and `agent.revoked` touch no single project. (`project.created` and `project.joined` run no access check, so they are self-emitted with the project's id and do carry it.)
- Any event whose request touched several projects (the id is left out, `project_count` is above 1) or none.

## Delivery

`IUsageEvents.Track` never blocks and never throws. `UsageQueue` (`src/ShipLean.Application/Features/Usage/UsageQueue.cs`) is a bounded in-memory queue; `UsageDispatcher` (`src/ShipLean.Application/Features/Usage/UsageDispatcher.cs`) is the only reader.

- The queue holds 10,000 events. When it is full, events are dropped and counted on `shiplean.usage.dropped`.
- A batch opens when an event arrives and is flushed after 2 s, or at 100 events. The dispatcher does not run a timer while the queue is empty.
- Settings are read when events arrive and cached for 30 s, so a change in the Analytics tab applies within about 30 s.
- A failed send is retried once after 5 s, then the batch is dropped. `shiplean.analytics.sent` and `shiplean.analytics.failed` count events, tagged by `provider`. A warning is logged at most once a minute per provider; it never contains the site key.
- On shutdown the dispatcher tries to send what is queued for at most 5 seconds; anything not sent by then is lost.
- Nothing is persisted. A restart loses the queue.

The dispatcher maps each `UsageEvent` to an `AnalyticsEvent` (`UsageEventMapper`) and hands the batch to the sink of the configured provider (`IAnalyticsSink`: `UmamiSink`, `PostHogSink`). A sink throws `AnalyticsSendException` on any failure.

Web vitals do not pass through this queue, dispatcher or sink interface. They have their own, described in [Web vitals](#web-vitals).

### Standard properties

Every event carries these (a key is left out when its value is null). The constants are in `AnalyticsProps` (`src/ShipLean.Contracts/Analytics/AnalyticsProps.cs`).

| Property | Meaning |
|---|---|
| `surface`, `actor_kind` | `web` / `mcp` / `system` / `app`; `user` / `agent` / `system` |
| `user_id` | the user (for an agent, the user it acts for) |
| `agent_id`, `agent_name`, `agent_host`, `agent_verified` | agent actors only; name and host are client-supplied and cut to 64 characters |
| `project_id`, `project_key`, `project_count` | see above |
| `sprints_enabled` | `true` or `false`: whether the event's project has sprints on. On every event with a `project_id`, from every surface; left out when there is no project or the setting could not be read. It is read when the event is delivered and cached for 30 s (`SprintsSettingLookup`). A read that fails or takes more than 2 s uses the last value read, and leaves the property out when there is none. The events that record a settings change (`sprints.setting_changed`, `project.settings_changed`, `project_settings.mcp_update_called`) read it again, so they carry the new value. On `project.created` it is how the project started |
| `outcome`, `error_code` | `ok` / `error` / `cancelled`; the `ApiException` code on error |
| `duration_ms`, `source` | `source` is `tool:<name>`, `api:<Controller>.<Action>`, `screen` or `system:<Class>` |
| `shiplean_version`, `instance_host` | this build and this instance |

Extra properties are the keys in `UsageProps` (`video_kind` (`itemVideo`, `sprintDemo` or `featureDemo`) on `item_video.youtube_deleted` and `item_video.youtube_visibility_changed`, `screen`, `board`, `provider`, `count`, `connection_type` (`linear-compatible` or `cursor-cloud`) on `instance.agent_connection_created`, `attachment_kind` (`video` on `attachment.viewed` from the video page, `html` from the HTML page), `column`, `direction`, `mode` (the backlog mode on a backlog screen's `screen.viewed`), `viewport`, `agent_name` on `agent.connected` and `agent.consent_denied`, `analytics` (`read`, `unreachable`, `notSetUp` or `notReported`) on `sprint_demo.delivered` and `feature_demo.delivered`, `method` on `work_item.moved` and `auth.signed_in`, `trigger` (`scheduled` or `manual`) on `backup.run_finished`, `provider` (`plaud`, `scribeworks` or `other`) on `meeting.source_set`, `reason` (`app_sign_out`, `web_sign_out`, `expired`, `stamp_changed` or `user_disabled`) on `device_session.ended`, `answer_kind` (`recommended`, `alternative` or `own`) on `decision.changed`, `from` (`feature` or `link`) on `timeline.opened`, `health` (`onTrack`, `atRisk`, `blocked`, `none` or `any`) on `board.health_filtered`, `level` (`features`, `stories` or `epics`) on `board.filter_opened`, `board.tag_filtered` and `board.tags_displayed`, `from` (`menu` or `card`) on `board.tag_filtered`, and `rail`, `longest`, `chart` or `mostTokens` on `inspection_metrics.task_opened`, `view` (`overview`, `leadtime`, `period`, `quality`, `cost` or `json`) on `inspection_metrics.viewed`, `period` (`finished` or `running`, never a sprint id) on `inspection_metrics.period_opened`, `zone_source` (`browser` or `profile`) on `profile.time_zone_set` (not `source`: that standard property is the action name and would win), `sheet` (`theme` or `unthemed`) on `retro.theme_sheet_opened`, `prompt` (a built-in prompt's camelCase key: `issueProposal`, `work`, `design`, `guide`, `planReviewer`, `lead`, `brief`, `report`, `codeReviewer`, `fix`, `retro`, `retroAnalysis`, `sprintDemo` or `featureDemo`) on the `prompt.*` events and on `prompts.search_picked`, `item_type` (the item's type) on `get_work_item`'s event, `thumbnail` and `playlist` (bool) on a published `item_video.youtube_sent`, `thumbnail` also on a published `sprint_demo.youtube_sent` and `feature_demo.youtube_sent`, `enabled` (bool) on `board.tags_displayed` (what the Display tags checkbox became), `meetings.setting_changed`, `rituals.setting_changed`, `findings.setting_changed`, `sprints.setting_changed`, `design.setting_changed`, `design_review.setting_changed` and the web's `attachment.mockup_marked` and `attachment.design_marked`, `to` (`points` or `tokens`) on `estimate_unit.setting_changed`, `recorded` (`decision`, `question` or `none`) on `design_review.answer_confirmed`, `by_uploader` (bool) on `design_review.comment_added`, `resolved_by_agent` (bool) on `design_review.comment_reopened`, `screen_mockup` (bool) on the web's `attachment.added` (`true` when the file was uploaded as a screen mock-up), `end_reason` (`completed`, `canceled`, `deliveryFailed`, `agentError`, `proposalWithoutIssue`, `capacity` or `unknown`; `capacity` is a Cursor delivery refused because the pool or the team limit was full, whether the first create or a follow-up run, and it is never retried by itself; set it next to the sessions started on the same connection to see how often agents hit the ceiling) and `agent_mode` (`implement`, `propose`, `demo`, `design` or `ritual`) on `agent_session.finished`, `trigger` (`schedule` or `manual`) and `reason` (a skipped or blocked run's reason in camelCase) on `ritual.run_started`, `input` (`payload` or `inline`) on the events of the six tools that take a `payload`: `capture_plan`, `capture_work`, `break_down`, `attach_markdown`, `refine_work_item` and `create_feature`, set when the call's arguments came by a payload from `create_payload_upload`; other tools' events don't carry it), `automation_outcome` and `chain_depth` on `automation.finished`, `has_files` (true or false: the saved version has files) on `prompt.saved`, and `took_in` (true or false: the save was ticked as having taken in the ShipLean update) on `prompt.saved`, only when the version the text started from had an update waiting. A standard property wins over an extra one with the same key. A command adds an extra property to its web action's event with `IUsageScope.AddProperty(UsageProps.X, value)`; `UsageActionFilter` records the action's `board`, then what the command added, then `viewport`. Never parse the route or the action's arguments for one.

**Viewport.** The SPA's platform host (`webPlatform.ts`) adds `X-ShipLean-Viewport` to every API request (`ViewportHeader`, `src/ShipLean.Contracts/ViewportHeader.cs`), with the window's width class at send time: `phone`, `tablet` or `desktop` (`UsageViewports`). The three web seams (`UsageActionFilter`, `ScreenViews`, `SelfEmittedUsage.TrackOk`) read it through `IUsageScope.Viewport` and stamp it as `viewport`. A missing header or any other value (including another case, such as `Phone`) leaves the key out; there is no default. MCP and system events never carry it, and neither do top-level browser navigations, which are not API calls (no header is sent): a Google or proxy sign-in made by navigation records `auth.signed_in` without a viewport, while a sign-in recorded on an API request (a password sign-in, or a proxy re-sign-in on an `/api` call after the cookie lapses) has one.

The distinct id of an actor is `user:<guid>`, `agent:<authorizationId>` (`agent:gw-<userId>` for the gateway) or `system`. Person properties (`kind`, `user_id`, `agent_*`) go to the provider as an identify (Umami) or `$set` (PostHog). `name` and `email` are added for users only when the instance's **Send people's names** toggle is on, which is off by default.

### The rules for properties

- **No free text, ever.** Never put a title, description, comment, search query, attachment name, project name, state name or user-typed URL into an event. Values are ids, catalogue names, enum-like strings, numbers and booleans. The only places a name can leave the server are the people's names above and `agent_name` / `agent_host`, which identify a client, not content.
- **Downloads are not streams.** A ranged request (any `Range` header) to a download counts nothing, because a media element always sends ranges and a playing stream would otherwise count once per chunk. A video page open counts once, from `AttachmentVideo.View`; the Download button and other files send no range and count once each. A video or HTML page's failed Markdown read (and an HTML page's failed video read) is still an `attachment.viewed` with outcome `error`, so count `outcome=ok` and read `attachment_kind`. `Attachments.Download` is self-emitted after the file is opened, so a download that fails (not found, cancelled) emits nothing, where it used to emit `attachment.viewed` with outcome `error` or `cancelled`; it takes its surface from the signed-in user like a tracked action, so a phone-app download is `app` to tell page opens from downloads.
- **Demo asset downloads** follow the same rule: `project_demo.asset_downloaded` counts a file fetched through a download link once, and a ranged request counts nothing. Its `asset_kind` property (`UsageProps.AssetKind`) is the asset's kind only: a person types an asset's name, file name and notes, so none of them is ever a property.
- Property keys come from `UsageProps` and `AnalyticsProps`, never literals. Values are `string` (200 characters at most), `long`, `double` or `bool`.
- Never let analytics slow or fail a request: no `await` on delivery in a request path, no exception escapes `Track`.
- Never log a site key in full (the last 4 characters at most).

## Providers

| | Umami | PostHog |
|---|---|---|
| Endpoint | `POST {host}/api/batch` | `POST {host}/batch/` |
| Site key | the website ID (a GUID) | the project API key (`phc_...`) |
| Actor | `id` on each item; `tag` is the actor kind | `distinct_id`; `$set` carries the person on an actor's first event and when it changes |
| Project | in the URL path `/p/{project_key or _}/{surface}/{name with . as /}`, and as a property | as a property, and `$groups.project` |
| Batches | at most 500 items per request; at most 50 properties per item, strings cut to 500 characters | one request per dispatcher batch |

For each `screen.viewed` custom event, Umami also receives a page view at `/p/<project-key>/<screen>` (or `/p/_/<screen>` without a project), so its Pages report shows screen views by project. Page views start from deployment and do not backfill past events.

Umami only filters on event properties on its Events page, which is why the project goes into the URL path and the actor kind into `tag`: both can be filtered in every Umami report. PostHog group analytics is a paid add-on, so the project also goes as a plain property.

**Umami must run with `DISABLE_BOT_CHECK=1`.** Every request comes from a server, and by default Umami excludes what it takes for bots. Umami also requires a `User-Agent` header on `/api/batch`; ShipLean sends `ShipLean/{version}`. Umami accepts a `payload.timestamp`, but ShipLean does not send one, so events are dated on arrival and a delayed or retried batch is dated when it lands.

Sources: [Umami: sending stats](https://docs.umami.is/docs/api/sending-stats) (`/api/batch` takes a JSON array, requires a `User-Agent`), [Umami environment variables](https://docs.umami.is/docs/environment-variables) (`DISABLE_BOT_CHECK`), [PostHog capture API](https://posthog.com/docs/api/capture) (`/batch/`, `api_key`, `batch`, `historical_migration`), [Umami: performance](https://docs.umami.is/docs/performance) (the Performance tab), [PostHog: web vitals](https://posthog.com/docs/product-analytics/web-vitals).

## Web vitals

Web vitals are the Core Web Vitals of each signed-in person's browser. The browser measures them with the `web-vitals` library and posts them to ShipLean, and ShipLean forwards them to the configured provider. Umami's Performance tab shows them. For PostHog, ShipLean sends a `$web_vitals` event with `$web_vitals_LCP_value`, `$web_vitals_INP_value`, `$web_vitals_CLS_value` and `$web_vitals_FCP_value`. Whether PostHog's Web Vitals tab shows them is not yet confirmed. They do not go to OpenTelemetry or Grafana.

### The switch

Instance settings → Analytics has a **Send web vitals** switch, off by default. Readings are sent only when a provider (Umami or PostHog) is selected, the switch is on, and the person is signed in. The sign-in page is not measured.

The browser asks the server once per page load whether to measure, so turning the switch off applies to the next page load. The server also stops forwarding within about 30 seconds. With provider none, the switch keeps its value but web vitals are off.

### What is sent, and to whom

| Metric | Umami | PostHog |
| --- | --- | --- |
| LCP, INP, CLS | Yes | Yes |
| FCP | Yes | Yes |
| TTFB | Yes | No. PostHog's web vitals have no TTFB, so ShipLean drops it. |

A reading names a screen, not a project. Each reading is sent as the path `/web/{screen}`, and its title is the screen id. ShipLean never sends a real URL, a query string, a work item key or the page title, because a title can hold a work item's name.

### What leaves the instance

- The person's id, as `user:<guid>`, the same id that usage events use.
- The browser's user agent, cut to 512 characters.
- The screen size, such as `1920x1080`.
- The screen id, such as `taskboard`.
- The navigation kind: `hard` for a page load, `soft` for a change of screen inside the app.
- The metric values.

Also sent: the instance's host name (Umami's `hostname`; PostHog's `$host` and `$current_url`, left out when the host is empty), the browser, operating system and device type derived from the user agent (`$browser`, `$os` and `$device_type` on PostHog), and the library name `$lib`. Never the visitor's IP address. No name or email is sent with web vitals.

### First load and in-app navigation

LCP, INP and CLS are reported for in-app navigation as well as the first load. Firefox and Safari ignore this and report the first load only. Each metric is counted at most once per navigation: a later value for the same navigation and metric is ignored, so INP and CLS are never counted twice.

Umami's Performance tab has no field for navigation kind, so its numbers mix first loads with in-app navigation. Umami does not receive the `navigation` value. PostHog receives it as the `navigation` property.

### Why web vitals have their own pipeline

Web vitals are lossy by design. A reading that cannot be sent is dropped, not retried. The queue holds 2,000 readings. When it is full, new readings are dropped and counted on `shiplean.web_vitals.dropped`.

They are kept apart from usage events because Umami rejects out-of-range values one item at a time, but fails the whole batch when any item is bad. One bad reading in a batch shared with usage events would lose those events and send the good ones again on retry. A metric outside its range is therefore dropped from its own reading and counted on `shiplean.web_vitals.discarded`. The ranges are 0 to 60,000 for LCP, INP, FCP and TTFB, and 0 to 100 for CLS. A reading with no metric left is dropped without an error.

### Where to see them

- **Umami:** the website's **Performance** tab. Pick a metric card to focus the chart. Switch between p50, p75 and p95, and break the metric down by page and by device or browser.
- **PostHog:** ShipLean sends `navigation` and `screen` as event properties on each `$web_vitals` event. Whether the Web Vitals tab under Web Analytics shows them is not yet confirmed.

### Counters

Web vitals use their own counters, which are ordinary ShipLean meter counters, like `shiplean.analytics.sent`:

- `shiplean.web_vitals.sent` counts samples sent to the provider.
- `shiplean.web_vitals.failed` counts samples whose send failed.
- `shiplean.web_vitals.dropped` counts samples dropped because the queue was full.
- `shiplean.web_vitals.discarded` counts single metrics outside their range.

A high `dropped` or `failed` count means readings are missing from the provider.

An ad blocker that blocks the browser module stops web vitals. Nothing is measured.

## Settings

Stored on `instance_settings` (`analytics_provider`, `analytics_host`, `analytics_site_key`, `analytics_send_names`, `analytics_web_vitals`), edited in Instance settings → Analytics by an instance admin through `GET` and `PUT api/instance/analytics`. The host must be an absolute `http` or `https` address with no query, fragment or credentials. An Umami site key is a GUID; a PostHog key starts with `phc_`. Provider `none` clears host and key.

**Send test event** calls `POST api/instance/analytics/test`. It sends one `analytics.test` event straight to the sink, with a 10 s timeout, and reports `ok` and a message. It does not go through the queue, and `analytics.test` is not in `UsageEventNames`.

## Add a tracked action

1. **Name the event.** If an existing name fits (the same action on the other surface), reuse it. Otherwise add a `public const string` to `UsageEventNames` (`src/ShipLean.Contracts/Usage/UsageEventNames.cs`): `area.verb_past`, lowercase with underscores, matching `^[a-z]+(_[a-z]+)*\.[a-z]+(_[a-z]+)*$`, at most 50 characters. `All` is built by reflection, so nothing else lists it.
2. **Map it.**
   - A new MCP tool: add `["tool_name"] = UsageEventNames.X` to `ToolUsageMap` (`src/ShipLean.WebApi/Features/Mcp/Usage/ToolUsageMap.cs`).
   - A new controller action: add it to `ActionUsageMap` (`src/ShipLean.WebApi/Features/Usage/ActionUsageMap.cs`), keyed `Controller.Action` without the `Controller` suffix. Use `ActionUsage.Track(name)` (add `board:` only for `work_item.moved`), `ActionUsage.SelfEmitted` if the action tracks itself, or `ActionUsage.Untracked("reason")`.
   - A self-emitted action: mark it `ActionUsage.SelfEmitted` and call `SelfEmittedUsage.TrackOk` (`src/ShipLean.WebApi/Infrastructure/SelfEmittedUsage.cs`) from the action.
   - A system event: call `IUsageEvents.Track` where the thing happens, with `UsageSurface.System` and `UsageActor.System`. `AgentTrigger` (`src/ShipLean.Application/Features/AgentDispatch/AgentTrigger.cs`) is the example.
3. **Keep the project stamp working.** A project-scoped command must call `IProjectAccess.RequireAsync` (it does already, by the access rule in `docs/auth.md`). Nothing else is needed for the project to appear.
4. **Add extra properties only from `UsageProps`.** A new key is a contract change: add the constant, and see the rules above. The `UsageEvent` constructor throws `ArgumentException` in the caller for an unknown event name, an extra key that is not in `UsageProps`, or a value of the wrong type (a string of at most 200 characters, `long`, `int`, `double` or `bool`; `int` is accepted).
5. **Test it** (below), and update the event catalogue table in this file in the same change.

**What the coverage tests enforce** (`src/ShipLean.UnitTest/Usage/`):

- `ActionUsageMapTests`: every public controller action is in the map; every `Track` name is in `UsageEventNames`; every `Untracked` entry has a reason; no key points at an action that no longer exists.
- `ToolUsageMapTests`: every `[McpServerTool]` is in the map; every mapped name is in the catalogue; no entry names a tool that no longer exists.
- `UsageEventNamesTests`: names match the pattern, fit 50 characters and are unique.
- `ScreenIdsTests`: `ScreenIds.All` matches the route ids in `src/ShipLean.Client/src/routes.ts`. A new client route needs a new entry in `ScreenIds` (`src/ShipLean.Contracts/Usage/ScreenIds.cs`).

A new tool or action with no mapping fails a unit test, not the build. A catalogue name that nothing emits does not: check it yourself.

## Test it

The test host replaces `IUsageEvents` with `RecordingUsageEvents` (`src/ShipLean.TestSupport/Usage/RecordingUsageEvents.cs`) for every fixture. Get it with `(RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>()`, so tests read what was tracked and never touch the queue or a provider.

- `Events` is a snapshot, `Clear()` empties it, and `WaitForAsync(predicate, timeout)` completes on a signal when a matching event arrives (or already has). `ApiFixture` shares one host across a fixture's tests, so call `Clear()` in a `[SetUp]`.
- Assert the fields that matter: `Name`, `Surface`, `Actor`, `ProjectId`, `ProjectCount`, `Outcome`, `ErrorCode`, `Source`, `Properties`. Make a negative test (an untracked action emits nothing) fail against the obvious wrong implementation.
- Examples: `src/ShipLean.WebApi.Tests/Usage/Web/UsageWebTests.cs` (web actions) and `src/ShipLean.WebApi.Tests/Usage/Mcp/ToolUsageTests.cs` (tools).

To test delivery, opt into the real pipeline: in `ConfigureTestServices` call `UsageServices.Register(services)`, register a `TimeProvider` and an `IAnalyticsSettingsReader` (use `FixedAnalyticsSettingsReader`, `src/ShipLean.TestSupport/Usage/FixedAnalyticsSettingsReader.cs`, and set its `Target`), and replace the sinks with `RecordingAnalyticsSink` (`FailWith`, `Calls`, `Events`). Sink tests use `AnalyticsSinkStubHandler` (`Respond`, `Requests`) as the `HttpMessageHandler`. See `src/ShipLean.WebApi.Tests/Usage/Delivery/UsageDispatcherTests.cs` and the sink tests under `src/ShipLean.WebApi.Tests/Analytics/`.

## Run against a local Umami

Umami ships a Docker Compose file with the app and a PostgreSQL database ([install guide](https://docs.umami.is/docs/install), [compose file](https://github.com/umami-software/umami/blob/master/docker-compose.yml)). Take it, add `DISABLE_BOT_CHECK: "1"` to the `umami` service's `environment`, set your own `APP_SECRET`, and start it:

```
docker compose up -d
```

1. Open <http://localhost:3000> and sign in (`admin` / `umami` on a fresh install; change it).
2. Settings → Websites → add a website, and copy its Website ID.
3. Start ShipLean (`dotnet run --project src/ShipLean.LocalHost -- --database shiplean_analytics --port 0`, then wait for `SHIPLEAN_LOCAL_URL=`), sign in as an instance admin, and open Instance settings → Analytics.
4. Pick Umami, host `http://localhost:3000`, site key the Website ID. Save, then **Send test event**. It should appear on the website's Events page within seconds.
5. Do something in the app. Events arrive about 2 s after a batch opens. Use the Events page, and filter by the URL path or by tag to see one project or one kind of actor.

If the ShipLean process runs in a container, `localhost` is the container: use the Umami container's name or `host.docker.internal`.

## Event catalogue

A copy of the current maps. `UsageEventNames` and the two maps are the source of truth.

| Event | MCP tools | Web actions (`Controller.Action`), self-emitted and system |
|---|---|---|
| `auth.signed_in` |  | self-emitted: Auth.Login, ProxySignInHandler, GoogleSignInEvents; `method` (`SignInMethods`): `password`, `proxy` or `google`, set by the server on each path |
| `auth.signed_out` |  | `Auth.Logout` |
| `auth.password_changed` |  | `Auth.ChangePassword` |
| `auth.other_sessions_signed_out` |  | `Auth.SignOutOthers` |
| `device_session.created` |  | self-emitted: DeviceSignIn.Exchange |
| `device_session.ended` (`reason`: `app_sign_out`, `web_sign_out`, `expired`, `stamp_changed`, `user_disabled`) |  | self-emitted: DeviceSessions.Current (`app_sign_out`), DeviceSessions.Revoke (`web_sign_out`) |
| `agent.connected` |  | self-emitted: Consent.Decide (allow) |
| `agent.consent_denied` |  | self-emitted: Consent.Decide (deny) |
| `agent.revoked` |  | `ConnectedAgents.Revoke` |
| `agent_session.started` |  | `AgentSession.Start` |
| `agent_session.stopped` |  | `AgentSession.Stop` |
| `agent_session.opened` |  | system: AgentTrigger |
| `agent_session.finished` (`end_reason`: one of `AgentEndReasons`; `agent_mode`: `implement`, `propose`, `demo`, `design` or `ritual`; terminal sessions only, never stale) |  | system: AgentSessionNotifier |
| `automation.finished` |  | system: AutomationSettler, AutomationStarter, AutomationSweeper (properties `automation_outcome`, `chain_depth`), see [State lock, weekly](#state-lock-weekly) |
| `agent_session.viewed` | `get_agent_session` |  |
| `agent_session.run_log_uploaded` |  | the agent-log upload route (`POST api/uploads/agent-log`) |
| `project.created` |  | self-emitted: ProjectCreation.Create; property `sprints_enabled` (bool): whether the project started with sprints on |
| `project.joined` |  | self-emitted: Instance.Join |
| `project.left` |  | `ProjectSettings.Leave` |
| `project.settings_changed` |  | `ProjectSettings.Put` |
| `project.forecast_changed` |  | `Forecast.PutOverride` |
| `projects.listed` | `list_projects` |  |
| `work_item.created` | `create_feature` | `WorkItems.Create` |
| `work.captured` | `capture_work` |  |
| `work_item.broken_down` | `break_down` |  |
| `work_item.viewed` | `get_work_item` | `ProjectWorkItems.ByKey` |
| `description.ticket_opened` |  | self-emitted: ProjectUsage.DescriptionTicketOpened (a same-project ticket key opened from a story or task description; no key and no text) |
| `work_item.updated` | `refine_work_item` | `WorkItems.Patch` |
| `feature.goal_saved` |  | `WorkItems.Patch`, when the save set a Feature's goal |
| `feature.measure_saved` |  | `WorkItems.Patch`, when the save set a Feature's measure |
| `feature.measure_result_saved` |  | `WorkItems.Patch`, when the save set or changed the measure's result |
| `work_item.status_set` | `set_status` |  |
| `work_item.status_confirmed` |  | `WorkItemStatus.Confirm` |
| `work_item.progress_updated` | `update_progress` |  |
| `work_item.moved` |  | `BoardView.Move`, `FeatureBoard.Move`, `NoFeatureBoard.Move`, `Taskboard.Move`; `method` (`MoveMethods`) when the request sends one: `drag`, `touch-drag`, `keyboard`, `sheet` or `pick-up`. A request without one records no `method`; an unknown one is a validation error (field `method`) and moves nothing |
| `work_item.moved_to_sprint` | `move_to_sprint` |  |
| `work_item.reordered` | `reorder` | `WorkItems.Reorder` |
| `work_item.removed` |  | `WorkItems.Remove` |
| `task.picked_up` | `pick_up` |  |
| `task.handed_back` | `hand_back` |  |
| `task.reported` | `report_task` |  |
| `pickup.listed` | `find_work_to_pick_up` |  |
| `brief.viewed` | `get_brief` |  |
| `plan.captured` | `capture_plan` |  |
| `plan.status_viewed` | `plan_status` |  |
| `planning_guide.viewed` | `planning_guide` |  |
| `feature.progress_viewed` | `feature_progress` |  |
| `backlog.reviewed` | `review_backlog` |  |
| `backlog.bulk_written` |  | `BacklogWrites.Bulk` |
| `backlog.items_added` |  | `BacklogWrites.Add` |
| `backlog.sorted` |  | self-emitted: ProjectUsage.BacklogSort (a column title clicked in list mode; `screen`, `column`, `direction` asc/desc/off) |
| `timeline.opened` |  | self-emitted: ProjectUsage.TimelineOpened (a Feature timeline opened; `from` feature/link) |
| `timeline.bar_selected` |  | self-emitted: ProjectUsage.TimelineBarSelected (a bar selected on a Feature timeline) |
| `feature.timeline_viewed` | `feature_timeline` |  |
| `review.logged` | `log_review` |  |
| `inspection_metrics.viewed` |  | self-emitted: ProjectUsage.InspectionMetricsViewed (an Inspection view shown; `view` overview/leadtime/period/quality/cost/json) |
| `inspection_metrics.period_opened` |  | self-emitted: ProjectUsage.InspectionMetricsPeriodOpened (a sprint opened on Inspection; `period` finished/running) |
| `inspection_metrics.task_opened` |  | self-emitted: ProjectUsage.InspectionMetricsTaskOpened (a task opened on Inspection; `from` rail/longest/chart/mostTokens) |
| `prompts.opened` |  | self-emitted: ProjectUsage.PromptsOpened (the Ways of working page opened; once per arrival) |
| `prompt.customize_opened` |  | self-emitted: ProjectUsage.PromptCustomizeOpened (Customize pressed on a prompt; `prompt`) |
| `prompts.search_picked` |  | self-emitted: ProjectUsage.PromptsSearchPicked (a prompt opened from the Ways of working header search, by click or Enter; `prompt`). It is counted before the unsaved-edits check, so a pick that ends in Keep editing still counts (SHIP-2294 D1) |
| `prompt.saved` |  | self-emitted: ProjectPrompts.SaveVersion when the version's source is not `builtInUpdate` (`prompt`, `has_files`, and `took_in` when an update was waiting) |
| `prompt.update_applied` |  | self-emitted: ProjectPrompts.SaveVersion when the source is `builtInUpdate`, a built-in change merged into a custom version (`prompt`) |
| `prompt.built_in_used` |  | `ProjectPrompts.UseBuiltIn` (`prompt`) |
| `prompt.version_restored` |  | `ProjectPrompts.UseVersion` (an earlier version put back in use; `prompt`) |
| `prompt.update_kept` |  | `ProjectPrompts.KeepMine` (a built-in change declined, the project's own text kept; `prompt`); also self-emitted by `keep_prompt` with surface `mcp` |
| `prompts.mcp_read` | `prompts` |  |
| `prompt.file_opened` | `prompt_file` | (no extra properties: it does not say which prompt or file) |
| `prompt.mcp_save_called` | `save_prompt` | (preview and apply; an applied save also self-emits `prompt.saved` with `prompt`, `has_files`, `took_in` when an update was waiting, and surface `mcp`) |
| `prompt.mcp_version_used` | `use_prompt_version` | (an applied move also self-emits `prompt.built_in_used` or `prompt.version_restored` with `prompt` and surface `mcp`) |
| `prompt.mcp_keep_called` | `keep_prompt` | (a keep that succeeds also self-emits `prompt.update_kept` with `prompt` and surface `mcp`) |
| `project_settings.mcp_read` | `project_settings` |  |
| `project_settings.mcp_update_called` | `update_project_settings` | (preview and apply; an applied change also self-emits its section's event with surface `mcp`: `project.settings_changed`, `issue_intake.settings_changed`, `project_demo.settings_changed` or `project_demo.brand_changed`) |
| `project_youtube.mcp_check_called` | `check_youtube_channel` | (preview and apply; a check that ran also self-emits `project_youtube.changed` with surface `mcp`) |
| `item_video.publish_called` | `publish_video` | (preview and apply) |
| `item_video.delete_called` | `delete_video` | (preview and apply) |
| `item_video.visibility_called` | `set_video_visibility` | (preview and apply) |
| `inspection_metrics.tool_read` | `inspection_metrics` |  |
| `inspection_metrics.commit_times_backfilled` | `backfill_commit_times` (temporary) |  |
| `findings.guide_read` | `findings_guide` | read against `findings.report_read` over the same weeks |
| `findings.report_read` | `findings_report` |  |
| `changes.viewed` | `whats_changed_since` |  |
| `search.performed` | `search` | `Search.Get` |
| `comment.added` | `comment` | `WorkItemComments.Add` |
| `comment.edited` |  | `Comments.Edit` |
| `comment.superseded` |  | `Comments.Supersede` |
| `comment.archived` |  | `Comments.Archive` |
| `attachment.added` | `attach_markdown`, `attach_file` | `WorkItemAttachments.Upload` (from SHIP-2473 it carries `screen_mockup` on the web) |
| `attachment.viewed` | `read_attachment` | `Attachments.Download` (self-emitted after a successful open, only without a `Range` header, with `attachment_kind`), `AttachmentMarkdown.View` (`attachment_kind`=`markdown`), `AttachmentVideo.View` (`attachment_kind`=`video`: a video page open, counted once), `AttachmentFrame.Open` (`attachment_kind`=`html`: an HTML page open, counted once) |
| `attachment.video_played` |  | `AttachmentVideo.Play` (the first play on a video page, once per page load) |
| `attachment.archived` |  | `Attachments.Archive` |
| `payload_upload.issued` | `create_payload_upload` |  |
| `link.added` | `link` | `WorkItemLinks.Add` |
| `link.state_reported` | `report_link_state` |  |
| `link_card.added` |  | `LinkCards.Add` |
| `link_card.edited` |  | `LinkCards.Edit` |
| `link_card.archived` |  | `LinkCards.Archive` |
| `link_card.refreshed` |  | `LinkCardsRefresh.Refresh` |
| `task_changes.viewed` |  | `TaskChanges.Page` |
| `task_commits.added` | `add_commits` | `TaskChanges.AddCommit` |
| `task_commits.queued` (`count`) |  | system: TaskCommits, when the code host is rate limiting and commits go into the commit queue |
| `task_commits.queue_resolved` (`reason`: `added`, `skipped`, `missing` or `unreadable`; `wait_seconds`) |  | system: CommitQueueWorker, once per queued commit |
| `code_comment.added` |  | `TaskChanges.AddComment` |
| `code_comment.replied` |  | `TaskChanges.ReplyToComment` |
| `code_comment.resolved` |  | `TaskChanges.ResolveComment` |
| `task_changes.approved` |  | `TaskChanges.Approve` |
| `task_changes.requested` |  | `TaskChanges.RequestChanges` |
| `sprint.created` | `create_sprint` | `ProjectSprints.Create` |
| `sprint.planned` | `plan_sprint` |  |
| `sprint.updated` |  | `Sprints.Update` |
| `sprint.deleted` |  | `Sprints.Delete` |
| `sprint.capacity_changed` |  | `SprintCapacity.Put` |
| `sprint.ended` | `end_sprint` |  |
| `sprint.rolled_over` |  | `SprintRollover.Apply` |
| `sprint.status_viewed` | `sprint_status` |  |
| `sprint.reviewed` | `sprint_review` |  |
| `sprint_demo.created` | `create_sprint_demo` | `SprintDemo.Create` |
| `sprint_demo.delivered` |  | system: `DemoDelivery`, one per delivered demo. `analytics` says whether the demo could read the project's analytics: `read`, `unreachable`, `notSetUp` or `notReported`. Read the share of deliveries per sprint with `read`, among those not `notSetUp`, next to `sprint_demo.created` over the same weeks |
| `sprint_demo.held_for_analysis` |  | system: SprintDemoGate, once when a demo asked for at close or with the button starts to wait for the sprint's retro analysis. Read it per week next to `sprint_demo.created` |
| `sprint_demo.youtube_sent` |  | system: DemoYouTubePublisher, one per send of a sprint demo, outcome `ok` when published and `error` when failed. Compare sends with `sprint_demo.delivered` over the same weeks. A published send carries `thumbnail` (true when YouTube has the demo's thumbnail): read the share of published sends per week with it, next to the same share on `item_video.youtube_sent` |
| `sprint_demo.youtube_retried` |  | `SprintDemo.RetryYouTube` |
| `feature_demo.created` | `create_feature_demo` | `FeatureDemo.Create`. Read it per week next to `sprint_demo.created`, and per Feature finished in the same weeks by projects with sprints off |
| `feature_demo.listed` | `list_feature_demos` |  | Read it per week next to `feature_demo.created`: whether agents that look for Features without a demo go on to make one |
| `feature_demo.held_for_analysis` |  | system: once when a Feature's demo starts to wait for its retro analysis. Read it per week next to `feature_demo.created` |
| `feature_demo.delivered` |  | system: `DemoDelivery`, one per delivered Feature demo, with `analytics` as on `sprint_demo.delivered`. Read deliveries per week next to `feature_demo.created` over the same weeks |
| `feature_demo.youtube_sent` |  | system: DemoYouTubePublisher, as `sprint_demo.youtube_sent` for a Feature demo. Compare sends with `feature_demo.delivered` over the same weeks |
| `feature_demo.youtube_retried` |  | `FeatureDemo.RetryYouTube`. Read it per week next to `feature_demo.delivered` |
| `item_video.youtube_retried` |  | `AttachmentYouTube.Retry` |
| `item_video.youtube_sent` |  | system: ItemVideoYouTubePublisher, one per send, outcome `ok` when published and `error` when failed. Compare sends with `item_video.publish_called` and with `sprint_demo.created` over the same weeks. A published send carries `thumbnail` and `playlist` (true when the custom thumbnail, or the playlist, stuck): read the share of published sends per week with each, before and after SHIP-2485, and the `thumbnail` false share among videos that asked for one as YouTube's refusal rate |
| `item_video.youtube_deleted` |  | `delete_video` (self-emitted, surface `mcp`): one per applied call that set out to reach YouTube (the plan matched and the video was picked), outcome `ok` or `error`, with `video_kind` (`itemVideo`, `sprintDemo` or `featureDemo`; a replaced demo counts as its demo). A token Google refuses is an `error`, and so is any other failure except a cancelled call. Compare deletes per week with `item_video.youtube_sent` (outcome `ok`) over the same weeks |
| `item_video.youtube_visibility_changed` |  | `set_video_visibility` (self-emitted, surface `mcp`): one per applied call that set out to reach YouTube (the plan matched and the video was picked), outcome `ok` or `error`, with `video_kind` (`itemVideo`, `sprintDemo` or `featureDemo`; a replaced demo counts as its demo). A token Google refuses is an `error`, and so is any other failure except a cancelled call. Compare changes per week with `item_video.youtube_sent` over the same weeks |
| `project_demo.settings_changed` |  | `ProjectDemoSettings.Put` |
| `issue_intake.settings_changed` |  | `IssueIntakeSettings.Put` |
| `project_demo.brand_changed` |  | `DemoBrand.ReplaceLogo`, `DemoBrand.RemoveLogo`, `DemoBrand.PutTokens` |
| `project_demo.asset_changed` |  | `DemoAssets.Add`, `DemoAssets.Edit`, `DemoAssets.Remove`, `DemoAssets.Restore` (the page's four writes on a project's demo assets) |
| `project_demo.assets_listed` | `demo_assets` |  |
| `project_demo.asset_mcp_save_called` | `save_demo_asset` | read next to `project_demo.asset_changed` over the same weeks: an agent's saves against the page's |
| `project_demo.asset_downloaded` |  | self-emitted by the download link route `DemoAssetDownload.Download` after a successful open, only without a `Range` header, with `asset_kind` (`music`, `voice`, `logo`, `image`, `font`, `clip` or `other`; never the asset's name, file name or notes). Compare with `project_demo.assets_listed` over the same weeks: the share of lists an agent follows with a download. The page's own player and previews (`DemoAssets.Content`) and the upload link (`DemoAssetUpload.Upload`) count nothing |
| `project_youtube.changed` |  | `YouTube.Check`, `YouTube.Disconnect` |
| `board.settings_changed` |  | `BoardSettings.Put` |
| `board.filter_opened` |  | self-emitted: ProjectUsage.BoardFilterOpened (the board's Filter control opened: the sheet on a phone, the bar elsewhere; `level` is the board: `features`, `stories` or `epics`) |
| `board.health_filtered` |  | self-emitted: ProjectUsage.BoardHealthFiltered (the Features board's Health filter changed; `health` is the choice, `none` = Not set, `any` = cleared, by the Health select set back to Any health or by Clear while a Health was set) |
| `board.tag_filtered` |  | self-emitted: ProjectUsage.BoardTagFiltered (a tag filter started on a board: the first tag or No tags turned on while none was; `level` is the board, `from` is `menu` (the Tags menu) or `card` (a click on a card's tag); adding a second tag, turning one off and clearing send nothing; never a tag's name or how many were picked) |
| `board.tags_displayed` |  | self-emitted: ProjectUsage.BoardTagsDisplayed (the Display tags checkbox of a board changed; `level` is the board, `enabled` is what the checkbox became) |
| `board.opened_from_item` |  | self-emitted: ProjectUsage.BoardOpenedFromItem (a link to a board on an Epic, Feature or Task boards page clicked; `from` is `epicFields` (an Epic's fields strip, to the Features board filtered to it), `featureFields` (a Feature's fields strip, to its task board), `featureStories` (the Task board link on a Feature's Stories and bugs heading) or `taskBoards` (a Feature's row on the Task boards page); never an item's key) |
| `retro.theme_sheet_opened` |  | self-emitted: ProjectUsage.RetroThemeSheetOpened (a sheet opened on the retro insights Themes tab at touch; `sheet` is `theme` for one theme's sheet or `unthemed` for the Unthemed sheet; once per opening, not per re-render) |
| `retro.point_added` | `log_retrospective` | `RetroPoints.Add` |
| `retro.listed` | `list_retrospectives` |  |
| `retro.searched` |  | `RetroSearch.Search` |
| `retro.point_archived` |  | `RetroPoints.Archive` |
| `retro.point_moved` |  | `RetroPoints.MoveTheme` |
| `retro.action_created` |  | `RetroActions.Create` |
| `retro.action_points_added` |  | `RetroActions.AddPoints` |
| `retro.action_updated` |  | `RetroActions.Update` |
| `retro.themes_merged` |  | `RetroThemeWrites.Merge`, `RetroMergeProposals.Merge` |
| `retro.theme_renamed` |  | `RetroThemeWrites.Rename` |
| `retro.point_not_needed` |  | `RetroDecisions.NotNeeded` |
| `retro.not_needed_undone` |  | `RetroDecisions.UndoNotNeeded` |
| `retro.merge_kept_apart` |  | `RetroMergeProposals.KeepApart` |
| `retro.actions_decided` | `decide_retro_actions` |  |
| `retro.merges_decided` | `decide_theme_merges` |  |
| `retro.points_exported` | `export_retro_points` |  |
| `retro.analysis_recorded` | `record_retro_analysis` |  |
| `retro.analysis_viewed` | `get_retro_analysis` |  |
| `decision.recorded` | `record_decisions` |  |
| `decision.answered` | `answer_decision` |  |
| `decision.confirmed` |  | self-emitted: `WorkItemDecisions.Confirm` (property `count` only) |
| `decision.changed` |  | self-emitted: `WorkItemDecisions.Change` (properties `answer_kind` and `count`, always 1) |
| `decision.withdrawn` |  | `WorkItemDecisions.Withdraw` |
| `decision.discussed` |  | `WorkItemDecisions.Discuss` |
| `question.asked` | `ask` |  |
| `question.answered` | `answer_question` | `WorkItemQuestions.Answer` |
| `question.withdrawn` |  | `WorkItemQuestions.Withdraw` |
| `retro.point_supported` |  | `RetroSupport.Support` |
| `retro.point_unsupported` |  | `RetroSupport.Withdraw` |
| `feature.digest_seen` |  | `FeatureDigest.MarkSeen` |
| `mention.seen` |  | `Mentions.Seen` |
| `mention.replied` |  | `Mentions.Reply` |
| `import.started` |  | `ImportJobs.Start` |
| `import.job_changed` |  | `ImportJobs.Rerun`, `ImportJobs.Retry`, `ImportJobs.Skip`, `ImportJobs.Stop` |
| `import.jira_connected` |  | `Jira.Put` |
| `import.completed` |  | system: ImportRunner |
| `import.failed` |  | system: ImportRunner |
| `webhook.received` |  | system: PullRequestWebhooks |
| `profile.updated` |  | `Profile.Update` |
| `profile.photo_changed` |  | `Profile.ReplacePhoto`, `Profile.RemovePhoto` |
| `profile.time_zone_set` |  | `Profile.SetTimeZone` (self-emitted, only when the stored zone changed) |
| `instance.settings_changed` |  | `Instance.PutSettings` |
| `instance.integrations_changed` |  | `Integrations.Put` |
| `instance.analytics_changed` |  | `Analytics.Put` |
| `instance.agent_connection_created` |  | `AgentConnections.Create` (property `connection_type`: `linear-compatible` or `cursor-cloud`; read the two counts per week to compare Cursor adds with relay adds) |
| `instance.agent_connection_changed` |  | `AgentConnections.Update`, `AgentConnections.Archive`, `AgentConnections.RegenerateSecret`, `AgentConnections.RegenerateToken` |
| `instance.agent_connection_tested` |  | Test connection (`POST api/instance/agent-connections/{id}/test`) |
| `instance.agent_run_opened` |  | `AgentRuns.Get`: an instance admin opened a run on the Agents tab, or refreshed the open one; read it per week against `agent_session.viewed` (agents reading a session over MCP) and against the sessions that ended `failed` or `stale` in the same weeks |
| `instance.user_added` |  | `UsersAdmin.Add` |
| `instance.user_changed` |  | `UsersAdmin.ChangeEmail`, `UsersAdmin.IssueOneTimePassword`, `UsersAdmin.SetDisabled`, `UsersAdmin.SetInstanceAdmin`, `UsersAdmin.Unlock` |
| `instance.search_reindexed` |  | `SearchAdmin.Reindex` |
| `screen.viewed` |  | self-emitted: Usage.Screen |
| `backup.settings_saved` |  | `Backups.Put` |
| `backup.connection_tested` |  | `Backups.Test` |
| `backup.run_started` |  | `Backups.Run` |
| `backup.run_finished` |  | system: the backup job (properties `provider`, `trigger`: `scheduled` or `manual`) |
| `meeting.viewed` |  | from SHIP-2339: the `get_meeting` tool; read next to `meeting.added` in the same weeks |
| `meeting.added` |  | from SHIP-2339: Meetings.Add and the `add_meeting` tool; counts meetings added per project per week, read next to `work_item.created` in the same projects |
| `meeting.updated` |  | from SHIP-2339: Meetings.Update and the `update_meeting` tool, for any field change |
| `meetings.listed` | `list_meetings` | from SHIP-2339: an agent listing a project's meetings; read next to `meeting.added` in the same weeks |
| `meeting.transcript_edited` |  | from SHIP-2339: a transcript or summary overwrite (redaction), emitted by the store next to `meeting.updated`; never carries the text |
| `meeting.attendee_resolved` |  | from SHIP-2339: a text attendee turned into a member; read against `meeting.added` in the same weeks |
| `meeting.source_set` |  | from SHIP-2421: emitted by the store when Meetings.Add or `add_meeting` records a meeting with a source, or Meetings.Update or `update_meeting` changes it to another one (property `provider`: `plaud`, `scribeworks` or `other`); read its `plaud` and `scribeworks` counts next to `meeting.added` in the same weeks: the share of meetings added per week that link to the original recording, by tool |
| `meeting.duplicate_refused` |  | from SHIP-2418: Meetings.Add or `add_meeting` refused because another meeting of the project already has the external ID (an import that would have added a meeting twice); read next to `meeting.added` in the same weeks |
| `meetings.setting_changed` |  | from SHIP-2339: the Meetings switch on the General settings tab (property `enabled`: `true` when turned on, `false` when turned off; read the on/off counts next to `meeting.added` in the same weeks) |
| `sprints.setting_changed` |  | `ProjectSettingsService`; from SHIP-3122: the sprints switch of a project, changed in Project settings or by `update_project_settings` (property `enabled`: `true` when turned on, `false` when turned off; read projects turning sprints off against those turning them back on within 4 weeks) |
| `ritual.saved` |  | `ActionUsageMap`, for create and edit; from SHIP-2676: a ritual saved; read it next to the weekly runs below |
| `ritual.mcp_create_called` | `create_ritual` | (preview and apply; an applied create also self-emits `ritual.saved` with surface `mcp`) read creates by surface, `mcp` against `web`, week by week |
| `ritual.switched` |  | `ActionUsageMap`; from SHIP-2676: a ritual switched on or off |
| `ritual.run_opened` |  | `ActionUsageMap`, for `seen`; from SHIP-2676: an admin opened a run, which clears its mark; read it against the failed, stale and blocked runs of the same weeks |
| `ritual.run_answered` |  | `ActionUsageMap`, for reply; from SHIP-2676: an admin answered a run's question; read it next to the runs that reached Needs input |
| `ritual.run_stopped` |  | `ActionUsageMap`, for stop; from SHIP-2676: an admin stopped a run |
| `ritual.run_started` |  | `IRitualRunStarter.PublishAsync`; from SHIP-2676: every run, scheduled or by Run now, once. `trigger` (`schedule` or `manual`); outcome `Ok` when it started, `Cancelled` when skipped, `Error` when blocked, and then `reason` (`stillRunning`, `waitingForAnswer`, `missed`, `noConnection`, `noRepository`, `ritualsOff` or `actorLeft`). Run now is self-emitted in the map, so it is not counted twice |
| `rituals.setting_changed` |  | `ProjectSettingsService`; from SHIP-2676: the Rituals switch in Project settings › Rituals (property `enabled`: `true` when turned on, `false` when turned off) |
| `findings.setting_changed` |  | `ProjectSettingsService`; from SHIP-3260: the Findings switch of a project, changed in Project settings or by `update_project_settings` (property `enabled`: `true` when turned on, `false` when turned off; read projects turning Findings on against those turning it off again within 4 weeks). The app's name is never sent |
| `project.ui_source_folders_changed` |  | `ProjectSettingsService`; from SHIP-3175: the UI source folders changed in Project settings › General or by `update_project_settings` (property `count`: how many the project now has). Read the projects with a `count` over 0 against all projects with a settings change in the same weeks, and `plan.captured` in those projects in the weeks before and after |
| `story.review_checked` |  | `update_progress` (self-emitted, surface `mcp`); from SHIP-3176: one per Story the tool closes (property `count`: its tasks with no approved review as their newest, 0 included). Each week, read the share of closes with a `count` over 0 against all of them, before and after the warning has been out for a few weeks |
| `estimate_unit.setting_changed` |  | `ProjectSettingsService`; from SHIP-3069: the unit a project estimates in, changed in Project settings or by `update_project_settings` (property `to`: `points` or `tokens`) |
| `design.setting_changed` |  | from SHIP-2473: the Design switch on the General settings tab (property `enabled`: `true` when turned on, `false` when turned off; read the on/off counts next to the weekly views of the two Design routes for the 4 weeks after a project turns Design on) |
| `attachment.mockup_marked` | `mark_attachment` | `Attachments.ScreenMockup`; from SHIP-2473: a file marked or unmarked as a screen mock-up (property `enabled`: `true` when marked, on the web only; the MCP tool records the event without properties, except that a call giving only `design` records `attachment.design_marked`); read the first mark per Feature per week next to Features created |
| `design.mockup_opened` |  | `MockupFrame.Open`; from SHIP-2473: a Feature's mock-ups opened in the viewer (the frame route); read next to the weekly views of Design › Mock-ups |
| `design.mockups_listed` | `design_mockups` | from SHIP-2473: an agent listing a project's mock-ups; read next to `attachment.mockup_marked` in the same weeks |
| `design.system_read` |  | `DesignSystem.Read`; from SHIP-2530: Read again on Design › Overview or Tokens, a read of the repository now; read next to the weekly views of the two routes |
| `design.check_story_added` |  | `DesignSystem.AddStory`; from SHIP-2530: a story added, or the open one returned, for a failing design system check; read next to `design.system_read` in the same weeks |
| `design.system_fetched` | `design_system` | from SHIP-2530: an agent reading a project's design system; read next to `design.mockups_listed` in the same weeks |
| `design_review.setting_changed` |  | from SHIP-2551: the design review switch on the General settings tab (property `enabled`: `true` when turned on, `false` when turned off; read the on/off counts next to `design.setting_changed` in the same weeks) |
| `attachment.design_marked` | `mark_attachment` (a call giving `design` and not `screen_mockup`) | from SHIP-2551: an HTML page marked or unmarked as a design to review (property `enabled`: `true` when marked); read next to `attachment.mockup_marked` in the same weeks |
| `design_review.opened` |  | from SHIP-2551: a design opened for review, once per open (self-emitted by `DesignFrame.Open`; a re-mint for a new version or an expired token sends `reopen=true` and is not counted); read the weekly opens next to `design.mockup_opened` |
| `design_review.answer_confirmed` |  | from SHIP-2551: an answer confirmed in the panel (property `recorded`: `decision`, `question` or `none`, what it was recorded as); read the share recorded per week as decisions or questions |
| `design_review.comment_added` | `DesignComments.Add` | from SHIP-2551: a top-level comment written on a design (replies are not counted; property `by_uploader`: `true` when its author uploaded the version it was written on); read the share by people other than the uploader per week |
| `design_review.comment_reopened` | `DesignComments.Reopen` | from SHIP-2551: a resolved comment opened again (property `resolved_by_agent`: `true` when the agent had resolved it); read it next to the comments the agent resolved |
| `design_review.batch_sent` |  | from SHIP-2551: Send to agent handed a batch to the design's agent session; read the weekly batches per design |
| `design_review.version_returned` |  | from SHIP-2551: the agent uploaded the next version of a design for a batch; read it next to `design_review.batch_sent` for the share of batches answered |
| `design_review.read` | `design_review` | from SHIP-2551: an agent reading a design under review over MCP; read it next to `design_review.batch_sent` for how much review happens outside the relay |
| `design_review.replied` | `reply_to_design` | from SHIP-2551: an agent answering the comments on a design over MCP, with no relay; read it next to `design_review.read` and `design_review.version_returned` |
| `design_review.session_ended` |  | from SHIP-2551: someone ended a design's agent session; read it next to `design_review.batch_sent` |

What to compare on the Feature page:

- **Measures written on the Feature page:** `feature.measure_saved` against `feature.goal_saved` per week, on the same `surface`. Both are the same save on the same page, so the ratio shows whether people keep the measure as they keep the goal. `feature.measure_result_saved` against `feature.measure_saved` per month shows how many measures are read back. Agents' writes are `tool:` events and are not in these three.

`DesignSystem.Get` (Design › Overview and Tokens' read) is untracked: the screen views already count it. `TaskChanges.Section` (the Task page's Changes section) is untracked: the Task page view already counts it. `task_commits.added` also counts commits sent by `report_task` once that tool adds them through the same writer.

### State lock, weekly

Why: a locked state should stop repeated moves and agent starts, and make chains of automations safe. Compare each week with the same numbers for the 4 weeks before the release. Targets are still to be confirmed.

`automation.finished` is sent once when an automation ends, with the system as actor. It is not sent for a run that a later move replaced after its lock had lapsed, or when a move starts no agent because the item already has a live session.

- `chain_depth`: 1 when a person's move started it, 2 or 3 when an agent's named state did.
- `automation_outcome`, with the event's `outcome`:

| `outcome` | `automation_outcome` |
|---|---|
| `ok` | `moved` (to the named state), `sameState`, `stayed` (no state named), `closed` (a merged pull request) |
| `cancelled` | `stopped`, `stale`, `expired` (24 hours) |
| `error` | `notStarted`, `badBlock`, `unknownState`, `moveRefused`, `failed` |

What to compare:

- **Refused moves:** events with `error_code` `state_locked` against all events of the same names on the same `surface`. The names are `work_item.moved`, `work_item.updated` and `work_item.removed` on `web` and `app`, and `work_item.progress_updated`, `work_item.updated`, `task.picked_up`, `task.handed_back`, `task.reported` and `work_item.status_set` on `mcp`. Some of these events change no state, so the share of real moves is higher. The web app turns state controls off on a locked item, so expect few refusals there.
- **Agent starts per move:** `agent_session.opened` with `source` `system:AgentTrigger` against `work_item.moved` plus `work_item.updated` from people. The events carry no item id, so this is per move, not per item.
- **Valid next state:** `automation.finished` with `moved`, `sameState` or `moveRefused`, against all `automation.finished` except `notStarted`. A `closed` run does not say what the agent named.

### Sprintless mode, weekly

Why: a project that turns sprints off should keep its work moving. Read each number per week, Monday to Sunday, never alone.

- **Does work still move?** Count the `outcome` `ok` events named `work_item.moved`, `work_item.progress_updated`, `task.picked_up`, `task.handed_back` or `task.reported` on one project in a week. Divide by the distinct `user_id`s on those events. Compare the project in the 4 weeks after it turned sprints off with its own 4 weeks before (`sprints.setting_changed` with `enabled` `false` dates the switch). Compare it also with projects that have `sprints_enabled` `true` over the same weeks. Leave out of that group any project that switched during those weeks. Events from before this property was released don't have it, so a missing value doesn't mean sprints were on.
- **What that number misses.** `work_item.updated` is left out: moving an item into or out of a sprint is one of those events, and nobody can do that with sprints off. The number therefore misses state changes made on the item page. It also misses those made by automations and by merged pull requests. The events carry no item type, and some of the counted events change no state.
- **In Umami.** Open Events, pick one week from Monday to Sunday, and filter Path to contain `/p/<project key>/`. Filter the property `outcome` to `ok`. Add up the five event names. For the members, list the values of the `user_id` property for each of the five and count each person once. Don't use Visitors as the member count: an agent is its own visitor, apart from its user.
- **In PostHog.** Run this as a SQL insight, with the project's id:

  ```sql
  SELECT toMonday(timestamp) AS week,
         count() AS events,
         count(DISTINCT properties.user_id) AS members
  FROM events
  WHERE event IN ('work_item.moved', 'work_item.progress_updated', 'task.picked_up', 'task.handed_back', 'task.reported')
    AND properties.outcome = 'ok'
    AND properties.project_id = '<project id>'
  GROUP BY week
  ORDER BY week
  ```

- **The exact count.** The database has every task state change in the `revision` table, with its time and person. The item gives the type and the project. This query counts them per project per week, in UTC:

  ```sql
  SELECT p.key AS project,
         date_trunc('week', r.changed_at AT TIME ZONE 'UTC')::date AS week,
         count(*) AS state_changes,
         count(DISTINCT r.changed_by) AS people
  FROM revision r
  JOIN work_item w ON w.id = r.work_item_id
  JOIN project p ON p.id = w.project_id
  WHERE w.type = 'task'
    AND r.rev > 1
    AND NOT r.bulk
    AND r.original_system IS NULL
    AND r.changes @> '[{"field": "state"}]'
  GROUP BY p.key, week
  ORDER BY p.key, week;
  ```

  It leaves out new items, imported history and bulk writes, such as removing a state in Project settings or saving many backlog rows at once. A merged pull request's change has no person: it is in `state_changes` and not in `people`.
- **Do teams stay?** Projects that send `sprints.setting_changed` with `enabled` `false` against those that send `true` again within 4 weeks. For new projects, `project.created` with `sprints_enabled` `false` against all `project.created`.
- **Is Task boards the way in?** `board.opened_from_item` with `sprints_enabled` `false`: `from` `taskBoards` against `featureFields` and `featureStories`.
- **Does work hide without a Feature?** `work_item.moved` with `sprints_enabled` `false`: `board` `no_feature_board` against `feature_board`.

### Description ticket links, weekly

Why: a key such as XTZ-123 written in a story or task description opens that item. Each week, read `description.ticket_opened` against `screen.viewed` for the `workItem` screen over the same weeks. The screen view is a work item page arrival; a click that only opens the item overlay is in the numerator and not in that denominator. A click is counted before the unsaved-changes check, so a click that stays on the open item still counts. The event carries no ticket key and no description text. Targets are still to be confirmed.

### Board links on item pages, weekly

Why: the fields strip of an Epic and of a Feature links to its board, so people don't have to open the board and filter it by hand. Each week, compare over the same weeks:

- `board.opened_from_item` with `from` `featureFields` against `from` `featureStories`, the Task board link that was already on the Feature page: which of the two people use.
- `board.opened_from_item` with `from` `taskBoards` against `featureFields` and `featureStories` together, per week: whether people reach a Feature's board from the Task boards list or from the Feature.
- `board.opened_from_item` with `from` `epicFields` against `screen.viewed` for `featuresBoard`: the share of Features board arrivals that start from an Epic.

A click is counted before the unsaved-changes check, so a click that stays on the item still counts. Targets are still to be confirmed.

### Task changes, weekly

Why (SHIP-1460, D16): if people can read a task's diff, comment on its lines and send the open comments back, they review agent work in ShipLean and reopen fewer items by hand. Each week, compare:

- `task_changes.viewed`, `code_comment.added`, `task_changes.requested` and `task_changes.approved`, against Task and Bug page views (`work_item.viewed`) of items that have commits.
- The same counts against items reopened by hand (`work_item.updated` moving a Completed item back to an open state) in the 4 weeks before launch.

Targets are still to be confirmed.

### Commit queue, weekly

Why (SHIP-2460): commits sent while GitHub is rate limiting used to fail the call (`rate_limited`) and were lost when the agent stopped. Each week, compare `task_commits.queued` (sum of `count`) against `task_commits.added` and the `report_task` events, to see how often the limit is hit; and for `task_commits.queue_resolved`, the share with `reason` `added` or `skipped` and the 95th percentile of `wait_seconds`. The target is every queued commit added within 15 minutes, and no `rate_limited` error on `add_commits` or `report_task`.

### Rituals, weekly

Why (SHIP-2676): if a prompt can be saved once and run on a clock, teams hand recurring chores to an agent and keep doing so. Each week, read:

- `agent_session.finished` split by `agent_mode`: sessions with `agent_mode` `ritual` against the sessions on work items (`implement`, `propose`, `demo` and `design`), week by week. Start agent and Automations can't be told apart in the data, so they are compared together. A ritual count on its own says nothing: a quiet week for sessions on items makes a ritual's share look large.
- The same split by `end_reason`: the share of ritual sessions that end `completed`, against the share for sessions on work items.
- `ritual.run_started` split by `trigger`, then by outcome and `reason`: how many runs started, and how many didn't and why. A rising `waitingForAnswer` means questions go unanswered; `noConnection`, `noRepository` and `actorLeft` are set-up faults an admin can fix. Read `ritual.run_answered` and `ritual.run_stopped` next to `waitingForAnswer`, and `ritual.run_opened` next to the failed and blocked runs.
- `rituals.setting_changed` (`enabled`) against `ritual.saved`, for the weeks after a project turns Rituals on: do projects that turn it on write a ritual?

`agent_session.finished` counts ended sessions and `ritual.run_started` counts runs, so they are never added together. A finished ritual run has no event of its own: `agent_session.finished` covers it. The six reads (list, mark, form, one ritual, runs, one run) and the schedule preview are untracked, because the screen views already count them. Targets are still to be confirmed.

### Prompts, weekly

Why (SHIP-744): if projects can see and change the built-in prompts their agents get, the ones that matter will be changed, and the ones that went stale will be updated or kept on purpose. Each week, read:

- `prompts.opened` against `screen.viewed` for the `waysOfWorking` screen in the same weeks (does anyone come to the page), then `prompt.customize_opened` split by `prompt` against `prompt.saved` split by `prompt`: Customize pressed but nothing saved is a prompt people look at and decide not to change.
- `prompt.update_applied`, `prompt.update_kept` and `prompt.built_in_used` split by `prompt`: what happens when ShipLean's own text moves. `prompt.version_restored` is people going back. `prompt.saved` with `took_in` true is an update merged by hand; `took_in` false is a save that left it waiting.
- `prompts.search_picked` against `prompts.opened` in the same weeks (SHIP-2280 D17): how often people who come to Ways of working find a prompt through the header search rather than the stage strip. Split by `prompt` to see which prompts people search for. A pick is counted before the unsaved-edits check, so a pick that ends in Keep editing (the prompt never opens) still counts.
- Distinct projects that save a custom prompt (`prompt.saved` or `prompt.update_applied`) against distinct projects that open Ways of working (`prompts.opened`), per week: how many projects that look go on to change anything.
- Prompt files (SHIP-3102): `prompt.file_opened` (outcome `ok`) next to `sprint_demo.created`, week by week. It does not say which prompt or file, and a session that got the files inside its prompt opens none, so read it as a trend, not as opens per demo.
- For one demo, the run in Inspection names the files opened for its item while it ran. Two runs of one item at the same time share that list.
- `prompt.saved` with `has_files` true as a share of all `prompt.saved`, week by week: do projects put files on their prompts? A built-in update merged in counts as `prompt.update_applied`, which has no `has_files`.

`prompt` is a closed set (the 14 keys), so it stays low-cardinality. The three reads (page, history, assembled) are untracked: `prompts.opened` counts the page. Targets are still to be confirmed.

`analytics.test` is not in the catalogue: the test send goes straight to the sink.

The Feature timeline's events (SHIP-1465 D14, D20) are read against a baseline, per week, never on their own: `timeline.opened` (split by `from`) and `timeline.bar_selected` against `screen.viewed` for the Feature page in the same weeks (all Features: no view event says whether a Feature is finished), and `feature.timeline_viewed` against `get_work_item` calls with `item_type` feature in the same weeks. The tool mappings (`feature_timeline`, `log_review`) and the `item_type` property arrive with the MCP tools.

The board filter's events (SHIP-1827 D4) are read against each other, per week: `board.health_filtered` (split by `health`) against `board.filter_opened` with `level` `features`, the Filter openings on the one board that has a Health filter. `board.filter_opened` with `level` `stories` or `epics` is the baseline for the other boards and never the denominator for Health. Both are also read against `screen.viewed` for `featuresBoard` in the same weeks, and that is where `viewport` comes from: neither board event carries it (events tracked straight through `IUsageEvents.Track`, like these, never do; only `UsageActionFilter`, `ScreenViews` and `SelfEmittedUsage.TrackOk` stamp it), so split the `screen.viewed` denominator by `viewport`, not the filter events. `level` is a closed set the server validates (a value outside it is a 400 and nothing is tracked), so it stays low-cardinality, as `from` does on `timeline.opened`. The board read (`BoardView.Get`) is untracked on purpose: it is counted by the screen view and would fire on every realtime refetch. `board.tag_filtered` counts filters started, not cards or tags, and is read per week against `board.filter_opened` with the same `level`, and on the Features board next to `board.health_filtered` (which counts every change of the Health filter, clearing it too, so leave out `health` `any` when you set the two side by side). A click on a card's tag opens the bar without a `board.filter_opened`, so only `from` `menu` goes over that denominator; `from` `card` goes over `screen.viewed` for the board. `board.tags_displayed` is read against `screen.viewed` for the board in the same weeks, split by `enabled`.

The Themes tab's sheet event (SHIP-1843, SHIP-2109) is read per week as one event split by `sheet`: `retro.theme_sheet_opened` with `sheet` `unthemed` against the same event with `sheet` `theme`, so Unthemed sheet opens compare with theme sheet opens, and against `screen.viewed` for `retroInsights` in the same weeks. That screen event fires once per arrival on Insights, on any tab, and switching tabs does not report, so it counts Insights arrivals, not Themes views. `sheet` is a closed set the server validates (a value outside it is a 400 and nothing is tracked). It fires at touch only, where the sheets exist, and desktop never reports it, so the event needs no `viewport` filter and carries none (it is tracked straight through `IUsageEvents.Track`). Put the filter on the denominator instead: `screen.viewed` for `retroInsights` does carry `viewport`, so read it with `viewport` `phone` or `tablet`. Each sheet shown reports once. A link that carries both `sheet=` and `item=` reports the sheet while it is hidden under the item. Switching an open sheet to another theme reports again, and so does a reload, a deep link to `?sheet=…`, or coming back to the page (a remount). A re-render, a refetch, or an item opened over the sheet and closed again does not.

Inspection's lead-time events (SHIP-1398 K11) are read per week against Retrospectives › Insights views (`screen.viewed` with `screen` retroInsights) over the same weeks, never on their own: `inspection_metrics.viewed` split by `view`, `inspection_metrics.period_opened` split by `period`, and `inspection_metrics.task_opened` split by `from`; `inspection_metrics.tool_read` against `feature.timeline_viewed` in the same weeks. The read itself (`InspectionMetrics.Get`) is untracked: the page's view report counts it. The tool mappings for `inspection_metrics` and `backfill_commit_times` arrive with those MCP tools. Targets are still to be confirmed.

The demo's anonymous and token routes are untracked on purpose, each with its reason in `ActionUsageMap`: `DemoUpload.Upload` and `DemoLogoDownload.Download` (the demo's creation is counted by `sprint_demo.created`, and the delivery itself by `sprint_demo.delivered` or `feature_demo.delivered`), and `YouTube.Start` and `YouTube.Callback` (the connection they lead to is counted when the person's check runs, by `project_youtube.changed`). `ItemVideoUpload.Upload` and `ItemVideoUpload.UploadThumbnail` are untracked too: the links' issue is counted by `item_video.publish_called`, and the send that follows by `item_video.youtube_sent` (with `thumbnail` saying whether the thumbnail stuck). `PayloadUploads.Upload` is untracked for the same reason: the upload URL's issue is counted by `payload_upload.issued`, and the call that uses the payload by its own tool's event.
