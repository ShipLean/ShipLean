# Guided tours

A guided tour dims the page, lights up one element and explains it in a popover with Next, Back and close controls. It
runs on [driver.js](https://driverjs.com). The code is in `src/ShipLean.Client/src/features/tours/`.
Paths below that start with `features/` or `pages/`, and `AppRoutes.spec.tsx`, are under `src/ShipLean.Client/src/`.

## When a tour runs

A tour belongs to one screen: a `RouteId` from `src/ShipLean.Client/src/routes.ts`. It runs on the user's first visit to
that screen, and again for everyone after its `version` goes up.

It does not run:

- while the screen is loading or has failed to load
- while a work item modal is open (`?item=`)
- while another tour is running

At most one tour starts by itself each time the screen mounts. If a screen has two unseen tours, the second waits for the
next visit.

Closing a tour in any way (finishing, skipping, the close button, Esc, a click on the dimmed page) marks it seen. Leaving
the screen in the middle of a tour does not. If saving fails, the app shows a toast and does not retry.

"Replay tour" in the user menu shows only on a screen that has a tour. It runs all of that screen's tours, one after
another, even the seen ones and even when tours are off. If the screen is still loading, the replay waits.

## Add a tour

1. Give each element the tour points at a test id, in the feature's `testIds.ts` and its C# twin in
   `src/ShipLean.TestSupport/TestIds/` (see [testing.md](testing.md#test-ids)). Reuse an existing id where there is one.
2. Add a `TourDefinition` to `tours` in `features/tours/registry.ts`: a kebab-case `id` of at most 64 characters,
   `version: 1`, the `screen` and the `steps`.
3. Call `useTours(screen, ready)` once for the screen. `ready` is true when the screen's data has loaded and the targets
   are on the page.
4. Add `tours` to the `/api/me` stubs of the screen's component specs, if they are untyped (see [Tests](#tests)).
5. Add usage events (see [Measure it](#measure-it)).

### Example

This made-up tour of the stories board is not in the registry.

```ts
import { boardTestIds } from '../board/testIds';
import type { TourDefinition } from './types';

const boardIntro: TourDefinition = {
  id: 'board-intro',
  version: 1,
  screen: 'storiesBoard',
  steps: [
    { target: null, title: 'Your board', body: 'Each card is a story. It moves right as the work moves on.' },
    { target: boardTestIds.columnHeader, title: 'Columns', body: 'A column is one stage of the work.', side: 'bottom' },
    { target: boardTestIds.filterToggle, title: 'Filter', body: 'Show only the cards you care about.', side: 'bottom' },
  ],
};
```

Then call the hook. The page components in `pages/` read little data of their own (see
[navigation.md](navigation.md#pages)), so call it in the component that has the screen's data. For the boards that is
`features/board/grid/LoadedBoard.tsx`, above its loading return:

```ts
useTours(boardRouteIds[level], view.data !== undefined);
```

`boardRouteIds` is in `pages/pageRouteIds.ts`. One component draws all three boards, so pass the route id for the
level. The example tour then runs on the stories board only.

## Change a tour

- A copy fix keeps the `version`. Nobody sees the tour again.
- When the feature changes, raise the `version`. Everyone sees the tour again.
- Never rename an id, reuse an old one or lower a version. The id and version are what is stored for each user.

## Steps

- `target` is a test id value, or `null` for a centred step with nothing lit. Never a CSS selector.
- A step whose target is missing or hidden when the tour starts is skipped. A tour with no steps left does not run and is
  not marked seen.
- `side` is optional: `top`, `right`, `bottom` or `left`.
- Write one idea per step, in about 25 words or fewer, in plain words.

## Seen state

Seen versions are the user's `tours` preference, a JSON object from tour id to the version seen:

```json
{ "board-intro": 1 }
```

The client writes the whole object with `PUT /api/me/preferences/tours`. The server accepts an object with:

- at most 200 entries and no repeated keys
- kebab-case keys of at most 64 characters
- whole-number values from 1 to 2147483647

`GET /api/me` returns it as `tours: { enabled, seen }`. A tour is due when `version` is greater than `seen[id]`, or than
0 if there is no entry. Reset views does not clear it.

## Tests

`features/tours/registry.test.ts` checks every registered tour: a unique kebab-case id, a whole version from 1, at least
one step, a known screen, and targets that are real test ids.

Tours are off by default in every .NET test host (`NoTours`) and in the `meDto()` fixtures, so other tests never meet an
overlay.

### Component spec

Turn tours on with `meDto` and stub the save with `stubTours`:

```ts
import { stubInstance } from '../auth/authFixtures';
import { meDto, stubShell } from '../shell/shellFixtures';
import { stubTours } from './tourFixtures';

const me = meDto({
  timeZone: 'Asia/Bangkok',
  timeZoneLabel: 'Asia/Bangkok (UTC+07:00)',
  tours: { enabled: true, seen: {} },
});

await stubShell(page, { me });
await stubInstance(page);
await stubTours(page, { me });
// The screen's own stubs go here. The last registered route wins.
```

- That `stubShell` does not answer `GET /api/auth/instance`, so call `stubInstance` too.
- Give `me` a time zone. With `timeZone: null` the shell sends `PUT /api/me/time-zone`.
- Pass `me` to `stubTours` so that a refetch of `/api/me` returns what was saved.
- Walk the tour by clicking `tour-next` until `tour-done` shows, then click that. Don't count steps. The ids are in
  `toursTestIds`.
- The popover has `data-tour` (the tour id) and `data-step` (from 0, counting only the steps shown).
- During a tour the page takes no pointer events. To click something on the page mid-tour, use `dispatchEvent('click')`.

Use `features/tours/TourHarness.spec.tsx` and `features/tours/ct/TourHarness.tsx` as the reference. The harness brings its
own tours through `TourRegistryContext`.

When you add a screen's first tour, check its `/api/me` stubs. An untyped one (as in `pages/pagesFixtures.ts`,
`features/workItem/ct/stubDetails.ts` or `AppRoutes.spec.tsx`) needs `tours: { enabled: false, seen: {} }` added. Typed
`MeDto` fixtures already have it.

### Acceptance test

A test that needs a real tour turns the real state back on in its class:

```csharp
protected override Action<IServiceCollection>? ConfigureTestServices => TourServices.Register;
```

## Look

The popover has the class `sl-tour`, styled from `src/ShipLean.Client/src/styles/tokens.css`, in light and
dark and both densities. There is no animation under reduced motion. Don't restyle a single tour.

## Measure it

The tour code sends no usage events. The first real tour should add events for started, finished and skipped, and compare
them with use of the screen it explains, over the same period. See [analytics.md](analytics.md).

## Don't

- use CSS selectors as targets
- keep seen state in `localStorage` or `sessionStorage`
- make one tour span several pages
- put a tour on a screen that has no `ready` signal
- add a test-only switch to production code
