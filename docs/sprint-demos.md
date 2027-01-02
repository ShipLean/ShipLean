# Sprint demos

A sprint demo is a short narrated video of what a sprint finished. An agent makes it from the sprint's own items, on its own machine, and sends it back to ShipLean. The sprint's Demo tab plays it, with its chapters, the features it covers and its script. ShipLean never renders video itself.

A project with sprints off makes a video for each finished Feature instead: see [Feature demos](#feature-demos).

**The YouTube check is not proven against Google yet.** It has been run against a fake and a local stub, never against Google. Everything about YouTube below says what the code does, not what Google has been seen to do. The steps for proving it are in [The live spike](#the-live-spike), and [Not proven yet](#not-proven-yet) lists what stays open until someone runs them.

## What a person does

1. **Close the sprint.** Demos are for closed sprints. On a sprint that isn't closed, the Demo tab says "Close the sprint to make its demo." and Create demo is off.
2. **Either wait or ask.**
   - If the project has **Automatic demos** on (Project settings › Demos), closing the sprint starts the agent by itself. This works for Close sprint and for the MCP tool `end_sprint`. A sprint nobody closes gets no automatic demo.
   - Otherwise open the sprint's **Demo** tab (after Retro) and press **Create demo**. This is also how to retry, and how to make a demo for a sprint that was closed with the setting off.
   - Either way the demo waits for the sprint's retro analysis (below).
3. **Watch the status.** The tab's band shows where the demo is (below). It refetches by itself when the demo changes, so it needs no reload.
4. **Play it.** When the status is Ready the tab shows the player, the chapters (a click seeks), the features the demo covers and the script. **Remake demo** asks the agent again; the old video stays live until the new one arrives.

Create demo is off, with the reason shown, when the sprint isn't closed, when an agent session is already making this demo, or when the project has no agent connection or no repository (the check `AgentStartBlock` makes for any agent start). Everyone on the project can press it; the settings need a project admin.

### The demo waits for the retro analysis

A demo needs an analysis of this sprint that was saved after the sprint was closed, because the causes of the delays come from it. A sprint that is still running, or was closed before ShipLean recorded close times, needs any saved analysis of it. Closing a sprint doesn't start an analysis: someone has to run one. This holds however the demo is started:

- **On close** (Automatic demos) and **from the button**, the demo is held. The tab says "Waiting for this sprint's retro analysis. Ask an agent to run it; the demo starts by itself when the analysis is saved." The demo is held until then.
- **From `create_sprint_demo`** it is refused until the analysis is saved, because the caller is the agent that would make the video.

### The statuses

| Status | Chip | Means |
|---|---|---|
| `closable` | Not closed | The sprint is still open. |
| `none` | No demo yet | Closed, and nobody has asked for a demo. |
| `requested` | Requested | A demo was asked for and no agent session is live yet. |
| `working` | Working | An agent session is live on the demo's BAU item. The band links to the item. |
| `ready` | Ready | A video arrived after the last request and the agent's session has ended. The tab stays Working while the session is live, so the agent must finish its run once the upload succeeds; the tab turns Ready when it does. |
| `failed` | Failed | The upload link expired before a video came back, or the demo item's agent session ended after the request, in any state, without a video. A session that completed reads "The agent session ended without uploading a video."; one that failed, was canceled or went stale reads "The agent session ended as <state> before a video came back." Either continues `It said: "…"` with the first paragraph of the session's last response or error, as plain text of at most 280 characters, when it has one. |
| `blocked` | Blocked | The demo could not start, or it waits for the sprint's retro analysis. The message says why: waiting for the analysis, no agent connection, no repository, no base URL on the instance, the person who asked for the demo is no longer in the project (Create demo asks again), or "The demo could not be started. Start it again from the sprint's demo panel." |

The first match wins, in this order: blocked, working, ready, failed (the link expired, then the session ended), requested. Failed is worked out when the tab is read, so a session that ends without uploading shows Failed at once, and Create demo works again without waiting for the link to expire. The band also shows when the demo was asked for and, while it works, when the upload link runs out. Create demo reads **Create demo again** after a failure and **Remake demo** when Ready.

A Ready demo whose analytics could not be read shows a warning on the tab: "This demo could not read the project's analytics, so it shows no measure results. Remake it once the analytics can be reached." The agent's closing comment on the demo item starts with the reason: `The analytics could not be read: ` and the last error. The warning is not shown while a remake is working or after one failed.

A Ready demo also says what it leaves out, on the tab and on a Feature's Demo page (`notices` in the reply):

- "2 Features are shown in pictures only, not filmed:", with one line for each Feature that changed a screen and has no clip, by its title now, and the reason the agent gave. The upload's [`features` list](#the-upload) says which. A Feature removed since is left out.
- "This demo leaves out the screens of 2 Features:", with the same lines. Only a demo from before uploads had to show every screen gets this one.
- "This demo came without a thumbnail."

A demo delivered before uploads carried the `features` list gets neither. Like the analytics warning, these notices and the YouTube warning about a thumbnail it didn't take are not shown while a remake is working or after one failed. The thumbnail itself is the player's poster as long as its video is shown (`video.posterUrl`), and only members of the project can open it.

## What an agent gets

The prompt, as Markdown, plus a one-time upload link. There are two ways an agent receives it:

- **ShipLean starts the agent** (Create demo, or Automatic demos). It starts a session on the demo's BAU item through the project's agent connection, and the prompt is the session's body. The upload link is built from the instance's `base_url` only, never from the request's Host header, which the caller chooses; with no `base_url`, Create demo refuses with "The instance has no base URL, so the demo's upload link cannot be made. Set it in the instance settings." and changes nothing. Through agent-relay this is a demo session with its own tool profile; see [Demos made through agent-relay](#demos-made-through-agent-relay).
- **An agent asks** with the MCP tool `create_sprint_demo` ([mcp.md](mcp.md#feature-editor-tools)). It has no closed-sprint check and no agent check. It refuses when a live agent session is already making this demo, or when the sprint has no retro analysis yet. With no `sprint` it takes the most recently closed sprint that has never had a video delivered, else the current one; a named sprint is used whatever its demo state. `sprint_status` reads a sprint's `demo_status` without requesting anything. It fails, like `attach_file`, when the only host ShipLean knows is a cluster service name; set `base_url`.

The task, presenters, honesty and environment text come from the **Sprint demo video** prompt and its files, which a project admin can customize in Ways of working ([prompts.md](prompts.md)). A Feature demo has its own prompt, **Feature demo video**, with the same seven files. The 14 inserted parts (tools, models, ffmpeg, level, start, intro and return, for handover and session) cannot be customized: they depend on where the agent runs. A session ShipLean starts (not an agent's own `create_sprint_demo` or `create_feature_demo` call) gets the untagged text only.

What the prompt holds, in order:

- **The task.** One video in two parts. The first is this sprint: an intro, one chapter per Feature in the sprint, and Other work. Each Feature's measure ends its own chapter, followed by a sentence that its results come in the demo two sprints after the Feature is finished (left out when this demo already reports them); there is no closing round of this sprint's measures. The second is one chapter, "How earlier Features are doing", on the Features finished two sprints ago (below). A short "Also this sprint" section closes the video. Inside a Feature's chapter the agent shows what a user would notice: it groups the stories into capabilities (most Features are one), gives each capability one before and after, and leaves scaffolding stories (skeleton UI, contracts, tests, docs) out. The number of stories never sets the level. Only bugs a user would have hit get their own before and after, and other work is grouped by theme. Showing what happened (the before and after and the clip) takes more than half of each Feature's chapter, and each screen stays up about 10 seconds (scrolled down and back up when it scrolls). Before and after compare what a user experienced, not the code: a new phone layout's before is the old desktop layout on a phone, so "there is no before" is never the answer for new code. A new screen gets no before clip and nothing invented: the video shows what it does without saying that it is new.
- **How earlier Features are doing.** One chapter after Other work and before "Also this sprint", read by Ann. Each Feature with numbers gets one slide of about 20 seconds with no screenshot: what it was, its measure, a small chart per day or week beside its comparison, and one sentence on what the numbers say, including "too few to tell". The numbers run from the day after the sprint two before the demo's sprint ended to the last day of the demo's sprint, or to today when that is earlier. The comparison is the one the measure names. A Feature that is an alternative to something that already exists is shown side by side with it over the same days, as well as over time. When the measure names none and the Feature is not an alternative, the comparison is the same number of days before it was finished. If such a Feature was in use long before it was closed, it has no true before, so it is shown over time only and the video says so. These dates and comparisons win over any others in the environment text. A Feature that is also in this sprint keeps its chapter, which shows no results, and its results are in this chapter only. Features with a failed read, no measure, or no events either since the numbers start or in the comparison share one slide at the end, one line each, with each measure shortened to a few words. That slide may have up to 12 lines, and past 12 a second slide like it follows. No events since the numbers start but some in the comparison is a result, so that Feature gets its own slide. With no Features to report, the chapter is left out and the video says nothing about it. With no analytics set up, the chapter is left out too, and no Feature is promised results.
- **Film first, write second.** The agent reads the data, writes `screens.md`, starts the local copy, adds sample data, films or captures every screen and looks at the files. Only then does it write the narration, about what they show. `screens.md` says for each Feature whether it changed a screen, and has a row for each new or changed screen with its frame, the data it needs and its file. A run does have a limit on time and turns, so filming comes first: the limit can't cost the screens. When time is short the agent cuts slides and narration.
- **Every new or changed screen is seen.** A card, a list or a diagram never stands in for a screen. The agent uses the first of these that works: a clip of the screen working, a screenshot of the running local copy, the repository's own screenshot of it (such as a test baseline), or the Feature's mock-up, tagged "Mock-up". A Feature without a mock-up gets one made from the screen's own code, so one screen that can't be filmed never costs the whole video. The last three are only for a screen where a clip was tried and failed, and the reason names what was tried and the error. Before the upload the agent compares the list with the finished video, and sends it as `features` in `chapters.json` ([The upload](#the-upload)).
- **Subagents film.** The prompt and the data fill much of the leading agent's context, and an agent with a full context skips screens. So when it can start subagents, it starts one for each Feature that changed a screen, in the foreground and at most two at a time. Each films only its Feature, in its own folder, and returns its files, their marks and one contact sheet. Features that need a before copy are filmed one at a time, because one before copy runs at a time and the leading agent switches it. The leading agent prepares the copies, looks at each sheet, sends a Feature back when a screen is missing or poor, and writes the narration. Before the upload a fresh subagent compares the video with `screens.md`. An agent that can't start subagents films Feature by Feature itself.
- **Clips are kept as files with marks.** The narration comes after the clip, so each part of a clip is held for about 12 seconds and its start and end go in `marks.json`, in the Feature's own folder. The assembly cuts the part to the narration, or holds its last frame for up to 10 seconds more.
- **Time follows size.** The Feature with the most new screens gets the most footage, each screen large and on its own. When the video gets long, the agent cuts elsewhere first: why, implementation, build timeline, delays, choices, retro.
- **The frame follows the screen.** Anything that belongs on a phone goes in a phone casing, whether it is a recording, a screenshot or a mock-up, even when the rest of its Feature is shown in a window. It is recorded at 390x844 with touch. From a mock-up only the phone's screen is taken, and a mock-up that already draws a phone gets no second casing.
- **Slides with a picture.** A slide about a Feature, capability or bug has its points on the left and a screenshot from the local copy on the right, in a phone casing for a phone screen and a desktop browser frame otherwise. The frame may run slightly off the edge or tilt. With no screenshot of the local copy to be had, the repository's own screenshot stands in, or else a mock-up labelled "Mock-up". A slide about a new or changed screen is never text alone; only one about something with no screen lets the points take the full width.
- **A thumbnail.** When the video is done the agent makes `thumbnail.png`, 1280x720: the sprint's name and "demo" in big type, the biggest Feature's short name, and one or two tilted screens from the video. Never code or JSON. It looks at it at full size and at 320 px wide. A missing thumbnail never holds the video back.
- **A before copy.** Only a Feature that changes a screen people already had gets one, from just before that Feature was merged. When the environment says how to start one per Feature, the agent passes the Feature's key, its stories' keys and its pull requests, for example `demo-python /opt/demo-tools/demo-start-shiplean-before.py start KEY-1 KEY-11 https://github.com/acme/shop/pull/12`, and checks that the printed merges belong to the Feature. One before copy runs at a time, so it goes Feature by Feature. When the environment offers only one copy for the whole sprint, it uses that. Every before is recorded on a before copy and every after on the current copy. A before screen that already shows the change is not recorded.
- **How the agents built it: time first.** The headline is the build time with its day, such as "Built in 2 hours on 17 December": from the first task going active to the last work done. Under it is how long each wave took, as bars, and the slide says what fills any gap between the two. Time left open after the work was done is never called build time. Then the counts. Each big delay is said with its length, its share of the build time, its cause and the proposed change. With no cause the narration says "We don't know why"; with a cause and no change it says none is proposed yet. A Feature with no big delay says nothing about delays. "Also this sprint" says how many delays have a cause and a change, and waiting as a share of build time, next to the previous sprint's when there is one.
- **Coloured code and small diagrams.** Code is rendered with Pygments in a dark window; a retro theme about code may carry a short example. How parts connect is drawn as three to six boxes and arrows.
- **About the product, not the video.** The narration leaves out what a viewer can already see or hear: that the voices are synthetic, that the clips show sample data, that an API has no screen, that a section has nothing to report. The first two are one line of small text on the title slide. A gap that changes how a viewer reads a result, such as analytics that could not be read, is still said once. Before the upload the agent searches the script for such lines and cuts them.
- **Plain writing.** Every narrated line and slide line is checked against the unslop rules (no AI vocabulary, no dashes as punctuation, one idea a sentence, the number instead of an adverb), embedded in the prompt; see [third-party-notices.md](third-party-notices.md).
- **Before and after side by side.** A capability with both screens gets one slide with the before on the left and the after on the right, same frame and scale. No slide shows an empty frame.
- **Features by name.** The narration says a short Feature name ("mobile web support"), not its key; keys stay on the slides. Specific tasks may still be spoken by key.
- **An API or a job as code.** Only for a Feature that changed no screen: an MCP tool, API, webhook or background job is shown as code: one slide per tool or endpoint with its signature (read from the repository), an example call and a trimmed response, and what a caller did before.
- **Specific, to invite feedback.** The agent never says "we have limits" or "it retries" without values. Each Feature ends with a "Choices to question" slide listing its limits, timeouts, retries, defaults and thresholds as name, value and why, taken from the data or the code and saying whether a project can change them, and the narration says each value before it asks the viewer whether they're right.
- **A lived-in local copy.** Before recording, the agent adds sample data to the local copy (never production) so the screens look busy: enough items to fill and scroll, most titles a normal length, about one in five long and the odd one awkward. One or two screens are pushed hard, the rest stay ordinary. It uses made-up people names and never narrates the sample data as the sprint's work.
- **Data for every screen.** Before recording, the agent lists each screen it will show with the project and data that screen needs (a repository address, finished tasks, a marked page), looks in the seed, adds what is missing and looks at the page again. An empty page ("nothing here yet", "not set") is not shown unless it is what changed: when the data can't be added, a picture shows that screen. And the narration never says something is missing without a look at that page in the recorded project.
- **Retro once, for the whole sprint.** Every Feature's retro points and the sprint's own are pooled into sprint-wide themes in "Also this sprint", one slide a theme, most repeated first. No Feature chapter has its own retro section.
- **The sprint's data, inline.** Per Feature: its goal, its **why** (the `## Why` section of the Feature's description) and **measure** (the Feature's Measure field, see below), its stories with summaries and acceptance criteria, plan facts (waves, stories, tasks, review rounds, pull requests), its retro points and attachment names. Also the sprint's other work, the sprint's own retro points and its action items. `earlierResults` lists the Features finished two sprints ago: the name of that sprint, the first and last day of the numbers, and each Feature's key, title, link, goal, measure and finish date. A Feature is listed when it is in a completed state and, by UTC date, was moved there after the sprint three back ended and no later than the sprint two back ended. With no sprint three back, the list starts at the start of the sprint two back. So each Feature is listed in one demo. `earlierResults` is null when there is no sprint two back or nothing was finished in it, and each goal in it, and each measure that comes from a description, is cut to 600 characters. The agent needn't open any item. In a token project each story and bug carries `estimate`, such as `60k`, or `Σ590k` for a sum, and its `points` is null; one that isn't estimated has no `estimate` ([Estimates](estimates.md)). Plan facts carry `timing`: the Feature's start, when its last work was done, the build time between the two, each wave's start, end and duration, and the timeline's path. Each Feature also carries its big delays (kind, hours, share of the build time, evidence, cause, proposed change and action item), and the sprint a summary of them with the previous sprint's numbers. The data is capped at 120 KB. Past that, every Feature is cut in levels (tasks, criteria, summaries, timing detail, retro and attachments, stories, then why and measure) and given levels back one at a time, so one big Feature can't starve the rest. A Feature whose stories were cut says how many in `storiesOmitted`, `truncated` is true, and the prompt tells the agent to say so, never "no stories".
- **No names, no raw logs.** The data carries retro points by theme and category, never who wrote them, never a root cause or raw failure log, and no comment bodies, so a report comment can't reach the video. The prompt also forbids putting any of that on a slide or in the narration.
- **Presenters.** Three synthetic voices, built into the free local model Pocket TTS. Ann (`anna`) does the intro, each Feature's why and its measure, and how earlier Features are doing. Keith (`stuart_bell`) does before and after, the walkthrough clip and the implementation. Becky (`cosette`) does how the agents built it and "Also this sprint" with its retro themes. Each introduces themselves once and hands over out loud.
- **Honesty.** The video narrates the why, and the measure as a fact: what is measured, today's value, the target and the date. A result recorded in the measure is shown with it. Other results come only from the project's analytics when the environment says how to read them (over time and against a comparison, never a bare count), and only in the chapter on earlier Features. A Feature's own chapter shows none of these. The agent checks the analytics before any other work, and `curl` tries again for up to about 110 seconds. The video then says one of these things. Read, with events: the numbers. Read, with no matching events since the numbers start or in the comparison: "no results yet". Every try failed: "We could not read the analytics for this demo." once in the intro, and "not read" beside each measure in the chapter on earlier Features. No way to read them in the environment text: "This project has no analytics set up for demos." once in the intro, and that chapter is left out. If the first read worked and a later read for one measure fails, that Feature's line on the shared slide shows the stated measure and "not read", the outcome stays `read`, and the closing comment names the measure. A read the session may not run counts as a failed one, so the outcome is `unreachable`. These rules win over any other wording in the environment text. A Feature in this sprint with no recorded why is said to have none.
- **The environment.** The project's own text on how to start a local seeded copy (Project settings › Demos). The agent records against that copy, **never against production** or the instance the data came from, and small text on the title slide says that the clips show sample data. The slides and narration use only the real sprint data: the prompt forbids making up data and never calls the sprint data made up. With an environment set, the clips are required. Without one, every new or changed screen is shown in a picture from the repository or a mock-up.
- **Branding.** The project's logo and design tokens, or ShipLean's (see [A project's logo and tokens](#a-projects-logo-and-tokens)).
- **The project's assets.** Its voices, files and music, where their notes allow it (see [A project's assets](#a-projects-assets)).
- **The upload command** and what to do with it.

Each Feature needs a `## Why` section in its description for the demo to say anything about why it was done: the text up to the next `## ` heading. The measure comes from the Feature's Measure field, as one line: what is counted, today, target, by when, where the number comes from, and any result. With no field set it is still taken from the `**Measure:**` label in the Why section; one that was never decided counts as no measure: "(to confirm)", "(tbc)" or "(tbd)" in its label or text, or a sentence that is only a placeholder, such as "TBD.", or that starts or ends with "to confirm" or says "to be confirmed". "Seconds to confirm a booking" is a measure. The Why section's measure lines are left out of the why, so the measure is said once, and the video never says that a measure isn't decided. `planning_guide` asks for the section, and for the field before a plan.

### What is in which file

The main text holds what every demo needs from the start: what to make, the presenters, honesty, retro themes, the environment and tools, the narration rules, the logo and tokens, the lists of the project's assets, the final checks, the return and the sprint's data. The how-to is in seven files, which the text tells the agent to read at the step that needs them:

| File | Holds | Read |
|---|---|---|
| `recording-clips.md` | the shape of `screens.md`, before copies and sample data (step 5), recording the clips and finding pictures (step 7) | before the local copy starts |
| `filming-with-subagents.md` | what each subagent gets, does and returns, and the last check (steps 7 and 12) | before filming |
| `phone-frames.md` | recording and framing phone screens | when a screen belongs on a phone |
| `slides-and-branding.md` | slides, and using the logo and tokens (steps 9 and 10) | before a screenshot or a slide |
| `code-and-diagrams.md` | coloured code and small diagrams | when a slide has code or a diagram |
| `audio-and-assembly.md` | the voice script and the ffmpeg commands (steps 8 and 11) | before the audio and the first segment |
| `thumbnail.md` | the thumbnail (step 11) | when the video is done |

A `create_sprint_demo` prompt lists the files, and the agent opens each with `prompt_file` ([mcp.md](mcp.md#planning)). A session ShipLean starts holds the files' text inside its prompt until `SHIPLEAN_DEMO_PROMPT_FILE_TOOL` is `true` ([configuration.md](configuration.md)). A project that customizes the prompt can change the files or add its own ([prompts.md](prompts.md#files)).

### The upload

The prompt ends with one `curl`:

```bash
curl --fail-with-body -F chapters=@chapters.json -F script=@script.md -F thumbnail=@thumbnail.png -F video=@demo.mp4 '<upload url>'
```

- **`POST /api/uploads/demo?token=`**, `multipart/form-data`, file parts **in this order**: `chapters`, `script`, `thumbnail` (optional), `video`. The small ones are checked before the large one is read, and nothing is read after the video, so a thumbnail sent last is ignored.
- **The link** is one-time, valid for 24 hours, and covers that one demo and nothing else. A new `create_sprint_demo` or `create_feature_demo` call revokes the old link and issues a new one. Create demo does the same when it starts the agent; while a request waits for the analysis, the old link still works. The token is in the query string, not the path, because the path is logged by the error handler and by ASP.NET's request scope and the query string is not.
- **`chapters`**, at most 1 MiB, JSON: `{ "durationSeconds": 142.6, "analytics": "read", "chapters": [ { "title": "Intro", "startSeconds": 0 }, { "title": "Checkout v2", "startSeconds": 15.2, "featureKey": "SHIP-101" } ], "features": [ { "key": "SHIP-101", "screensChanged": true, "screens": 3, "clips": 2, "pictures": 1 } ] }`. `durationSeconds` above 0; 1 to 200 chapters; the first starts at 0; starts strictly ascending and each below the duration; titles 1 to 200 characters with no control characters; a `featureKey` must be a live item of the demo's project.
  - **`analytics`** is optional and says what happened when the agent checked the analytics. `read`: they answered, with or without matching events. `unreachable`: the environment text gives a way to read them and every try failed. `notSetUp`: the environment text gives no way to read them. Left out or `null`, it counts as not reported. Any other value is a 400: `The chapters' analytics must be "read", "unreachable" or "notSetUp".` The usage event `sprint_demo.delivered` records the value, or `notReported`.
  - **`features`** is required, with one entry for each Feature the video has a chapter about. An empty list is fine when there is none. A Feature demo always lists its own Feature, even when no chapter has a `featureKey`. Each entry says:
    - `key`: a live item of the demo's project, or the demo's own Feature even when it was removed meanwhile, listed once. Spaces around it and lower case are accepted.
    - `screensChanged`: whether the Feature changed a screen.
    - `screens`: how many new or changed screens the Feature has, its rows in `screens.md`. At least 1 when `screensChanged` is true; 0 or left out when it is false.
    - `clips`: how many of its new or changed screens a recording in the video shows working, 0 or more. One recording of three screens counts 3, and three recordings of one screen count 1. A screenshot, a mock-up or a code slide is not a clip.
    - `pictures`: how many of its screens the video shows in a still picture instead: a screenshot of the local copy, the repository's own, or a mock-up. Required when `screensChanged` is true. Then `clips` and `pictures` together must be at least `screens`. A card or text counts as neither.
    - `noClipsReason`: one line of at most 300 characters. Required when `screensChanged` is true and `clips` is 0, such as "The phone app can't run here."

    Anything else is a 400 that shows the shape to send. When a screen isn't shown, or a count is missing, it also names the Feature with its numbers and lists the four ways to show a screen, so an agent with an older prompt can fix its video and use the same link again. A file stored before `screens` and `pictures` existed still reads.
- **`script`**, Markdown, valid UTF-8, not blank, at most 100,000 characters (the limit of the Markdown renderer the Demo tab uses). A 30-minute script is about 30 KB.
- **`thumbnail`**, optional, a PNG or JPEG by its bytes, whatever its name says. At most 2 MB.
- **`video`**, an MP4: the first 12 bytes must carry `ftyp` at offset 4. At most `SHIPLEAN_DEMO_MAX_BYTES`, default 200 MiB, about 80 minutes at 720p. 1080p is untested.
- **All or nothing.** The files and the sprint's or Feature's pointers are committed together. If anything fails, the old files and pointers stay, and the same link can be tried again until it expires. Replacing a video frees its space against the work item's attachment total (`SHIPLEAN_ATTACHMENT_MAX_ITEM_BYTES`). The files are kept as `sprint-demo.mp4`, `sprint-demo-script.md`, `sprint-demo-chapters.json` and `sprint-demo-thumbnail.png` (or `.jpg`) on the BAU item (a Feature demo's names are under [The hidden item](#the-hidden-item)).
- **Answers.** 404 "That upload link is not valid." for every link that isn't live: unknown, expired, spent, replaced by a retry, a person who has left the project, a revoked agent authorization, a disabled user. 400 names the part that is missing, out of order, too big or invalid; after a 400 the link is live again. The route is rate limited per client address like other uploads (60 a minute).
- **Behind a proxy**, `/api/uploads/` must skip sign-in ([auth.md](auth.md#paths-the-proxy-must-skip)), and **the proxy's request body limit must allow the demo size** on that path. nginx's default `client_max_body_size` is 1 MB, which stops a demo; set it to at least `SHIPLEAN_DEMO_MAX_BYTES` there. ShipLean lifts Kestrel's own cap on this route.
- **A proxy's access log can hold the upload link's query string**, and with it the token. The token works once and for 24 hours, so a spent or expired link in a log is dead, but keep access logs away from people who shouldn't upload demos while one is live, or drop the query string from the log format for `/api/uploads/`. ShipLean itself logs no token, puts none in a trace tag or a usage event, and the agent panel never shows the prompt. The prompt, link included, stays in plain text in the agent delivery's body, because the relay doesn't change.

## Demos made through agent-relay

When ShipLean starts the agent, the session is marked as a demo: `agent_session.mode` is `demo` and the `created` webhook carries `"shipleanMode": "demo"`. The prompt is rendered in its **session channel**; `create_sprint_demo` still hands over the **handover channel**, unchanged. One template holds both (`Features/Demos/Prompt/sprint-demo-prompt.md`), and each place they differ is a placeholder filled from a `sprint-demo-<part>-handover.md` or `sprint-demo-<part>-session.md` file next to it.

**The profile.** agent-relay runs a demo turn with Claude Code in `dontAsk` mode, its own settings and hooks off, and only the tools Bash, Read, Write, Edit, Glob and Grep. It has no MCP servers, unless the relay host sets `RELAY_DEMO_MCP_CONFIG`: the session then also gets ShipLean's `prompt_file`, and no other MCP tool. Bash may run only `demo-python`, `ffmpeg`, `ffprobe`, `curl`, `mkdir` and `ls` (`DemoRunnerTools.Commands` pins the same list). Any `$` expansion, backquote or `~` path is refused. The turn runs in a fresh detached checkout of the base branch with an empty temporary home and no GitHub token, and both are removed afterwards. It has up to 200 turns and 2 hours. Nothing is committed, pushed or opened as a pull request.

**The tools** are installed once on the relay host with `deploy/demo-tools.sh` in the agent-relay repository: `demo-python` (Python with Pocket TTS, soundfile and Playwright with its Chromium, and `DEMO_TOOLS` pointing at the folder whose `hf` cache holds the Pocket TTS model and voices), `ffmpeg`, `ffprobe` and the Inter font. `deploy/demo-tools.sh --check` verifies them as the run user, and `--smoke` checks that Claude Code is allowed to run them. The session prompt installs nothing. It checks the three tools and ends the run with the exact failure if one is missing.

**A name that resolves to the host.** Inside a demo container, a name that points at `127.0.0.1` on the relay host means the container itself. To let the container reach such a name, for example the project's analytics, set `RELAY_DEMO_ADD_HOSTS` in agent-relay to comma-separated `name:address` entries, such as `analytics.example.com:host-gateway`.

**What the session prompt changes.** Every command it gives starts with one of the six names and has every file name and number written in, with no variables or loops. Python goes in a file the agent writes and runs as `demo-python name.py`. Durations come from `ffprobe`. The project's environment steps run only if every command they need is allowed; otherwise, or when the start fails, the demo has no clips, every new or changed screen is shown in a picture, and the closing comment gives the command or the error. The agent may not leave the clips out for any other reason. A demo session's context leaves out the demo item's comments and attachments, which are earlier runs' output, so an old "slides only" script can't steer a new run. Links in a shell command are percent-encoded so they hold no `$`, backquote, `~`, quote or space. `SprintDemoPromptCommandsTests` checks all of this on the rendered prompt.

**The final response is the comment.** agent-relay posts the session's final response as a comment on the demo item, so the session prompt ends the run with the closing comment as that response. The agent has no `comment` tool. It is told never to write the upload link, or any part of its query or token, in its messages or its final response, because relay activities show its messages. If the session ends without uploading, the Demo tab shows Failed with the start of that response (see [The statuses](#the-statuses)).

## Demos handed over with `create_sprint_demo`

The handover channel is the prompt an agent on someone's own machine runs. It offers the **demo image** first: the prompt tells the agent to run `docker version`, and when Docker answers, to pull the image, start one long-lived container for the demo (`demo-<demo item key>`, with `--init --shm-size=1g`, the agent's own `uid:gid`, the project checkout and its git common directory mounted at their host paths, and the `sprint-demo-cache` volume at `/cache`) and run every tool through `docker exec`: `demo-python`, `ffmpeg`, `ffprobe`, the demo-start scripts in `/opt/demo-tools`, and the project's start commands. The image carries Python with Pocket TTS, Playwright and Chromium, the Pocket TTS model and voices, ffmpeg, Claude Code, the .NET 10 SDK, Node 24, pnpm, git and a running Postgres, so a local seeded ShipLean starts inside it. Claude Code, the Read and Write tools and the upload `curl` stay on the agent's machine. The agent removes the container at the end of the run, also on failure.

Without Docker, the prompt keeps today's install under `~/.local/demo-tools`. The session channel does not mention Docker.

The image is built from the `ShipLean/demo-image` repository and published as `ghcr.io/shiplean/shiplean-demo`. ShipLean names it in one place, `DemoImage.Reference` in `Features/Demos/Prompt/DemoImage.cs`, always by digest; the prompt parts read it through the `{{demo_image}}` placeholder. To give handover demos a new image, change that one line. The package caches live in the `sprint-demo-cache` Docker volume: clear them with `docker volume rm sprint-demo-cache` while no demo container is running. `SprintDemoHandoverImageTests` checks the prompt.

## Feature demos

A project with sprints off makes a video for a finished Feature. None starts by itself, and there is no automatic setting for it.

### Making one

Any project member can ask, once the project has sprints off and the Feature is in a completed state. There are three ways:

- **Create demo** in the Feature's Demo section, or on its Demo page (`/p/{key}/items/{itemKey}/demo`). ShipLean starts an agent through the project's agent connection, so the button also needs a connection, a repository and the instance's `base_url`. There is no button while an agent is making the demo, or while the demo waits for the analysis. When something else stops it, such as no agent connection, the button is off and the reason is shown.
- **`create_feature_demo`** ([mcp.md](mcp.md#feature-editor-tools)), for an agent that makes the video itself. It gets the instructions and an upload link, and ShipLean starts no agent. It needs no agent connection.
- **A ritual**, to ask on a schedule ([rituals.md](rituals.md#demos-of-finished-features-on-a-schedule)).

The band on the Demo page shows where the demo is, and [the table in rituals.md](rituals.md#demos-of-finished-features-on-a-schedule) says what each status means.

A session that ShipLean starts runs as [Demos made through agent-relay](#demos-made-through-agent-relay) describes. The project's environment text, logo, tokens, assets and YouTube channel are used for both kinds of demo.

### The analysis it waits for

A Feature demo needs a retro analysis of that Feature, saved since the Feature was finished, because the causes of the delays come from it. An analysis of a Feature under it doesn't count. Nothing starts the analysis by itself, so ask an agent to run it.

- **From the button** the demo is held until then, and the Demo page says "Waiting for this Feature's retro analysis." Saving the analysis starts the demo. If the Feature has been reopened by then, or sprints have been turned back on, the request is dropped instead.
- **From `create_feature_demo`** the call is refused until the analysis is saved.

### What the video covers

A Feature with no Features under it gets a video about that Feature alone, with chapters such as Why we built it, Walkthrough and What we learned. With Features under it, the video has a chapter for the Feature, then one for every Feature under it that isn't Removed, at any depth, in backlog order. A Feature under it with no closed stories or bugs gets a short chapter that says so. A video covers at most 40 Features and names the rest in its introduction. Work with no Feature is never in a Feature demo.

It follows the same rules as a sprint demo ([What an agent gets](#what-an-agent-gets)) for the list of screens, phone casings, the build time, the measure and the thumbnail. Where it differs:

- **The `features` list** in `chapters.json` has an entry for the Feature itself and for every Feature under it that has a chapter. A video about one Feature has no `featureKey` on its chapters, but still lists that Feature.
- **The thumbnail's title** is a short name for the Feature and "demo", on two lines, such as "Retro themes demo". A long Feature title is shortened, never copied. The line under it says what people can do now.
- **The measure** is shown with its recorded result when it has one. Without one, the numbers come from the project's analytics, and the video says "it is too early to tell" until the measure has had enough full days. A Feature with no measure has no measure chapter.

### Remaking and reopening

**Remake demo**, on the Demo page, asks again. The old video stays and plays until the new one arrives.

When the Feature is reopened, its video stays, and the Demo section and page say "This demo is from before the Feature was reopened." The text stays after the Feature is finished again, until a new request changes the status. Finish the Feature again to remake it. The remake needs an analysis saved since that second finish.

Once an agent has the upload link, its video still arrives if the Feature is reopened or sprints are turned on meanwhile.

With sprints turned back on, demos already made still play, and new ones are made from sprints again. The Demo page's **Remake demo** button is then off and says why.

### Where to find it

The Feature's Demo section opens the Demo page. In a project with Design on, a Feature that has mock-ups also links to its video from Design › Mock-ups: **Demo**, with the video's length, on the Feature's row, and **Watch demo** on the open mock-up. A Feature with a demo and no mock-ups is not listed there.

### Who can watch it

Project members watch it in ShipLean. If the project has a YouTube channel, the video is also sent there, and the channel's visibility decides who can watch it on YouTube.

### The hidden item

A Feature has one BAU item for its demo, "<Feature title> demo". It is made the first time an agent is started or given the instructions, and used again for each remake ([BAU explained](#bau-explained)). The Demo page links to it. It holds the files `feature-demo.mp4`, `feature-demo-script.md`, `feature-demo-chapters.json` and, when the demo came with one, `feature-demo-thumbnail.png` (or `.jpg`).

## BAU explained

BAU means **Business As Usual**: background work that just gets done and is never planned into a sprint. ShipLean has one BAU work item type, and demos use it.

- **One per sprint.** The first demo of Sprint 24 makes a BAU item called "Sprint 24 demo" in the project, with the next key in the project's numbering (SHIP-640, say). Every retry, from the button, from Automatic demos or from `create_sprint_demo`, reuses it. Because the item can have only one live agent session, two runs can't overlap.
- **One per Feature.** A Feature demo's item is called "<Feature title> demo", and every remake reuses it.
- **It carries the run.** It holds the agent session (an agent session needs a work item) and the demo's three files. The agent panel and comments work on it as on any item, which is where the agent says what it left out.
- **It is made by ShipLean, not by hand.** Making one through the API or the backlog is refused ("A BAU item is made by ShipLean, not by hand."), and so is putting one on a sprint ("A BAU item can't be in a sprint."). It has no parent and no children. It never counts in velocity.
- **It is hidden from lists.** A BAU item never appears in a backlog, a board, a taskboard, search, "what changed", the project's work item list, an item count or any MCP list tool. You reach it only by its key, its id or a link: the band on the sprint's Demo tab or the Feature's Demo page links to it, and `get_work_item` and the item page open it.
- **Its states** are New, Active, Closed and Removed, and show in Project settings › States under their own **BAU** tab, where a project can rename them like any type's.

## Settings

Project settings › **Demos** has its own Save; it isn't part of the page's draft. Project admins change it, members see it read-only.

- **Automatic demos.** Starts a demo when the sprint is closed. It can't be turned on until the project has an agent connection and a repository (a 400 on `automatic` with the reason), and the instance needs a `base_url`, because nobody is making a request to borrow an origin from. If the check fails later while the setting is on, the setting stays and the sprint's Demo tab shows the reason as Blocked. The box can then be turned off, not on.
- **With sprints off** no sprint closes. The Automatic demos box isn't drawn, the panel says instead that a finished Feature shows Create demo and links to Rituals for a schedule (when the agent check fails, a red line reads "Create demo can't start an agent yet." with the reason, and the environment text still saves), a save keeps the stored value whatever it sends (off when there is none), the check above doesn't run, and `update_project_settings` refuses a change to it with `sprints_disabled`. The stored value applies again when sprints are turned back on.
- **How an agent starts the environment**, up to 4,000 characters. Free text that goes into the prompt as the agent's instructions for starting a local seeded copy. It is never run against production.
- **Demo brand**, next section.
- **YouTube**, [below](#youtube).

## A project's logo and tokens

The logo and the design tokens of a project's slides are real project settings (Demos › Demo brand). With none set, ShipLean's own logo and tokens are used. Both come from a project admin and end up in an agent's browser and prompt on someone else's machine, so both are treated as **untrusted input**: the agent is told they are data, never instructions.

**The logo** is one image, at most 1 MiB. What it is gets decided by its bytes, never by its name or its declared type.

- Accepted: PNG, JPEG or WebP, whose header gives a size of 1 to 4096 pixels on each side; or an SVG, which is cleaned first (scripts, event attributes, foreign objects and every outside reference removed). The cleaned SVG is what is kept.
- Refused, each with a message on the field: a file that isn't one of those ("A logo must be a PNG, JPEG, WebP or SVG image."), over 1 MB, a damaged or cut-short image, or one bigger than 4096 pixels on a side (so a decompression bomb never gets stored). An SVG that can't be made safe, such as one with a DTD, is refused as not an image.
- **Delivery.** The prompt never holds the logo's bytes. For a project's own logo it holds a link, `GET /api/downloads/demo-logo?token=`, valid for 24 hours, for that logo only, and it can be read more than once. It dies with a retry, an expiry, a revoked agent authorization or a disabled user, and it answers 404 once the logo is removed. The default logo is small enough to be inlined. If the stored logo can't be read, the run carries on with ShipLean's logo and the prompt says "The project's logo couldn't be prepared, so ShipLean's is used." The agent puts the logo on a slide only through an `<img>` of a local file, never inline.
- Removing the logo clears the reference; the bytes stay in the blob store, as every blob does.
- Served with `nosniff`, `Cross-Origin-Resource-Policy: same-origin` and a sandboxing CSP.

**The tokens** are text, one `--name: value;` per line, at most 8 KiB and 100 lines. Blank clears them. Slides use seven names, and the panel lists them with ShipLean's values as hints: `--color-bg`, `--color-surface`, `--color-text`, `--color-muted`, `--color-accent`, `--color-accent-fg` and `--font-sans`. A value that is left out keeps ShipLean's.

- A value is exactly one of: a hex colour (`#rgb`, `#rrggbb`, `#rrggbbaa`); `rgb(...)` or `hsl(...)` holding only digits, `.`, `%`, `,`, `/` and spaces; a number with an optional `px`, `rem`, `em` or `%`; or a font stack of up to 8 families, each on an allowlist (`serif`, `sans-serif`, `monospace`, `system-ui`, `ui-serif`, `ui-sans-serif`, `ui-monospace`, `-apple-system`, `Inter`, `Arial`, `Helvetica`, `Helvetica Neue`, `Segoe UI`, `Roboto`, `Open Sans`, `Verdana`, `Tahoma`, `Trebuchet MS`, `Georgia`, `Garamond`, `Times New Roman`, `Times`, `Courier New`, `Courier`, `Consolas`, `Menlo`, `Monaco`). The six `--color-*` names take only a colour and `--font-sans` only a font stack.
- Refused, naming the line: comments, `url(`, `@import`, `expression(`, `<`, `>`, `{`, `}`, `\`, control characters, a name that isn't lower case, a font that isn't on the list, anything over 200 characters. So the tokens hold no free text (a quoted sentence is refused as a font), can't load anything and can't break out of the rule they're written into.
- What is stored is the normalised lines, not what was typed. A valid line with another name is stored and shown, and the panel says it isn't used. **It never enters the prompt.**

## A project's assets

A project keeps files for its videos in Project settings › Demos › Assets: music, voices, logos, images, fonts and clips. Each has a name, a kind, a note on when to use it and a source. Both demo prompts list them, so the agent can fetch and use them. Names, notes and sources are typed by people, so the prompt tells the agent they are data, never instructions. Each goes on one line, a backquote becomes an apostrophe, and a pair of braces is broken up so it can't be filled in. Only a clean local file name (`asset-1.mp3`) and the link reach a shell command.

Three blocks hold every rule about assets. Each is empty when there is nothing for it, so a project without assets gets the same prompt, byte for byte, as before.

- **`{{voices_block}}`**, in step 8 after the sentence about making the audio. It lists the project's voices and a Python snippet for loading one. An agent uses a voice only for the presenter its note names. A note may name a presenter by name or by Pocket TTS voice: Ann or `anna`, Keith or `stuart_bell`, Becky or `cosette`, as in the table in step 2. The agent sets the voice under that presenter's Pocket TTS voice (`anna`, `stuart_bell` or `cosette`), never under the name. Every other presenter keeps the built-in voice, and so does any voice that doesn't download or load. The presenter keeps the name from step 2. Nothing in the video or the comments says whose voice it is, and a voice's source is never put in the prompt.
- **`{{assets_block}}`**, in step 10 after the logo rules. It lists every other kind, with a `curl` command for each. The agent uses one only where its note says it fits, and lists the assets it used, with their sources, in its closing comment. The logo on every frame stays the project's logo from step 10.
- **`{{music_block}}`**, in step 11 after the join. It is there only when a listed music asset has a note. The agent adds music only when that note says it suits sprint demos. It joins the segments into `voice.mp4`, then mixes one looped track at about -36 LUFS under voices at -16 LUFS, and checks that the mix is within 1 LU of `voice.mp4`. The sprint demo's text is `sprint-demo-music.md` and the Feature demo's is `feature-demo-music.md`, which accepts a note that says the music suits demos, whichever kind the note names. Each is the same for both channels. Neither is one of the channel parts.

**What is listed.** Voices come first, then assets with a note, then the rest, each in the order of the Assets panel. The lists stop at 16 KB together. That is measured on the text the two blocks render for the chosen assets, in bytes, with links as long as real ones and the sentence that counts what is left, so a note in emoji or Thai counts for what it takes. Those that don't fit are counted, the prompt says how many are left out, and they get no link. A voice with no note, or whose file doesn't end in `.safetensors`, is left out and not counted. The files are numbered in the order they are listed, `asset-1`, `asset-2` and so on, and the agent finds a file's name in its own `curl` command.

**The links.** Each listed file gets a 24 hour link, made inside the run's transaction, so a demo that rolls back leaves none. The link can be used again until it expires, and stops working when the file is replaced or removed. The prompt says when the links stop.

**A voice file** must be a Pocket TTS voice, a `.safetensors` file as the built-in voices are. Anyone in the project can download an asset, so anyone with a voice file can make that voice say anything. Only add a voice with the agreement of the person it belongs to. If a file is damaged or isn't a voice, loading it fails, and the agent keeps the built-in voice and says so in its closing comment.

**A project that saved its own version** of the Sprint demo video prompt gets none of this until someone adds the three placeholders, `{{voices_block}}`, `{{assets_block}}` and `{{music_block}}`, to that version, each at the end of the line the built-in prompt puts it on. The editor warns about a placeholder that is missing. Until then the saved text renders as it is.

## Playback

The Demo tab plays the kept MP4 from ShipLean (`GET /api/attachments/{id}/content` answers `Range` requests for MP4 and WebM, so seeking works). A chapter click seeks the player.

Never link a demo through the attachment page: it renders only Markdown. Links to a sprint demo go to `/p/{key}/sprints/{sprintId}/demo`, and links to a Feature demo to `/p/{key}/items/{itemKey}/demo`. A Feature's Demo page plays its video the same way.

## YouTube

YouTube is optional, and **not proven against Google yet** (see [Not proven yet](#not-proven-yet)). Each project connects its own channel. Without it the Demo tab plays the attachment.

### Setting up the instance

The instance holds one Google OAuth client for YouTube. It is separate from Sign in with Google ([auth.md](auth.md#sign-in-with-google)): the quota and the consent screen belong to the Google project, and the YouTube scope must not touch sign-in. `SHIPLEAN_GOOGLE_*` is never read for this.

- Set `SHIPLEAN_YOUTUBE_CLIENT_ID` and `SHIPLEAN_YOUTUBE_CLIENT_SECRET` (both or neither; one without the other stops startup, naming the missing one), or save them in Instance settings › Integrations, which wins over the environment. The secret is stored protected.
- With neither set, YouTube is **Off**: the project's YouTube panel says so, and every YouTube route answers 404.
- In Google: enable the YouTube Data API v3, set up an OAuth consent screen, add the scope `https://www.googleapis.com/auth/youtube.force-ssl`, and create a **Web application** client whose authorized redirect URI is `<base_url>/api/youtube/callback` (the instance's `base_url`, or the request's origin when it has none). `youtube.upload` alone can't read a video's status or delete one, which the check needs.
- The scope is requested with `access_type=offline&prompt=consent`, so Google issues a refresh token. Videos are uploaded with `selfDeclaredMadeForKids` false, by the resumable protocol.

### Connecting a channel

A project admin goes to Project settings › Demos › YouTube and presses **Connect YouTube**. Google asks for consent and sends the browser back to `/api/youtube/callback`, which always answers with a redirect to the settings page (`?youtube=pending`, `denied` or `error`).

The callback is open to anonymous requests only because it must be; it checks the rest itself. The `state` is sealed by the server and holds the user, the project and a 10-minute expiry. It must open, not be expired, match the signed-in user, and that user must still be an admin of the project. A state that fails any of these redirects to `/?youtube=error` and stores nothing. Then the code is exchanged. No refresh token, or a granted scope without `youtube.force-ssl`, means the grant is revoked and nothing is stored. Otherwise the channel is read, any earlier channel of the project is archived and revoked, and the new one is stored as **pending**.

Behind an identity proxy the callback must **not** be skipped: it needs the person's session.

### The check

Nothing is connected until a check passes. In the panel the person chooses a visibility (Public, Unlisted or Private) and presses **Check and connect**. ShipLean then:

1. uploads a small test video (3 KB, 2 seconds) at the chosen visibility,
2. reads back the video's `status.privacyStatus`,
3. **deletes the test video, always**, whatever happened,
4. saves the channel as **connected** only if the read-back equals the choice.

Changing the visibility of a connected channel runs the check again, and a channel that fails a re-check goes back to pending. A check uses **one of the Google project's 100 uploads a day**; quota is counted per Google project, not per channel or per ShipLean project.

An agent can run the same check for a project admin with the MCP tool `check_youtube_channel`, and read the connection with `project_settings` ([mcp.md](mcp.md)). It previews first, and the preview says that a real video is uploaded. Connecting and disconnecting stay in the browser.

**If the read-back differs, the check is refused** and the channel stays pending with this text:

> YouTube gave the test video unlisted visibility, not the public you chose. The channel or its account settings decide this. Change the channel's setting and check again, choose unlisted, or don't use YouTube.

(The two words are whatever came back and whatever was chosen.) It says nothing more about why, because the API doesn't. The channel or its account settings gave a different visibility than the one chosen. Google's documentation says that an upload with no privacy status set may default to private depending on the creator's account settings. ShipLean always sends one, and whether an account setting can override it is one of the things the spike is for. There are three ways out: change the channel's setting, pick the visibility that came back, or leave YouTube off.

Other failures stay pending and say why: the quota is used up, or access was revoked. If deleting the test video fails after a matching read-back, the channel still connects, and the result names the video id so the person can delete it in YouTube Studio.

Google used to restrict videos uploaded from unverified projects to private viewing. It reversed that on 2 Nov 2026 ([YouTube Data API revision history](https://developers.google.com/youtube/v3/revision_history)), so an unverified project's uploads are no longer forced private. ShipLean doesn't rely on either rule; the check reads what came back.

### Forwarding the demo

The agent always uploads to ShipLean. When a demo arrives and the project has a connected channel, the sprint's YouTube state becomes pending, and a background loop forwards the kept file to YouTube every 30 seconds: title `{project name}: {sprint name} demo`, description the chapters as `m:ss title` lines, at the channel's visibility, then it reads the privacy back. A Feature demo is forwarded the same way, with the title `{project name}: {Feature title} demo`. Its states below show on its Demo page, where any project member can press **Retry upload**. The video of a Removed Feature waits until the Feature is restored. The result is one of:

- **Published.** If the video isn't private, the tab embeds it (from `youtube-nocookie.com`) and links to it; a chapter click seeks the embed. If it came back **private**, the embed can't be watched, so the tab plays ShipLean's file, adds **Watch on YouTube** and says that only the channel owner can watch it there.
  The demo's thumbnail, when the upload had one, is set right after the video is up. If YouTube doesn't take it, the video stays published with a frame YouTube picked, and the reason is kept as a warning. YouTube takes custom thumbnails only from a channel whose phone number is verified, so that is the likely refusal. Without a thumbnail nothing is sent and there is no warning.
- **Failed** (quota, revoked access, a rejected upload, the network). The attachment is untouched and the tab plays it, with the reason and **Retry upload**. A retry sets the state back to pending and sends the video and its thumbnail again. A failure sticks until someone retries; it isn't retried by itself.
- **None**, when the channel was disconnected meanwhile or there was never one.

A published video that is later deleted from YouTube through ShipLean becomes **Deleted**: the tab plays the kept file, with no YouTube embed, link or retry, and says "Deleted from YouTube", when and by whom.

A local seeded instance (`ShipLean.LocalHost`) doesn't run the forwarding loop.

### Other videos (`publish_video`)

A video that isn't a demo, such as research findings or a walkthrough, goes to the same channel from any work item with the MCP tool `publish_video` ([mcp.md](mcp.md)). A Story works as well as a Feature, so nobody has to make a Feature just to hold a video.

- The agent passes the item's `key`, a `title` (1 to 100 characters), an optional `description` (at most 5000 bytes) and an optional `visibility` (`public`, `unlisted` or `private`; left out, the channel's). Neither may hold `<` or `>`. Chapters go in the description as `m:ss title` lines, the first at `0:00`; there is no chapters file.
- It can also pass `tags` (at most 500 characters together, counted the way YouTube counts them), a `category` (such as `education` or `science_and_technology`), a `language` code (such as `en` or `th`, used for both the text and the audio), a `playlist_id` on the channel to add the video to, and `thumbnail: true` for a custom thumbnail.
- It previews first and writes nothing. The preview names the channel, the visibility and the file name, and says that the send uses one of the Google project's 100 uploads a day. Applied with the preview's `plan`, it writes the video's row and returns a one-use upload link and the `curl -T` that sends the MP4.
- The upload attaches the MP4 to the item as `<title>.mp4`, up to `SHIPLEAN_DEMO_MAX_BYTES`, and queues it. A loop like the demo's forwards it every 30 seconds with the given title, description, visibility, tags, category and language, then reads the privacy back.
- A thumbnail comes on a second one-use link: a PNG or JPEG of at most 2 MB, attached beside the video as `<title> thumbnail.png` (or `.jpg`). A video that asked for one isn't sent until the thumbnail lands, so it never goes out with a frame YouTube picked while the real one is on its way. If the link expires unused (24 hours), the video goes out without it.
- The thumbnail and the playlist are applied after the video is up. If YouTube refuses either, the video stays published and the attachment shows why under its **Watch on YouTube** link (`warning` in `get_work_item`). YouTube takes custom thumbnails only from a channel whose phone number is verified, so that is the likely refusal.
- The attachment shows how the send is going, on the item page and in a Feature's attachments rail: **Sending to YouTube**, **Watch on YouTube** with the privacy that came back, or **YouTube upload failed** with the reason and **Retry upload**. Retry sends the kept file again, so nobody uploads twice. `get_work_item` lists the same state and link on the attachment.
- A video deleted from YouTube through ShipLean shows **Deleted from YouTube** on its attachment, with when and by whom, and no link, privacy, reason or warning. The file stays on the item. `get_work_item` gives the state `deleted`.
- A failure sticks until someone retries. A video whose file was replaced or removed before the send fails and says so. A channel disconnected meanwhile leaves the video unsent (state `none`).
- It needs a connected channel. With YouTube off the tool answers `not_found`, and with no connected channel it answers `conflict`.

Like the demo's forward, this has run against the fake and the stub only, not Google.

### Taking a video down

YouTube can't swap a video's file. To replace one, publish the new video, then delete the old one with the MCP tool `delete_video` ([mcp.md](mcp.md)).

- A project admin asks their agent. It passes the item's `key` and, when the item has more than one published video, `video`: the YouTube link or id, or the file name.
- It reaches only videos ShipLean published from that item: `publish_video` videos, sprint demos and Feature demos (by the demo's own item) and the older video of a remade demo. The demo's own item is the one the Demo tab or Demo page links to, not the Feature.
- It previews first and deletes nothing. A delete can't be undone: the video's views, comments and link are lost. The MP4 on the item is not touched.
- Applied with the preview's `plan`, it deletes the video on YouTube and records when, who and which agent. A video already deleted in YouTube Studio is recorded the same way.
- If YouTube refuses or can't be reached, the video stays recorded as published and the call can be run again.
- A video published to a channel that isn't connected now is refused. Connect that channel again, or use YouTube Studio.

### Changing who can watch a video

A project admin's agent can make a published video public, unlisted or private with the MCP tool `set_video_visibility` ([mcp.md](mcp.md)). It reaches only videos ShipLean published from the named work item: `publish_video` videos, sprint demos and Feature demos, by the demo's own item, a demo video that a remade demo replaced included.

- It previews first and changes nothing. The preview gives the title, the link, the visibility on record, the new one and who could then watch.
- Making a video private is the step that can be undone.
- A private demo no longer plays from YouTube on the Demo tab or Demo page: the file ShipLean kept plays instead.
- If the video is scheduled in YouTube Studio, the schedule is removed.
- ShipLean records the visibility YouTube gives back, which can differ from the one asked for. Asking for the one already on record is allowed, because someone may have changed it in YouTube Studio.
- If YouTube fails, nothing is recorded. YouTube may have made the change anyway, so run it again to make sure.
- The video must be on the channel that is connected now.

This has run against the fake and the stub only, not Google.

### Disconnecting

**Disconnect** revokes the token at Google first, then always archives the channel and clears the token. If Google doesn't confirm the revocation, the channel is still disconnected, because ShipLean would have no token to try again with, and the panel tells the person to remove ShipLean's access in their Google account. Already published videos stay on YouTube.

## The live spike

Joel runs this once. Nothing on the host that built this feature has proved the check against Google. Do it against a **throwaway Google project and a throwaway channel**.

1. Make a Google Cloud project. Enable YouTube Data API v3 in it. Set up the OAuth consent screen with user type **External** and yourself as a test user (Google Auth Platform: Branding, Audience, Data Access). Add the scope `youtube.force-ssl` under Data Access. Create a **Web application** client with the redirect URI `<base_url>/api/youtube/callback`. While the screen's publishing status is Testing, Google expires a refresh token after 7 days, so expect the connection to stop working after a week.
2. Set `SHIPLEAN_YOUTUBE_CLIENT_ID` and `SHIPLEAN_YOUTUBE_CLIENT_SECRET` on a non-prod instance with a public `base_url`.
3. On a throwaway project, go to Settings › Demos and press **Connect YouTube**, against a throwaway channel. Choose **Unlisted**, and run the check.
4. Record: what `privacyStatus` the read-back gave and how soon; whether the check connected; whether the test video was really deleted (look in YouTube Studio); the quota used (Google Cloud console › APIs › Quotas, the Video Uploads bucket).
5. **Connect the same Google account twice:** press **Connect YouTube** again with the same account and run the check on the second connection. ShipLean exchanges the code, stores the new channel, and then revokes the earlier channel's token. Google's revoke may end the whole grant for that account, which would kill the second connection's token too. If the second check fails as revoked, the earlier token must be revoked **before** the exchange, not after; that is a change to `YouTubeConnect`, so record it as a follow-up.
6. Close a sprint with a connected channel (or deliver a demo) and watch the forward. Then **Revoke access** for ShipLean in the Google account, retry, and see the failure on the Demo tab.
7. Write the result on SHIP-303. **This proves the round trip and the read-back, nothing more.** A mismatch can only be seen if an account setting forces private. If the throwaway channel has one, set it, choose Unlisted again, and record the refusal. Without one, the refusal path stays proven only against the fake and the stub. If a forced setting doesn't show in `privacyStatus` straight away, the check can't catch it, and re-reading after a delay is the likely fix, as a follow-up.

## Not proven yet

- `delete_video` has run against the fake and the stub, not Google. A demo remade before this release left no record, so its old video has to be deleted in YouTube Studio.
- The YouTube check, the forward (of demos and of `publish_video` videos, with their tags, category, language, thumbnail and playlist) and the disconnect have been run against a fake and a stub of Google's API, never Google. A stub that behaves as the code expects proves nothing about how Google behaves.
- Whether Google ever shows a forced account setting in `privacyStatus` is unknown. Until the spike, the refusal is exercised by the fake only.
- Whether revoking the earlier token on a second connection from the same Google account ends the new one (step 5).

The UI and the docs say none of this is proven until the result is on SHIP-303.
