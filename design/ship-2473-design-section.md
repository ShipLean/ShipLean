# The Design section (SHIP-2473)

A repo keeps its colours, logo and controls in `design/`, with one small file, `design/design-system.json`, that says where everything is. Mock-ups are kept on their Features in ShipLean. The **Design** section reads from both, so people can see what the product looks like, what's built, what's proposed and what's still missing. Agents are told where the same things are, over MCP.

These are mock-ups and nothing is built yet. The standard a repo follows (`design-system-standard.md`, tiers DS1 to DS4) and every decision are on SHIP-2473.

[`ship-2473-design-section.html`](ship-2473-design-section.html) explains the whole thing with diagrams. Open it from a checkout.

## Where each thing is kept

The section only reads. Nothing is edited in it.

| What | Where it's kept |
|---|---|
| The look, the logo and the controls | `design/` in the project's repo, or in a repo that several projects share |
| What the product looks like now | The screenshots the app's own tests compare against |
| What is proposed | Attachments on a Feature, marked "Screen mock-up" |

## Screens

| File | What it shows |
|---|---|
| `screens/design.html` | Every screen below, picked with `?view=` and `?state=` |
| `screens/design.css`, `screens/design-data.js` | Its styles and sample data. The sample is the open-source ScribeWorks app: its palette, controls, screenshots and mock-ups. The ratings, CI results and shared repository are made up |
| `screens/design-assets/` | The sample's pictures and logos, a Button gallery, and one HTML mock-up (`setup-wizard.html`) |
| `screens/shared.js` | The side menu gets **Design** after Boards (D17). It shows on `design.html`, or on any screen with `?design` |

| Query | State |
|---|---|
| `design.html` | **Overview.** The highest tier the repo has earned, each tier's own count, and the checks of the chosen tier. A failing check has **Copy fix prompt** and **Add to backlog** (D18). The right side shows what an agent in this repo is told |
| `…?tier=DS4` | The checks that come from CI |
| `…?view=tokens` | **Tokens.** Each colour role in light and dark with its contrast, the logo, and the type, space and radius scales |
| `…?view=components` | **Components.** The list, then one control in full: every state, where its code is, the smallest correct use and the rules |
| `…?view=screens` | **Current screens.** The app's test screenshots, with a link to their folder |
| `…?view=mockups` | **Mock-ups.** One row per Feature that has marked files. The label is the Feature's state |
| `…?view=mock` | One HTML mock-up, open in a sandbox under a line that says it isn't built yet |
| `…?view=item` | The Feature: a strip of its mock-ups, and the ▣ button that marks or unmarks an attachment |
| `…?view=item&attach` | Attaching files, with one tick that marks them all |
| `…?view=settings` | The Design panel in Settings › General. It's off for a new project. `&ext` picks another repository (D5) |
| `…?src=ext` | The Overview when the design system is in a shared repository |
| `…?state=none` | Switched on, but no manifest found: a prompt that sets one up, or a link to choose another repository |
| `…?state=stale` | The newest manifest can't be read, so the last good copy stays in use |

| Screen | Light | Dark |
|---|---|---|
| Overview | ![Overview, light](screens/design.light.png) | ![Overview, dark](screens/design.dark.png) |
| Checks from CI | ![Checks from CI, light](screens/design-ci.light.png) | ![Checks from CI, dark](screens/design-ci.dark.png) |
| Tokens | ![Tokens, light](screens/design-tokens.light.png) | ![Tokens, dark](screens/design-tokens.dark.png) |
| Components | ![Components, light](screens/design-components.light.png) | ![Components, dark](screens/design-components.dark.png) |
| Current screens | ![Current screens, light](screens/design-screens.light.png) | ![Current screens, dark](screens/design-screens.dark.png) |
| Mock-ups | ![Mock-ups, light](screens/design-mockups.light.png) | ![Mock-ups, dark](screens/design-mockups.dark.png) |
| One mock-up | ![One mock-up, light](screens/design-mockup.light.png) | ![One mock-up, dark](screens/design-mockup.dark.png) |
| Mock-ups on the Feature | ![Mock-ups on the Feature, light](screens/design-feature.light.png) | ![Mock-ups on the Feature, dark](screens/design-feature.dark.png) |
| Attach and mark | ![Attach and mark, light](screens/design-attach.light.png) | ![Attach and mark, dark](screens/design-attach.dark.png) |
| Settings | ![Settings, light](screens/design-settings.light.png) | ![Settings, dark](screens/design-settings.dark.png) |
| A shared design system | ![A shared design system, light](screens/design-shared.light.png) | ![A shared design system, dark](screens/design-shared.dark.png) |
| No manifest | ![No manifest, light](screens/design-none.light.png) | ![No manifest, dark](screens/design-none.dark.png) |
| Broken manifest | ![Broken manifest, light](screens/design-stale.light.png) | ![Broken manifest, dark](screens/design-stale.dark.png) |

