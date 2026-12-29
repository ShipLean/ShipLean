# Connecting an agent and sending work to one

How a person connects an AI agent (Claude Code, Cursor, Claude Desktop) to ShipLean, and what the server does behind it. The transport and tools are in [`mcp.md`](mcp.md). Code: `src/ShipLean.WebApi/Features/Agents/{Clients,Authorize,Tokens}`, stores in `src/ShipLean.Application/Features/Agents/Stores`.

## Connecting

```sh
claude mcp add --transport http shiplean <base_url>/mcp
```

`<base_url>` is `instance_settings.base_url`; the page "Your profile" shows the exact address. The agent calls `/mcp`, is refused with a link to the server's metadata, and opens the browser at ShipLean's consent page.

**Remote sessions.** A Claude Code remote session (driven from a phone or the web) loads only the MCP servers that were already signed in when it started. Signing in afterwards does not reach it: `/mcp` in that session says there is no server named `shiplean`. Sign in to the MCP before starting a remote session, or start a new one after signing in. This is a Claude Code limitation, not ShipLean's.

## What the person sees

1. If signed out, the sign-in page, then back to the consent page. A person who must change their password changes it first.
2. The consent page names the agent and where it runs: "via Claude Code (claude.ai)" when the agent's host was verified, "via Claude Code (unverified)" when it registered itself. It lists the scopes asked for. A first connection asks for read and write.
3. Allow or Deny. The browser returns to the agent, which now holds a token. History and comments written by the agent carry its name.

Protocol errors on `/oauth/authorize` (a bad scope, a missing challenge) go back to the agent only when the redirect URI is a loopback one. For an https or private-use scheme redirect URI the person sees an error page instead.

"Connected agents" on Your profile lists every live connection, with when it connected and was last used, and a Revoke button.

## Scopes and step-up

| Scope | Meaning |
|---|---|
| `shiplean:read` | Always granted. Reads and every preview. |
| `shiplean:write` | Capture and update work. |
| `shiplean:plan` | Sprint planning applied for real. |

`plan` is not asked for up front. The first time a tool needs a scope the token lacks, `/mcp` answers 403 `insufficient_scope` naming the granted scopes plus the required one. The agent sends the person through consent again and the authorization grows to the union; a re-consent never narrows it and never adds a second row.

## Client identity: CIMD and DCR

- **Client ID Metadata Document (preferred).** The `client_id` is an HTTPS URL; ShipLean fetches the JSON document there (public addresses only, no redirects, small and quick) and takes the name, redirect URIs and host from it. The host is shown on the consent page and marks the client verified. A document that declares a secret or `private_key_jwt` is refused.
- **Dynamic client registration (fallback).** `POST /oauth/register` with a name and redirect URIs. Rate limited per IP. The client is unverified.

Clients are public: there is no client secret, authentication is PKCE with `S256`. 
**Redirect URIs** (one rule, `RedirectUriRules`, shared by DCR, the metadata-document parser and the stores). A redirect URI is one of:

- an `https` URL with a host;
- a loopback `http` URL (`127.0.0.1`, `[::1]`, `localhost`), where the port may differ at authorize time;
- a private-use scheme (RFC 8252 section 7.1), such as Cursor's `cursor://anysphere.cursor-retrieval/oauth/callback`: any scheme matching `^[a-z][a-z0-9+.-]*$` except `http`, `https`, `javascript`, `data`, `file`, `vbscript`, `blob`, `about`, `ws`, `wss`, `ftp`, `filesystem`, `view-source`, `mailto` and `tel`. A period in the scheme is recommended but not required.

No redirect URI may carry userinfo or a fragment, and a client may register at most 10. At authorize time the URI must match a registered one exactly (the loopback port is the only exception). The registration answer echoes the URIs as registered. The consent page shows a private-use redirect as `scheme://host` with "an app on this computer", and the SPA only navigates to http, https or an allowed private-use scheme (`features/agents/authorize/returnAddress.ts` mirrors the blocklist).

Supported clients: Claude Code (loopback or metadata document), Claude Desktop and Claude web (https), Cursor (private-use scheme, registered by DCR, so shown as unverified).

## Tokens

| Endpoint | |
|---|---|
| `POST /oauth/token` | `application/x-www-form-urlencoded`. `authorization_code`: `code`, `code_verifier`, `redirect_uri`, `client_id`, `resource`. `refresh_token`: `refresh_token`, `client_id`, `resource`. |
| `POST /oauth/revoke` | RFC 7009: `token`, `client_id`. Answers 200 for an unknown token, so a caller cannot tell whether it existed. |

