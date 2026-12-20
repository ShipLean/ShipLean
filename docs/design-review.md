# Design review

An HTML page attached to a Feature can be marked as a **design**. People open it in Design › Mock-ups with a review panel beside it: they answer the decisions and questions the page names, comment on its parts, and, with an agent connected, send those to it. The agent makes the next version of the page and answers each comment. This document is how it works; the plan and the mock-ups are in `design/ship-2551-design-review.md` and `design/screens/design-review.html`.

## The setting

Design review is a project setting, `design_review_enabled` (also a field of `update_project_settings`), off by default. A project admin turns it on in Settings › General under **Design review** ("`Let people review designs in <key>`"). It needs Design on ([optional-features.md](optional-features.md)): `DesignReviewGate` reads `design_enabled AND design_review_enabled`; Settings shows "Design review needs Design to be on. Turn Design on first." and disables the switch while Design is off, and the server refuses turning review on then, as a validation error on `designReviewEnabled`: "Turn Design on before turning design review on." Turning it off hides the comments and keeps them. The change records `design_review.setting_changed`.

With review off, marking a page as a design still works; only the review page, its writes, the two review MCP tools and `planning_guide` part `design` refuse, with `design_review_disabled`. The design tick, the rail toggle and the designs in Mock-ups are hidden.

## The mark

A design is an HTML attachment on a Feature with its own mark, separate from **Screen mock-up**. A page can have both. Set it:

- in the attach dialog, where re-uploading a design keeps its mark ticked and says "becomes v{n}";
- on the attachment, `POST api/attachments/{id}/design`;
- over MCP, with `design` on `attach_file` or `mark_attachment` ([mcp.md](mcp.md)).

Uploading a file with the same name makes a new version. The live row is the newest by `created_at`, and versions are numbered by row order. Marking records `attachment.design_marked`; marking a page raises the same change the screen mock-up mark does, so the lists refresh.

## Opening a design

A design opens in the existing viewer route, `/p/:key/design/mockups/:itemKey?file=<name>`: when the file is a design and review is on, the viewer shows the review page. There is no new route. The file's attachment address (`/p/:key/items/:itemKey/attachments/:attachmentId`), which a work item's side panel and shared links use, goes there too; with review off it shows the plain page. The page reads `GET api/projects/{projectId}/design/reviews/{itemKey}`; the Feature strip and the Mock-ups list show each design with its open-comment count and the number of asks still to answer.

## The frame and its policy

The design runs in a frame of its own, never the Mock-ups frame. The client calls `POST api/projects/{projectId}/design/reviews/{itemKey}/frame` for a token of kind `designFrame`, and the frame loads `/api/design-frames/{token}/{name}`. Its policy (`AntiFramingStartupFilter.DesignFramePolicy`) is:

```text
sandbox allow-scripts allow-forms; form-action 'none'; frame-ancestors 'self'
```

`allow-forms` is there because with `allow-scripts` alone the browser blocks a form before its submit event, so choice forms would do nothing; `form-action 'none'` stops a page posting anywhere. There is no `connect-src`, so a page can send out what it is told; that is accepted, because the panel sends the frame only the design's own answers.

One inline script is inserted before the last real `</body>` (at the end when there is none) of `text/html` responses on that route only, joined from three embedded files in `src/ShipLean.WebApi/Features/DesignReview/Frame/`: `bridge.js`, `choices.js` and `annotate.js`. A page that starts with a UTF-16 BOM is served unchanged, so the review script never runs there. `annotate.js` is adapted from Lavish's in-page annotation code (its selector builder, control bypass, text-range selection and shadow-root overlay), leaving out the layout audit, the load token, attachments, Mermaid and table helpers and revisions. `choices.js` keeps Lavish's page API: `window.lavish.queuePrompt` and `sendQueuedPrompts`, and `form[data-lavish-question]` choice forms ([third-party-notices.md](third-party-notices.md)).

## The messages

The frame and the panel talk only through `postMessage`, in an envelope `{ sl: 1, type, ... }`. The bridge ignores anything not from its parent or without `sl: 1`.

| Direction | `type` | Carries |
|---|---|---|
| frame to panel | `ready` | the frame has loaded |
| frame to panel | `choice` | `q`, `value`, `label`: an option picked for an ask (cut so the message stays under 16 KB) |
| frame to panel | `picked` | `anchor`, `rect`: a part clicked to comment on |
| frame to panel | `pin` | `id`: a pin clicked |
| frame to panel | `pins` | which pinned anchors the frame can find |
| frame to panel | `rect`, `scroll` | where a tracked part is, and the page's scroll |
| panel to frame | `answers` | the settled asks and the picks waiting for Confirm |
| panel to frame | `mode`, `clear`, `pins`, `track`, `goto` | start or stop picking, draw the pins, follow a part, scroll to one |

The panel's own scripts are the only thing that can confirm anything; the page cannot.

## Answers

A design names the decisions and questions it answers with `data-lavish-question="D<n>"` or `"Q<n>"`. The server scans the stored HTML for these and lists the ones that exist on the Feature (`DesignAskScan`). Picking an option puts a pending answer in the panel's **Answers** tab; it is recorded when the person presses **Confirm** (`POST api/work-items/{id}/design/answers`), as the decision, the question, or `none` when it names no ask, or names a D or Q that the live version does not contain or the Feature does not have. A `none` answer goes in the next batch to the agent. The answer posts the version on screen, not the newest. A settled ask offers no Confirm, and the server refuses one with a conflict and stores nothing; to change a settled decision use the decision's own Change on the Feature. Each confirm records `design_review.answer_confirmed` with `recorded`.

