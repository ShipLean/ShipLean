# First-time help: the project note and section welcomes (SHIP-2459)

Someone new to a project needs three things: what ShipLean is, what this project is doing right now and where to start, and what each area is for when they first open it. SHIP-2459 covers this with three pieces of first-time help, each shown once and stored on the server in the `tours` user preference (D1), so it never comes back on another browser or device.

| Layer | Shown | Stored as |
|---|---|---|
| **Welcome to ShipLean** | Once per user, the first time they open any project (D2, D3). Not mocked here except its last panel (D6). | `tours.welcome` |
| **Project note** | Once per project, the first time someone opens that project (Q1, D4–D10). | `tours["project:<projectId>"]` |
| **Section welcome** | The first time someone opens Sprints, Retrospectives, Inspection, Ways of working or Settings (D11–D15, open). | `tours["section:<id>"]` |

These are mock-ups and nothing is built yet. Web only (Q3). Joel settled D1–D10 on 3 Dec 2026, in the item's questions and two rounds of Lavish review. D11–D15 are recommendations waiting for his answer. Every decision is recorded on SHIP-2459.

## Screens

Everything is drawn by one overlay, `screens/project-note.js` and `project-note.css`. `shared.js` loads it only when the address has `?pnote` or `?swel`, so no existing screen or screenshot changes.

| File | What it does |
|---|---|
| `screens/project-note.js`, `screens/project-note.css` | The project note card, the first-project panel, the creator's checklist, and the section welcome card. Under 900px wide, each card is a bottom sheet (D10). |
| `screens/shared.js` | `?me=<person>` picks who is signed in. `?me=lee` adds Lee Brennan, who was added to SHIP on 22 Oct. With `?pnote` or `?swel`, the project button gets its **ⓘ** (D8) and the account menu gets **Welcome to ShipLean**. |

States:

