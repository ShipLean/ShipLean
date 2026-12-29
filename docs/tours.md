# Guided tours

A guided tour dims the page, lights up one element and explains it in a popover with Next, Back and close controls. It
runs on [driver.js](https://driverjs.com). The code is in `src/ShipLean.Client/src/features/tours/`.
Paths below that start with `features/` or `pages/`, and `AppRoutes.spec.tsx`, are under `src/ShipLean.Client/src/`.

## When a tour runs

A tour belongs to one screen: a `RouteId` from `src/ShipLean.Client/src/routes.ts`. It runs on the user's first visit to
that screen, and again for everyone after its `version` goes up.

It does not start:

- while the screen is loading or has failed to load
- while a work item modal is open (`?item=`)
- while another tour is running

At most one tour starts by itself each time the screen mounts. If a screen has two unseen tours, the second waits for the
next visit.

Closing a tour in any way (finishing, skipping, the close button, Esc, a click on the dimmed page) marks it seen. Leaving
the screen in the middle of a tour does not, and nor does opening a work item: the tour ends and comes back on the next
visit. If saving fails, the app shows a toast and does not retry.

"Replay tour" in the user menu shows only on a screen that has a tour. It runs all of that screen's tours, one after
another, even the seen ones and even when tours are off. If the component that calls `useTours` is mounted but not ready, the
replay waits. A replay chosen before that component has mounted is lost; on the boards, that is while the list of boards
is loading.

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

This made-up tour of the stories board is not in the registry. To try it, this goes in `features/tours/registry.ts`:

```ts
import { boardTestIds } from '../board/testIds';

const boardIntro: TourDefinition = {
  id: 'board-intro',
  version: 1,
  screen: 'storiesBoard',
  steps: [
    {
      target: null,
      title: 'Your board',
      body: 'Each card is a story. It moves right as the work moves on.',
    },
    {
      target: boardTestIds.columnHeader,
      title: 'Columns',
      body: 'A column is one stage of the work.',
      side: 'bottom',
    },
    {
      target: boardTestIds.filterToggle,
      title: 'Filter',
      body: 'Show only the cards you care about.',
      side: 'bottom',
    },
  ],
};

export const tours: readonly TourDefinition[] = [boardIntro];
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
- A step whose target is missing or hidden when the tour starts is skipped. Only the first element with that test id is
  looked at.
- A tour with no steps left does not run and is not marked seen. While it is the screen's first unseen tour, the later
  ones do not start either.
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

Mount the component that calls `useTours`, in the feature's harness if it has one (`BoardHarness` for the boards). If you
mount `AppRoutes`, also stub `/api/projects/by-key/SHIP`: the `stubShell` below answers it with 404.

Turn tours on with `meDto`, and register `stubTours` after every other stub. This spec walks the example tour:

```tsx
import { expect, test } from '@playwright/experimental-ct-react';
import { stubInstance } from '../auth/authFixtures';
import { BoardHarness } from '../board/ct/BoardHarness';
import { storiesBoard } from '../board/ct/fixtures';
import { stubBoard } from '../board/ct/stubApi';
import { meDto, stubShell } from '../shell/shellFixtures';
import { toursTestIds } from './testIds';
import { stubTours } from './tourFixtures';

const me = meDto({
  timeZone: 'Asia/Bangkok',
  timeZoneLabel: 'Asia/Bangkok (UTC+07:00)',
  tours: { enabled: true, seen: {} },
});

test('boardIntro_WhenWalkedThrough_ShouldBeSavedAsSeen', async ({ mount, page }) => {
  const saved: unknown[] = [];
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await stubShell(page, { me });
  await stubInstance(page);
  await stubBoard(page, storiesBoard());
  // Last, because the last registered route wins and stubBoard also answers preference writes.
  await stubTours(page, { me, onSaved: (seen) => saved.push(seen) });
  await mount(<BoardHarness />, { hooksConfig: { route: '/p/SHIP/boards/stories' } });

  const next = page.getByTestId(toursTestIds.tourNext);
  await expect(page.getByTestId(toursTestIds.tourPopover)).toBeVisible();
  while (await next.isVisible()) await next.click();
  await page.getByTestId(toursTestIds.tourDone).click();

  await expect.poll(() => saved).toEqual([{ 'board-intro': 1 }]);
});
```

- That `stubShell` does not answer `GET /api/auth/instance`, so call `stubInstance` too.
- Give `me` a time zone. With `timeZone: null` the shell sends `PUT /api/me/time-zone`.
- Pass `me` to `stubTours` so that a refetch of `/api/me` returns what was saved.
- Ask for reduced motion: driver.js ignores the arrow keys while a step animates.
- Click `tour-next` until `tour-done` shows, then click that. Don't count steps.
- The popover has `data-tour` (the tour id) and `data-step` (from 0, counting only the steps shown).
- During a tour only the popover and the lit element take pointer events. To click anything else mid-tour, use
  `dispatchEvent('click')`.

For more cases see `features/tours/useTours.spec.tsx`, `features/tours/TourHarness.spec.tsx` and
`features/tours/ct/TourHarness.tsx`. The harness brings its own tours through `TourRegistryContext`.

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