## Comments

Click any part of the design to comment on it, as in Lavish; choices, buttons and other controls still work. The frame draws the pin on the part; ShipLean draws the card beside it. Comments are stored in `design_comment`, modelled on code comments: the file name and version, a CSS selector, a text range, the quoted text and a short HTML snippet, with author, replies and resolved state (`api/work-items/{id}/design/comments`, with `/{commentId}/replies`, `/resolve` and `/reopen`). A pin's number is its position among the design's comments, oldest first, resolved included. The **Comments** tab lists every comment; clicking one scrolls the design to it.

Answers, comments and batches on a file that is not marked as a design return `not_a_design`.

A comment whose part is gone in a new version is **outdated**. Nothing is stored for it: the frame reports the anchors it cannot find, and the panel lists those comments as outdated with the words they quoted. The frame checks open comments only, so a resolved comment whose part is gone shows its dashed pin once someone selects it. There is no view of an older version. Anyone can reopen a resolved comment.

Commenting records `design_review.comment_added` (top-level comments only, with `by_uploader`) and `design_review.comment_reopened` (with `resolved_by_agent`).

## A new version

When a new version arrives, the page swaps in and keeps its place. If someone is writing a comment or has an answer waiting for Confirm, it waits and shows a button instead. `designReviewChanged` ([events.md](events.md)) tells open pages to refetch.

## The agent loop

With an agent connected, the **Agent** tab has **Send to agent**. Any project member sees it, and the batch is sent as the person who pressed it.

1. **The batch.** Everything new since the last batch, from everyone, is ticked; older open comments are listed, unticked. A message can go with it, and the tab says how many answers and comments it holds. `POST api/work-items/{id}/design/batches` writes a `design_batch` row (`sending`, then `working`) and records `design_review.batch_sent`. The batch text, links and reply format are rendered by code (`DesignBatchPrompt`) around the editable **Design guide** prompt ([prompts.md](prompts.md)); projects change the guide, not the batch format. Page text in the batch is wrapped as delimited data and the agent is told it is not instructions.
2. **The session.** A new agent session mode, `design` (`AgentSessionModes.Design`), with at most one live session per design (`ux_agent_session_live_design`). Between batches the session waits for input and no agent runs; agent-relay resumes it by session id. It does not block Start agent on the Feature, and ordinary item comments are not sent to it. A stopping session (`stop_requested_at` set) is not live, so the next Send after **End session** starts a fresh one. End records `design_review.session_ended` (`POST api/work-items/{id}/design/session/end`).
3. **Reading and returning.** The agent gets a download link for the current HTML (24 hours) and a one-use upload link, `PUT api/uploads/design` (24 hours), which works only while that design has a batch with the agent; a newer batch revokes the design's older upload links. The agent runs with no MCP access, so everything goes over those links. The upload makes the next version and records `design_review.version_returned`.
4. **The reply.** The agent ends with Markdown and one fenced `shiplean-design-reply` block: `{ "replies": [{ "comment": "<id>", "changed": true, "reply": "..." }], "summary": "..." }`. `changed: true` posts the reply and resolves the comment; `false` posts it and leaves the comment open. The same reply can be made over MCP with `reply_to_design`, and a design read with `design_review` ([mcp.md](mcp.md)); these record `design_review.replied` and `design_review.read`.
5. **Busy and refused.** A second sender while a batch is working sees `design_agent_busy`, and their items wait. With no agent connection on the project (none chosen, or the connection archived), the page has no Agent tab, no Send to agent and no next batch; replies the agent already made stay on their comments. A relay that is down hides nothing.

### Contract with agent-relay

- The relay runs a design session in a directory kept for it (made on the first turn, resumed by each later batch, removed on Stop or End, and when the session fails), with a fixed tool list (Read, Write, Edit, Glob, Grep, curl, ls, mkdir), no git, an empty HOME and no GitHub token.
- It acts only for people in `RELAY_ALLOWED_USERS`. A person not on it is refused: the relay answers with a fenced `shiplean-design-refusal` block, `{ "reason": "notAllowed", "message": "<sentence to show>" }`, exactly three lines and nothing else. ShipLean shows the message; on a later batch the session waits (an elicitation), on the first the session fails. Add collaborators who should use Send to agent to `RELAY_ALLOWED_USERS` on the relay.
- On a design Stop the relay drops every waiting turn. A prompt to an ended design session is refused with "agent-relay: this design session has ended. Start a new one." The directory is also removed at relay startup for failed or stopped sessions.
- ShipLean's design mode needs an agent-relay release that has it.

A design session's output stays off the Feature's comments.

## Measuring it

Per week, each next to what it can be compared with (events are in [analytics.md](analytics.md)):

| Question | Measure | Compared with |
|---|---|---|
| Do people settle decisions on the design? | `design_review.answer_confirmed` with `recorded` of `decision` or `question` | decisions and questions answered on the item page, on the same Features |
| Do other people take part? | designs with `design_review.comment_added` where `by_uploader` is false | `design_review.opened` by someone other than the uploader |
| Does the agent loop work? | `design_review.version_returned` | `design_review.batch_sent` |
| Does the agent resolve too soon? | `design_review.comment_reopened` where `resolved_by_agent` is true | comments the agent resolved |

`design_review.opened` is counted once per open, not on a re-mint for a new version.

## Seed data

The seed gives the SHIP project design review on, and SHIP-104 a design `review.html` with forms D4, D5 and Q2, open decisions D4 and D5, question Q2 and one comment on `#opt-card` (`db/seed/0017_ship_design_review.sql`).