- `resource` is required and must be the `/mcp` URL (`<base_url>/mcp`), else `invalid_target`.
- Success is RFC 6749 section 5.1 JSON with `Cache-Control: no-store`. Errors are section 5.2 JSON (`invalid_request`, `invalid_client`, `invalid_grant`, `unsupported_grant_type`, `invalid_target`), never the app's `ApiError`. Every refusal of a code or refresh token is the same `invalid_grant`.
- A client secret or HTTP Basic credentials are `invalid_client` (401).
- Both endpoints share a per-IP rate limit (60 a minute).
- **Lifetimes.** Access token 1 hour. Refresh token 90 days from its last use; each refresh returns a new pair. Authorization code 60 seconds, single use.
- Secrets are random and stored only as SHA-256 hashes.
- **Reuse.** A code presented twice revokes the authorization it made. A spent refresh token presented again revokes its whole family, so a stolen token that is used after the real agent has refreshed ends the connection for both.

## Revoking, and what cuts agents off

Revoke from Your profile ("Connected agents"), or the agent calls `/oauth/revoke`. The next `/mcp` call with the token is 401.

Tokens are checked on every call against the person, so these also cut every agent the person has connected, with no action on the agent's side:

- a password change, "sign out everywhere", or any other change of the person's security stamp (an email change too);
- disabling the person;
- archiving the client.

A stamp change ends the authorization for good: consenting again creates a fresh one.

**Changing `base_url` disconnects every agent.** Tokens are bound to the `/mcp` URL as their audience, so after the change they no longer match and each agent has to reconnect.

## Sending an item to an agent (board Automations)

An item reaches a connected agent through a **transition** stored in the board settings of the Stories or Features board (the Automations tab; Epics and the Taskboard have none). There is no per-state "Starts an agent" flag any more. A transition names a type (a Stories board carries story and bug, the Features board feature), a `from` state or Any state, a `to` state, and one or more **Send to agent** actions. An action has a prompt (up to 20,000 characters) and an optional connection that overrides the project's. The board settings JSON holds them as `transitions`; the pinned shape is in `src/ShipLean.TestSupport/PinnedShapes/board-settings.*.json`.

When a transition fires, `AgentTrigger` opens one session through the same starter as the panel's Start agent. The prompt goes into the delivered `promptContext` inside `<guidance>` and into the envelope's `guidance` array, beside the item, its parent and feature and the repository. Code: `src/ShipLean.Application/Features/AgentDispatch/AgentTrigger.cs`.

