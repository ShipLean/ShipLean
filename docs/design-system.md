# Design system standard

What a repository keeps in `design/` so an agent can build in the product's own look without guessing, and how ShipLean rates it. A manifest, `design/design-system.json`, makes a repository ratable. Four tiers follow, each adding to the one before.

ShipLean shows the result on **Design › Overview** and **Design › Tokens** once a project admin turns Design on in Settings › General and sets the project's repository there. Today it checks DS1 and DS2. DS3 and DS4 are described here and shown as "not reported", apart from the checks a person claims. A design system in another repository, also described here, can't be picked yet.

## Why

- **Lavish reads nothing fixed.** `npx lavish-axi design` tells the agent to inspect the subject project for "Tailwind or theme config, shared CSS variables or design tokens, component library, brand assets, or existing styled pages", and to fall back to Tailwind + DaisyUI (`luxury` theme) only when it finds nothing. Whether an artifact looks like the product depends on the agent searching well. A fixed place and a manifest make that search one read.
- **Consistency needs more than colours.** ScribeWorks SCR-1133 made the phone app consistent with tokens for type, spacing and size, one kit of controls on a shared `Tappable`, ESLint rules that ban raw `Pressable`, `Modal` and number font sizes, a guard test so nobody disables them, and parity screenshots per screen. Those are tiers 3 and 4 below.
- Both house repos already keep `design/README.md` or `design/brand/README.md`, `tokens.css`, `tokens.json`, logo SVGs, and light and dark screenshots that their tests compare the app against. Most of the standard writes down what works.

## Layout

```
design/
  design-system.json     manifest: tier, paths, role map, scales (the gate)
  README.md              front door: the look in one paragraph, rules, contrast table, file table (DS1)
  tokens.css             plain CSS custom properties, light + dark; the one file tools read values from (DS1)
  logo/                  mark + lockups, light/dark/mono SVG, favicon (DS2)
  components.html        every control in every state, both themes (DS3)
  components.md          inventory: control, code path and usage line per surface, variants, rules (DS3)
src/…-snapshots/         screenshots of the built app, where the tests already keep them (DS2)
DESIGN.md                optional, generated: for tools that look for that file
```

These are the default paths. The manifest names the real ones.

Mock-ups aren't in the repo. They are attachments on their Feature, marked "Screen mock-up" ([Mock-ups](#mock-ups)).

`AGENTS.md` (and `CLAUDE.md` if separate) has one line: "UI work: read `design/README.md` first."

Each thing has one home, and the Design section only reads:

| What | Where it's kept |
|---|---|
| The look, the logo and the controls | `design/` in the project's repo, or in a repo that several projects share |
| What the product looks like now | The screenshots its tests compare against |
| What is proposed | The Feature's attachments |

## Rating

**The manifest is a gate (check 1.1).** Without `design/design-system.json` a repo is "No manifest" and gets no tier, because tools can't find the rest reliably.

With a manifest, every tier shows its own count and the headline is the highest tier where it and all tiers below it pass. For example: "Below DS1 · DS1 7/8 · DS2 4/4 · DS3 1/5 · DS4 4/6". Work done on a higher tier stays visible while a lower one has a gap.

A check that can't be evaluated says "not reported". It doesn't count as a pass.

Some checks need a person's judgement (2.4 and 3.3–3.5). When the manifest's `tier` covers one, it shows as "claimed" and counts as a pass, with its own mark so it never looks like something ShipLean checked.

### Manifest

```json
{
  "name": "Rubric",
  "tier": 2,
  "tokens": "design/tokens.css",
  "themes": { "default": "system", "force": "data-theme" },
  "roles": {
    "background": "--color-ground", "foreground": "--color-ink",
    "card": "--color-panel", "border": "--color-edge",
    "muted-foreground": "--color-ink-muted",
    "primary": "--color-signal", "primary-foreground": "--color-signal-ink",
    "destructive": "--color-danger", "success": "--color-ok", "warning": "--color-wait",
    "ring": "--color-signal",
    "accent": "--color-signal-soft", "accent-foreground": "--color-ink",
    "font-body": "--font-sans", "font-mono": "--font-mono"
  },
  "scales": {
    "type":   ["--text-xs", "--text-sm", "--text-base", "--text-lg"],
    "space":  ["--space-1", "--space-2", "--space-3", "--space-4"],
    "radius": ["--radius-sm", "--radius-md"],
    "shadow": ["--shadow-raised", "--shadow-dialog"]
  },
  "fonts": ["https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&display=swap"],
  "logo": { "mark": "design/logo/mark.svg", "mark-dark": "design/logo/mark-dark.svg", "lockup-light": "...", "lockup-dark": "..." },
  "screens": {
    "phone": ["src/ScribeWorks.Mobile/design-parity/screens.spec.ts-snapshots"],
    "web": ["src/ScribeWorks.Client/src/design-parity/DesignParity.spec.tsx-snapshots"]
  },
  "components": { "gallery": "design/components.html", "inventory": "design/components.md" },
  "app": {
    "web":    { "theme": "src/ScribeWorks.Client/src/index.css" },
    "mobile": { "theme": "src/ScribeWorks.Mobile/src/theme", "scales": { "type": ["--phone-text-caption", "--phone-text-meta", "--phone-text-body", "--phone-text-title"] } }
  },
  "ci": { "4.1": "mobile-checks", "4.2": "mobile-checks", "4.5": "playwright" }
}
```

