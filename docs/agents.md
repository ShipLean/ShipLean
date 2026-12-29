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

An item reaches a connected agent through a **transition** stored in the board settings of the Stories or Features board (the Automations tab; Epics and the Taskboard have none). There is no per-state "Starts an agent" flag any more. A transition names a type (a Stories board carries story, bug and action item, the Features board feature), one or more From states or Any state, a To state, and one or more **Send to agent** actions. An action has a prompt (up to 20,000 characters) and an optional connection that overrides the project's. The board settings JSON holds them as `transitions`; the pinned shape is in `src/ShipLean.TestSupport/PinnedShapes/board-settings.*.json`.

When a transition fires, ShipLean records an automation run in the same database write as the move. After that write, it opens one session through the same starter as the panel's Start agent. The prompt goes into the delivered `promptContext` inside `<guidance>` and into the envelope's `guidance` array, beside the item, its parent and feature and the repository. Code: `src/ShipLean.Application/Features/AgentDispatch/Automations/`.

**What is sent.** The whole item goes inline in the Linear `promptContext` (a Feature's goal, description with acceptance criteria, links, children, the full ancestor chain, comments, attachments), so agent-relay needs no ShipLean access and no change. `<guidance>` holds the transition's prompt (also the envelope's `guidance` array, as a Linear `Team` rule). Markdown attachments are inlined in upload order up to 200 KB in all, counted as sent (the XML-escaped UTF-8 size); the first that does not fit, and every one after it, an unreadable one and every non-Markdown file are listed as links. agent-relay refuses a body over 1 MiB, so if the serialized `created` body passes about 900 KB the starter sends every attachment as a link, and if that is still too big it drops the oldest comments and says how many in `<guidance>`.

**The run log.** Every session except a propose session or a ritual session gets a one-use agent-log link, valid for 24 hours, issued on the transaction that opens it, and `<guidance>` ends with "If you end with an error, POST your last 200 lines of output as text/plain to <url>." The agent or relay sends `curl -X POST -H 'Content-Type: text/plain' --data-binary @run.log '<url>'` with no other credential. The body must be `text/plain` and at most 1 MiB, counted as it streams. It is stored as `agent-run-<session id>.log` on the item, as the session's creator and stamped with the connection's name, and becomes the session's run log. The link is built from the instance's `base_url` only, never from the request that started the session (its Host header is the caller's to choose), so an instance with no `base_url` issues no link and adds no line. Any other upload of a live run log's name, through the attachment API or `attach_file`/`attach_markdown`, is refused with "That name is reserved for an agent run log.", so a member can't archive it by uploading over it. A second use, an expired link and a creator who is no longer a member all answer 404, and a refused upload gives the link back so it can be sent again. Only project admins see the run log: in the Agent panel, the item's attachment list, the download route, and `get_work_item` and `read_attachment` over MCP. To anyone else it isn't there. The link lives only in the `created` delivery body: it is never logged and no read returns it. The token sits in the link's query string, so the request log stays clean only at the production log level: `appsettings.json` sets `Microsoft.AspNetCore` to `Warning`, while `appsettings.Development.json` sets it to `Information`, which logs every request's path and query string, the token included. A relay that ignores the line loses nothing.

Rules and gates:

- A person's state change starts an automation. So does a state that an automation's agent named (see [Chains](#chains)). Nothing else does: not an item **created** into a state, an import, a webhook, an agent over MCP or a bulk write (a states Save that moves items, a rollover).
- A transition matches on the item's type and the move's From and To. A transition that names the From state wins over an Any state transition. One move opens at most one session, from the first Send to agent action of the transition that won.
- Two transitions of the same type and To can't share a From state: saving that is refused and names the state. A transition can't go from a state to itself. The From states of an existing transition can be changed, and the prompt stays.
- A transition is Invalid, and never fires, when its To state or every one of its From states was removed. When only some From states were removed, it still fires from the others, and the Automations tab names the removed ones. A state added back with the same name joins again.
- To start an agent, the project needs a connection (or the action's own) and a repository, the connection must be under its limit of live sessions, and the item must have no live session. If one of these is missing, the move still happens, the item's page says why no agent started, and you can use Start agent in the Agent panel.
- The person who moved the item is the session's creator.

### The state lock

While an automation's agent works on an item, the item's state is locked. Only sessions that an automation started lock it: Start agent, @mentions and design, demo, propose and ritual sessions don't. Stories, bugs, action items and features can be locked, because they are the types that have automations. Tasks and epics can't.

The lock starts in the same write as the move, so when two people move a card at the same moment, the second move is refused. It covers the state only. Removing the item is a state change, so that is refused too. Title, points or estimate, assignee, sprint, comments, links and order can still be changed.

A locked state can't be changed by anyone, including project admins and the agent that is working:

- A refused change answers HTTP 409 with the code `state_locked`. The message names the agent, says since when, and says how to stop it. Agents over MCP get the same code, with [advice on what to do next](mcp.md#tool-errors). A call that sends a state and other fields is refused as a whole.
- A bulk edit writes the other items and lists the locked ones, with the agent's name.
- A project states Save that removes a state with a locked item in it is refused. It names the items (up to 10 keys, then a count).
- A second Jira import updates everything else on a locked item. The next run brings the state in.
- A merged pull request does not close a locked item until the automation ends ([webhooks](webhooks.md#a-merge-while-the-item-is-locked)).

Board cards show a lock and the agent's name. Rows in the backlog, the sprint backlog, the Taskboard and the Feature board show the lock. Some other lists, such as retrospective action items, a Feature's child items and quick search, show the state without a lock. The item page says who is working and links to the session. A locked card can still be reordered in its column.

The lock ends:

| What happens | When the lock ends |
|---|---|
| The agent answers | When ShipLean has moved the item or decided that it stays. This step holds the lock for 2 minutes at most. |
| The session fails | At once. A Cursor Cloud session that never calls ShipLean fails after 25 minutes. |
| The delivery to the agent fails | When the session fails. ShipLean tries again after 1 minute, and the session fails if that fails too. It fails at once if the agent has no capacity. |
| Someone presses **Stop** | At once, before the agent confirms. Until it confirms, a new move starts no automation, and the item's page says so. ShipLean cancels the session 10 minutes after Stop if the agent never confirms. |
| A session that is starting or working says nothing for 30 minutes | When ShipLean marks it stale. It checks every 5 minutes. |
| No agent can start (no connection, no repository, at capacity) | At once. |
| The start was lost, for example in a restart | ShipLean tries again after 30 seconds and gives up after 5 minutes. |
| Nothing else ends it | After 24 hours. |

A session that waits for a person's answer keeps the lock. The 30 minute rule doesn't apply to it, so it can hold the lock for the full 24 hours. Stop still works.

### The next state

The agent can say where the item goes next. ShipLean adds a short paragraph after the automation's prompt: the format, the state names the agent may use, that leaving the block out keeps the state, and that state changes over MCP are refused while it runs. You don't need to write this in your prompt. It works with every agent connection, Linear-compatible and Cursor Cloud, because ShipLean reads the agent's final response. agent-relay needs no change.

The agent ends its final message with this block:

````text
The work is done and the tests pass.

```shiplean-state
Review
```
````

- The block must be the last thing in the message, fenced with backticks, with one state name on one line. A block anywhere else is ignored.
- The name must match a state of the item's type, except states in the Removed category. Capitals and spaces around it don't matter.
- ShipLean does not post the block in the item's comment. The session shows what happened.
- The move is in the item's history under the agent's name, for the person who started the automation.
- The block can only move this one item to one existing state. It is shown as plain text, cut at 100 characters.

| The final message | What happens to the item |
|---|---|
| No block | It stays. This is normal. |
| A block without exactly one name | It stays. The session says the next state could not be read. |
| A name that is not an allowed state | It stays. The session shows the name. |
| The state the item is already in | It stays. |
| A state the item can't be moved to | It stays. The session says so. |

A session that failed, was stopped or ran out of time never moves the item to the named state. A merged pull request wins over the named state.

### Chains

A state named by an agent can start the next automation. For example, an automation that builds can lead to one that reviews. There are two limits:

- At most 3 automations in a row without a person's move.
- The same transition does not run twice in a row.

At a limit the item still moves, no agent starts, and the session says why. A person's move starts a new chain.

### Going back to an older version

A server from before the state lock can't read board settings that this version saved, if the board has at least one automation. It answers 500 for that board and for changes to its items.

Before you go back, let running automations finish, or stop them on their items' pages. An older version does not know about them:

- Their items are no longer locked, and a next state that a running agent names is ignored.
- A merged pull request's close that waits for a locked item is lost. The item stays open although its pull request is merged.

Then stop every new server, run this SQL on the database, and start the older version:

```sql
UPDATE board SET settings = jsonb_set(settings, '{transitions}', (SELECT jsonb_agg(t - 'froms' ORDER BY n) FROM jsonb_array_elements(settings -> 'transitions') WITH ORDINALITY AS x(t, n))) WHERE jsonb_array_length(settings -> 'transitions') > 0;
```

It changes only boards that have automations. Extra From states are lost: each transition keeps the first one. If that first state was removed, the older version shows the transition as Invalid. During a rolling update, don't save board settings or project states, or create a project as a copy of another, until every server runs the new version. A project states Save also writes board settings when it renames, removes or adds back a state that an automation uses.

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