| Query | State |
|---|---|
| `backlog.html?pnote=card&me=lee` | **The project note.** A card bottom-right on whichever project page Lee lands on first. It doesn't block the page, and it stays across that project's pages until Got it, × or Esc (D4). It holds facts and links only, with no text written by admins (D5): who added you and your role, the current sprint (dates, working days left, goal), your work (or how many items have no owner), the team and admins, the project key and MCP URL, and **Start here** (the current sprint's taskboard, the Stories backlog, Ways of working). |
| `backlog.html?pnote=first&me=lee` | **Your first project ever.** The Welcome to ShipLean dialog's last panel is "Start in Storefront": the same facts and links, laid out wider. Get started marks both seen, so no card follows (D6). |
| `backlog.html?empty&pnote=setup` | **The project's creator** lands on the empty Stories backlog and gets a setup checklist instead (D7): Create the project ✓, Add your team, Add the first Feature (or import from Jira), Connect an agent. Each tick is read from the project. Then **Try these with your agent**, both copyable: `Planning and breakdown <feature link>` (plan and break down) and `Do this <feature link>, and use Sonnet for sub-agents` (build it). They use the newest Feature's full URL. |
| `backlog.html?pnote=info&me=lee` | **Reopen** with the ⓘ inside the project button's frame, next to ▾ (D8). It's a separate button, so the picker still opens from the rest. Reopening doesn't change what's stored. |
| `sprint-backlog.html?swel=sprints&me=lee` | **Sprints** welcome: Backlog, Capacity, Taskboard, Retro · Demo, and two agent prompts. |
| `retros.html?swel=retros&me=lee` | **Retrospectives** welcome: Search, Features, Insights. |
| `inspection.html?swel=inspection&me=lee` | **Inspection** welcome: Overview, Lead time, Quality, Cost. |
| `prompts.html?swel=ways&me=lee` | **Ways of working** welcome: Stages, Versions, Assembled. |
| `settings.html?tab=general&swel=settings&me=ana` | **Project settings** welcome, seen by a member: one row per tab, and "Need a change? Ask an admin" instead of agent prompts. |

A section welcome is the same corner card. It has:

- a sentence on what the area is for
- its sub-pages as links, one line each
- two prompts to give your agent there

A **?** in the top bar of those five sections reopens it (D13).

| Screen | Light | Dark |
|---|---|---|
| Project note | ![Project note, light](screens/welcome-project.light.png) | ![Project note, dark](screens/welcome-project.dark.png) |
| First project ever | ![Welcome dialog, last panel, light](screens/welcome-first.light.png) | ![Welcome dialog, last panel, dark](screens/welcome-first.dark.png) |
| Creator's checklist | ![Set up Storefront, light](screens/welcome-setup.light.png) | ![Set up Storefront, dark](screens/welcome-setup.dark.png) |
| Reopen with ⓘ | ![About Storefront, light](screens/welcome-info.light.png) | ![About Storefront, dark](screens/welcome-info.dark.png) |
| Sprints welcome | ![Sprints welcome, light](screens/welcome-sprints.light.png) | ![Sprints welcome, dark](screens/welcome-sprints.dark.png) |
| Retrospectives welcome | ![Retrospectives welcome, light](screens/welcome-retros.light.png) | ![Retrospectives welcome, dark](screens/welcome-retros.dark.png) |
| Inspection welcome | ![Inspection welcome, light](screens/welcome-inspection.light.png) | ![Inspection welcome, dark](screens/welcome-inspection.dark.png) |
| Ways of working welcome | ![Ways of working welcome, light](screens/welcome-ways.light.png) | ![Ways of working welcome, dark](screens/welcome-ways.dark.png) |
| Settings welcome | ![Settings welcome, light](screens/welcome-settings.light.png) | ![Settings welcome, dark](screens/welcome-settings.dark.png) |

On a phone (390 × 844, `mobile/images/`):

| Screen | Light | Dark |
|---|---|---|
| Project note | ![Project note sheet, light](mobile/images/welcome-project.light.png) | ![Project note sheet, dark](mobile/images/welcome-project.dark.png) |
| Sprints welcome | ![Sprints welcome sheet, light](mobile/images/welcome-sprints.light.png) | ![Sprints welcome sheet, dark](mobile/images/welcome-sprints.dark.png) |

## Decisions

| # | Decision | Answer |
|---|---|---|
| D1 | Where "seen" is stored | On the server, in the `tours` user preference: the shape SHIP-253 C3 defines, read on `/api/me` |
| D2 | Form of Welcome to ShipLean | A centred dialog with 3–4 panels, without Driver.js. Its last panel offers "Take the tour" once SHIP-253 exists. |
| D3 | Existing users and Welcome to ShipLean | Backfill `{"welcome": 1}` for users who have signed in before |
| D4 | Form of the project note | A corner card that doesn't block the page and stays until dismissed |
| D5 | A note written by admins? | No: facts and links only |
| D6 | First project ever | One dialog: the welcome's last panel is the project note |
| D7 | The project's creator | A setup checklist, then copyable agent prompts to plan and build a Feature |
| D8 | Reopen the project note | An ⓘ on the project button in the side menu |
| D9 | Existing members at release | No backfill: everyone sees each project's note once |
| D10 | Phone-width browser | A bottom sheet with Got it at the bottom |
| D11 | Section welcome: per user or per project? | *Open.* Recommended: once per user |
| D12 | Project note and a section welcome both due | *Open.* Recommended: the project note first, the section welcome on the next visit to that section |
| D13 | Reopen a section welcome | *Open.* Recommended: a ? in the top bar on those five sections |
| D14 | Existing users and section welcomes | *Open.* Recommended: everyone sees each once, as D9 |
| D15 | Which sections | *Open.* Recommended: just Sprints, Retrospectives, Inspection, Ways of working and Settings |

## What the mock-ups assume

- **When the note shows.** It shows on the first `/p/:key/…` page that loads for a member with no entry for that project. It waits while the item modal (`?item=`) is open. It isn't shown on Instance or Profile pages.
- **When it counts as seen.** Got it, × or Esc. Following a Start here link keeps the card open on the next page.
- **The facts.** They're read when the card opens, from data already loaded: the current sprint and working days left, your open items, the people and admins, the project key and the instance's `/mcp` URL. With no current sprint, the first link goes to Sprints.
- **Tests.** As proposal §7: seeded and builder users have seen the welcome, every project note and every section welcome. `.WithoutWelcome()` opts out, through the same `ITourState`/`NoTours` seam as SHIP-253.

## Measuring it

Track these events (docs/analytics.md). `<layer>` is `welcome`, `project` or `section:<id>`.

| Event | When |
|---|---|
| `firstHelp.shown` | The card or dialog shows, with `layer` |
| `firstHelp.dismissed` | Got it, × or Esc, with `layer` and `how` |
| `firstHelp.linkOpened` | A Start here or sub-page link, with `layer` and `target` |
| `firstHelp.promptCopied` | An agent prompt or the project key copied, with `layer` and `prompt` |
| `firstHelp.reopened` | ⓘ or ?, with `layer` |

Every number is compared against something, over time:

- **Who sees it.** Shown against dismissed per layer per week: does anyone read it, or is it closed straight away?
- **Is it useful.** Link and copy rate against the number of people shown it in the same week.
- **Does it help.** The days from joining a project to a member's first picked-up item, before the release against after it, per month. Also the share of new projects whose creator connects an agent in their first week, against projects created in the month before release.