- `tier` is what the repo claims. The checker says what it earns.
- `roles` lets Lavish, ShipLean and any other tool paint a page in this product's colours without knowing its naming. The keys are [shadcn/ui's words](#role-names).
- `scales` does the same for type, spacing, radius and shadow: the repo's own token names, smallest first.
- `app.<surface>.scales` is only for a surface whose sizes differ from the shared ones.
- `screens` names the folders, per surface, that hold screenshots of the built app. They can be anywhere in the repo.
- `ci` maps DS4 checks to the CI checks that prove them (see [Reporting DS4](#reporting-ds4)).

### A shared design system

Several projects can use one design system. Each project picks the shared repo in its Settings. The shared repo holds the full manifest and is rated once for DS1, 2.1 and DS3.

The look is shared, but each app's screens are its own. The project's own repo therefore keeps a small manifest that only names its screenshot folders:

```json
{ "screens": { "web": ["src/Client/tests-snapshots"] } }
```

Naming the folders there also claims 2.4 for that project. Which repo DS4 is read from is open (D26).

## DS1 · Tokens (the minimum; what Lavish needs)

An agent writing a standalone HTML page can link or paste one file and get the product's look in light and dark.

| Check | Rule |
|---|---|
| 1.1 Manifest (gate) | `design/design-system.json` exists, parses and matches the schema, and every path in it exists |
| 1.2 Front door | `design/README.md` says the look in a paragraph (palette name, font, density, themes) and holds the colour-use rules, the contrast table and the file table. A catalogue of screens and notes on one Feature don't belong in it: notes go on the Feature |
| 1.3 Plain CSS | `tokens.css` is plain CSS custom properties on `:root`. No `@theme`, no preprocessor, no build step. A Tailwind `@theme` block is generated from it, separately, if the app needs one |
| 1.4 Both themes | Light on `:root`; dark under `@media (prefers-color-scheme: dark)` guarded by `:root:not([data-theme="light"])`, and again under `:root[data-theme="dark"]`, so a page can force either |
| 1.5 Roles covered | `roles` names a token for every required role in [Role names](#role-names). Repos keep their own token names (ScribeWorks `ground/panel/ink`, ShipLean `bg/surface/text`) |
| 1.6 Scales covered | `scales` lists at least 4 `type`, 4 `space` and 1 `radius` token, and a `shadow` list. `shadow` may be empty for a flat look |
| 1.7 Values can be read | Every token in `roles` and `scales` exists in `tokens.css` and resolves to a literal in both themes. A `var()` that points at another token in the file is fine; `calc()` and `color-mix()` are not. Sizes are in `px` |
| 1.8 Contrast | In both themes, `foreground` and `muted-foreground` on `background` and `card`, and `primary-foreground` on `primary`, pass 4.5:1. So do the optional pairs a repo maps: `foreground` and `muted-foreground` on `muted`, and `accent-foreground` on `accent`. `primary`, `destructive`, `success`, `warning` and `ring` on `background` and `card` pass 3:1, and the README says which of them are too light for text (under 4.5:1) |
| 1.9 Agent pointer | `AGENTS.md` points UI work at `design/README.md` |

### Role names

The role keys are the names shadcn/ui uses for its CSS variables, because coding agents are likely to know them already. Only the manifest's keys change. No repo renames a token.

| Role | What it is | ScribeWorks | ShipLean |
|---|---|---|---|
| `background` | page background | `--color-ground` | `--color-bg` |
| `foreground` | main text | `--color-ink` | `--color-text` |
| `card` | panels, cards, tables | `--color-panel` | `--color-surface` |
| `border` | dividers and edges | `--color-edge` | `--color-border` |
| `muted-foreground` | secondary text | `--color-ink-muted` | `--color-muted` |
| `primary` | main action colour | `--color-signal` | `--color-accent` |
| `primary-foreground` | text on `primary` | `--color-signal-ink` | `--color-accent-fg` |
| `destructive` | delete, error | `--color-danger` | `--color-danger` |
| `success` | done, healthy (not in shadcn) | `--color-ok` | `--color-ok` |
| `warning` | needs attention (not in shadcn) | `--color-wait` | `--color-warn` |
| `ring` | focus ring | `--color-signal` | `--color-accent` |
| `font-body`, `font-mono` | font stacks | `--font-sans`, `--font-mono` | `--font-sans`, `--font-mono` |
| `muted` (optional) | quiet **background** | none in `design/` | `--color-surface-2` |
| `accent`, `accent-foreground` (optional) | hover or selected **background**, and the text on it | `--color-signal-soft`, `--color-ink` | `--color-accent-soft`, `--color-text` |

Two names are easy to get wrong. `muted` and `accent` are backgrounds here, as in shadcn. Our own tokens `--color-muted` and `--color-accent` in ShipLean are a text colour and the main action colour, so they map to `muted-foreground` and `primary`. A repo with no quiet or hover background leaves the optional roles out, and the checker rejects `accent` without `accent-foreground`.

### One source for values

`tokens.css` is the only file a tool reads values from. The first draft also required a `tokens.json`. It's gone because the two house repos already disagree on its shape (ShipLean nests by group and then theme, ScribeWorks by theme only), and a parser for custom properties on `:root` is small.

A repo can still keep a `tokens.json`, flat and small: theme, then token name, then value. It can be the build input (ScribeWorks generates `tokens.css` from one) or be generated from `tokens.css`. Either way the CSS is what tools read, and 4.3 proves the two match.

The W3C design token format isn't used. It wraps every value in typed objects and needs a second file for light and dark, which pays off when syncing with Figma. If that day comes, generate it.

### DESIGN.md (optional export)

[DESIGN.md](https://github.com/google-labs-code/design.md) is Google's one-file format for giving an agent a product's look. A repo adds one when a tool it uses looks for that file. No tier needs it.

- A script writes it to the repo root from `tokens.css`, the manifest and the README. Nobody edits it by hand.
- It can't be the source: its CSS export writes light and dark as separate variables, so nothing switches with the theme.
- It sits at the root because its file references can't point outside the folder it's in.
- The linter version is pinned, since the format is still alpha, and 4.3 proves the file is up to date.

### Web and phone

`px` in `tokens.css` is the canonical number. Each surface converts it: the web may emit `rem` (px ÷ 16), and React Native drops the unit and uses the number as dp/pt. Check 4.3 compares after converting back, so `1rem`, `16px` and `16` are equal.

When the phone needs a different size, give it its own token and list it under `app.mobile.scales`. ShipLean's `--text-body-touch` is an example.

## DS2 · Reference (logo and built screens)

An agent can see what the product looks like, as well as its palette.

| Check | Rule |
|---|---|
| 2.1 Logo | Mark and lockup SVGs for light and dark, a mono mark (`currentColor`), a favicon. Text outlined so no font is needed |
| 2.2 Current screens | `screens` names at least one folder, every folder exists, and each holds screenshots of the built app |
| 2.3 Light and dark | Every screenshot has a light and a dark picture. The two names differ only in `light` and `dark` |
| 2.4 Main screens covered | The folders cover the product's main screens. ShipLean can't check this, so the repo claims it |

The screenshots are the ones the tests already compare against, so a pull request that changes a screen changes its picture too. Nobody keeps a second set by hand.

## DS3 · Components (one kit per surface)

An agent reaches for the existing control instead of drawing a new button.

| Check | Rule |
|---|---|
| 3.1 Inventory | `design/components.md` lists each control (Button, IconButton, Chip, ListRow, Dialog/Sheet, Toast, Banner, Input, Toggle, Tabs…) with, per surface, its code path, import line, props, the smallest correct usage line, its variants and its sizes. It follows the shape below so ShipLean can split it into entries. Every code path exists |
| 3.2 Gallery | `design/components.html` renders every control in every state (rest, hover, pressed, focus, disabled, busy, error) in light and dark, on the tokens. It takes `?theme=light\|dark`, through the script below. ShipLean's `screens/shiplean.css` and ScribeWorks' `*Story.tsx` + CT snapshots are the raw material |
| 3.3 Usage rules | The inventory says when to use what: one primary action per screen, destructive never a filled accent, icon buttons need a label, which sheet vs dialog |
| 3.4 Tokens only | Kit code uses tokens, with no raw hex or number font sizes |
| 3.5 Motion and density | Where it matters (phone), the rules for transitions, pressed feedback and density are written down (ScribeWorks `docs/phone-design-checks.md`, `routeRules.ts`) |

An inventory entry looks like this (the props are an illustration):

````md
### Button
Starts an action. For going to another page, use Link.

| Surface | Code | Props | Variants | Sizes |
|---|---|---|---|---|
| web | `src/components/Button.tsx` | `variant, size?, busy?, disabled?, onClick` | primary, secondary, danger | sm, md |
| phone | `src/theme/Button.tsx` | `variant, label, size?, busy?, disabled?, onPress` | primary, secondary, danger | small, regular |

States: rest, hover, pressed, focus, disabled, busy.

```tsx
// web
import { Button } from '@/components/Button';
<Button variant="primary" onClick={save}>Save</Button>
// phone
import { Button } from '../theme/Button';
<Button variant="primary" label="Save" onPress={save} />
```

- One primary per screen.
- Destructive actions use `danger`, never a filled accent.
````

The `###` heading is the name and the first paragraph is the one-line "when to use". Those two, the surfaces and the props make up the index an agent sees first.

With the usage line, an agent can write the call without opening the component. It still opens the file for anything unusual.

### preview.js

The gallery includes this in `<head>`, so the theme is set before first paint. HTML mock-ups can include the same script. It's a classic script because modules don't load from `file://`. Tested from disk in headless Chrome against ShipLean's `tokens.css`.

```js
// ?theme=light|dark forces a theme, ?shot hides everything marked data-review.
(() => {
  const root = document.documentElement;
  const query = new URLSearchParams(location.search);
  const theme = query.get('theme');
  if (theme === 'light' || theme === 'dark') root.dataset.theme = theme;
  if (query.has('shot')) root.dataset.shot = '';

  const style = document.createElement('style');
  style.textContent = '[data-shot] [data-review] { display: none !important; }';
  document.head.append(style);

  // <button data-review data-set-theme="dark">: review chrome that switches the theme in place.
  document.addEventListener('click', (event) => {
    const button = event.target.closest('[data-set-theme]');
    if (button) root.dataset.theme = button.dataset.setTheme;
  });
})();
```

## DS4 · Enforced (CI keeps it true)

| Check | Rule |
|---|---|
| 4.1 Lint bans raw primitives | e.g. no raw `Pressable`/`Modal`/`<button>` outside the kit, no hex outside token files, no number font sizes (SCR-1133's ESLint rules) |
| 4.2 No silent opt-outs | A test fails if a file disables those rules (`guardRails.test.ts`) |
| 4.3 Token sync | CI proves each `app.<surface>.theme` has the same values as `tokens.css`, after unit conversion. It also proves that every generated file (`tokens.css`, `tokens.json` or `DESIGN.md`, where the repo has one) is up to date |
| 4.4 Contrast in CI | The contrast table is computed, not typed (ScribeWorks `build.py` already prints it) |
| 4.5 Parity | Screenshot tests compare the built screens with the pictures in `screens`, both themes |
| 4.6 Usage lines compile | The snippets and props in `components.md` are type-checked, or copied by a script from stories and types that are. Otherwise they go stale at the first prop rename |

### Reporting DS4

The manifest's `ci` map names the CI check that proves each DS4 check. ShipLean reads the conclusions from the repo host. The repo publishes nothing extra: a GitHub Actions job already shows up as a check run under its own name.

- **Where it looks.** The check runs on the default branch's latest commit, then on the head commit of the pull request that merged it. The second step is needed because both house repos run CI on pull requests only, so a result expected from a push to `main` would never arrive.
- **Skipped jobs.** Both repos also skip jobs by path. A skipped or cancelled run says nothing, so ShipLean goes back through up to 20 merged pull requests for the last run that finished, and shows its date and commit.
- **Result.** `success` passes and any other finished conclusion fails. An unmapped check, or one with no finished run, is "not reported".
- **What it proves.** The repo chooses the mapping, so ShipLean shows the job name with a link next to each result. It can tell that the job passed; it can't tell that the job tests the right thing.

This needs read access to checks on the linked repo. GitHub comes first. Another host needs its own way to read job results.