**What is sent.** The whole item goes inline in the Linear `promptContext` (a Feature's goal, description with acceptance criteria, links, children, the full ancestor chain, comments, attachments), so agent-relay needs no ShipLean access and no change. `<guidance>` holds the transition's prompt (also the envelope's `guidance` array, as a Linear `Team` rule). Markdown attachments are inlined in upload order up to 200 KB in all, counted as sent (the XML-escaped UTF-8 size); the first that does not fit, and every one after it, an unreadable one and every non-Markdown file are listed as links. agent-relay refuses a body over 1 MiB, so if the serialized `created` body passes about 900 KB the starter sends every attachment as a link, and if that is still too big it drops the oldest comments and says how many in `<guidance>`.

**The run log.** Every session except a propose session or a ritual session gets a one-use agent-log link, valid for 24 hours, issued on the transaction that opens it, and `<guidance>` ends with "If you end with an error, POST your last 200 lines of output as text/plain to <url>." The agent or relay sends `curl -X POST -H 'Content-Type: text/plain' --data-binary @run.log '<url>'` with no other credential. The body must be `text/plain` and at most 1 MiB, counted as it streams. It is stored as `agent-run-<session id>.log` on the item, as the session's creator and stamped with the connection's name, and becomes the session's run log. The link is built from the instance's `base_url` only, never from the request that started the session (its Host header is the caller's to choose), so an instance with no `base_url` issues no link and adds no line. Any other upload of a live run log's name, through the attachment API or `attach_file`/`attach_markdown`, is refused with "That name is reserved for an agent run log.", so a member can't archive it by uploading over it. A second use, an expired link and a creator who is no longer a member all answer 404, and a refused upload gives the link back so it can be sent again. Only project admins see the run log: in the Agent panel, the item's attachment list, the download route, and `get_work_item` and `read_attachment` over MCP. To anyone else it isn't there. The link lives only in the `created` delivery body: it is never logged and no read returns it. The token sits in the link's query string, so the request log stays clean only at the production log level: `appsettings.json` sets `Microsoft.AspNetCore` to `Warning`, while `appsettings.Development.json` sets it to `Information`, which logs every request's path and query string, the token included. A relay that ignores the line loses nothing.

Rules and gates:

- Only a person's state change counts: a `WorkItemUpdated` whose fields include `state`. An item **created** into a state fires nothing. An import, a webhook, a named MCP agent and a bulk write (a states Save moving items, a rollover) fire nothing, and neither does a revision older than five minutes.
- A transition matches on the item's type and the move's from and to. When an exact `from` and an Any transition both match, only the exact one runs. One move opens at most one session, from the first Send to agent action of the transition that won.
- Invalid transitions never fire. A transition is Invalid when a state it names was removed or archived. It is kept, flagged Invalid in the Automations tab, and becomes valid again when a state with the same name is added back: a project-states Save re-binds transitions by state name and publishes `boardSettingsChanged` (with `transitions`) for each board it repaired.
- The usual starter gates still apply: the project needs a connection (or the action's own) and a repository, and an item with a live session starts nothing. A blocked start is logged and the panel's Start agent remains the manual route.
- The person who moved the item is the session's creator.

**Sprint rule (related, not an agent feature).** A story or bug with no sprint that a person moves from a Proposed state to an In progress state goes into the sprint running today (UTC) and the write carries the notice `sprinted`. It runs in the same write as the move, so a transition into an In progress state fires on an item that already has its sprint.

## A sprint's demo

A closed sprint's demo video is made by an agent, started the same way as Start agent and board Automations ([sprint-demos.md](sprint-demos.md)).

- **The work item is a BAU item** ("Sprint 24 demo"), one per sprint, made by ShipLean and hidden from lists. An agent session needs a work item, and this is the one that carries it. The session, its activities and its comments show on that item's page, which the Demo tab links to. The one-live-session rule stops two runs at once.
- **Who starts it.** Create demo on the Demo tab, or Automatic demos when the sprint is closed (by Close sprint or `end_sprint`). Both use the same gate as any agent start: the project needs a connection and a repository, and a live session blocks a second. The person who pressed the button, or who closed the sprint, is the session's creator. `create_sprint_demo` over MCP is the way for an agent you already have: it skips the agent check and the closed-sprint check and returns the prompt to the caller instead of starting a session. A demo waits for the sprint's retro analysis: until one is saved after the close, Create demo and Automatic demos start no session, and the demo starts by itself when it is saved. `create_sprint_demo` refuses instead.
- **What is sent.** The demo prompt goes in as the session's `<guidance>`, beside the item and the repository, so agent-relay changes nothing. The prompt holds the sprint's data and the one-time upload link. The link is issued and the body written only for the starter that wins the race for the item, so a losing click never issues one and never revokes the winner's.
- **What comes back.** The agent uploads the video, chapters and script to the link, then comments on the BAU item with what it left out. The sprint's Demo tab refetches on `sprintDemoChanged`.
- The prompt is stored in plain text in the delivery, like every prompt. The agent panel doesn't show it, and the agent is told never to write the link in a comment or an activity.

## Finding any run

**Instance settings › Agents › Runs** lists every agent session on the install, newest first and 50 at a time: work items, issue proposals, demos, designs and rituals. Instance admins search it by item key, title, project, person, connection, session id or the error a run ended with, and filter it by connection, kind and state. A row opens the run's activity, why it ended, its run log and its delivery attempts. A run of a project you aren't a member of is listed with its project, state and times only: join the project on the Projects tab to open it. A ritual's run that was skipped or blocked never reached an agent, so it is on the ritual's page and not here.

## A design's agent session

Design review ([design-review.md](design-review.md)) adds a session mode, `design`, beside the others (`implement`, the ordinary start, demo and propose). A design has at most one live design session, started by **Send to agent** in the review panel and kept open between batches: it waits for input with no agent running, and agent-relay resumes it by session id. It does not block Start agent on the Feature, ordinary item comments are not sent to it, and its responses and errors stay off the Feature's comments. The batch is sent as the person who pressed Send, and agent-relay only acts for people in `RELAY_ALLOWED_USERS`: add collaborators who should use Send to agent there, or ShipLean shows the relay's refusal (a fenced `shiplean-design-refusal` block). The agent returns the next version over a one-use upload link and replies in a `shiplean-design-reply` block.

## A ritual's agent session

Rituals ([rituals.md](rituals.md)) adds a session mode, `ritual`, beside the others. A ritual's session belongs to the ritual, not to a work item: it has no item, never posts a comment and never links a pull request to an item. It starts on a schedule or by **Run now**, as the admin who last saved the ritual (or who pressed Run now), and a ritual has at most one live session. agent-relay must be new enough to know the mode, and that admin's email must be on `RELAY_ALLOWED_USERS`; [rituals.md](rituals.md#agent-relay) quotes the two messages people see when either is wrong.