On a phone (390 × 844, `mobile/images/`):

| Screen | Light | Dark |
|---|---|---|
| Overview | ![Overview, light](mobile/images/design.light.png) | ![Overview, dark](mobile/images/design.dark.png) |
| Tokens | ![Tokens, light](mobile/images/design-tokens.light.png) | ![Tokens, dark](mobile/images/design-tokens.dark.png) |
| Components | ![Components, light](mobile/images/design-components.light.png) | ![Components, dark](mobile/images/design-components.dark.png) |
| Mock-ups | ![Mock-ups, light](mobile/images/design-mockups.light.png) | ![Mock-ups, dark](mobile/images/design-mockups.dark.png) |
| The menu | ![The menu, light](mobile/images/design-nav.light.png) | ![The menu, dark](mobile/images/design-nav.dark.png) |

## What agents get

| The agent is working in | `design_system` returns |
|---|---|
| The repo that holds the design system | Where each file is, the tier and the failing checks. `contents: true` returns the contents too |
| Another repo, or it didn't say | The contents |

`design_mockups` lists the marked files on a Feature, with a download link for each. `mark_attachment` sets or clears the mark without a new upload, so an agent can go through old attachments (D22).

## Decisions

Settled on 12 Dec 2026 in a design review of these screens, except the two marked open.

| # | Decision | Answer |
|---|---|---|
| D1 | Where a repo keeps its design system | `design/` at the repo root |
| D2 | How tools find it | A manifest, `design/design-system.json` |
| D3 | Format of `tokens.css` | Plain CSS custom properties, light and dark, forceable with `data-theme` |
| D4 | Token names | Repos keep their own. The manifest maps a fixed set of roles to them |
| D5 | Which repo ShipLean reads | The project's own, or another one picked in Settings. It reads on push and keeps the last good copy |
| D6 | Rating | No tier without a manifest. Then DS1 Tokens, DS2 Reference, DS3 Components, DS4 Enforced, each with its own count |
| D7 | Source of token values | `tokens.css` only |
| D8 | Mock-ups and current screens | Mock-ups are marked attachments on their Feature. Current screens are the app's test screenshots |
| D9 | How DS4 is reported | The manifest maps each check to an existing CI check |
| D10 | `DESIGN.md` | An optional generated export |
| D11 | Component lookup over MCP | List, then get one |
| D12 | Role names | shadcn/ui's words, plus `success` and `warning` |
| D13 | Files in the repo the agent is working in | Say where they are |
| D14 | Changes from the follow-up research | Only the sandbox header on every mock-up |
| D15 | Checks only a person can judge | They count when the repo claims them, with their own mark |
| D16 | Screenshots outside `design/` | Yes: pictures only, from folders the manifest names |
| D17 | Menu | A switch in Settings, off by default. Design comes after Boards |
| D18 | Failing checks | A prompt, and Add to backlog |
| D19 | Mock-ups on the Feature page | Yes, as a strip |
| D20 | Paths or contents | Compare repositories. `contents: true` forces the contents |
| D21 | Files an HTML mock-up uses | Any file on the same Feature, by plain name |
| D22 | Mock-ups already in repos | Attach all of them to their Features |
| D23 | Current screens with a shared design repo | A small manifest in the project's own repo names the folders |
| D24 | DS2's checks | Logo, current screens, light and dark, main screens covered |
| D25 | Repo copies after the move | *Open.* Recommended: delete them, and update the docs that mention them |
| D26 | Where DS4 is read from with a shared design repo | *Open.* Recommended: the project's own repo |

## What the mock-ups assume

- **Serving HTML.** Today an HTML attachment can only be downloaded. A marked one opens in a sandboxed frame, and every response carries `Content-Security-Policy: sandbox allow-scripts`. Without that header, a page opened straight in a tab could read the app's cookies.
- **Light and dark.** Two pictures whose names differ only in `light` and `dark` count as one screen.
- **No manifest is needed for mock-ups.** That page works as soon as the section is on.

## Measuring it

Track these per week, each next to something it can be compared with (docs/analytics.md):

| Question | Measure | Compared with |
|---|---|---|
| Do agents look the design up? | Share of UI tasks whose agent called `design_system` | Share that called `get_brief` |
| Do people use the section? | Views of Design per active member | Views of Ways of working per active member |
| Do mock-ups land on Features? | Features that got their first marked file | Features created |
| Do failing checks get fixed? | Checks fixed after Add to backlog | Checks fixed after Copy fix prompt |
