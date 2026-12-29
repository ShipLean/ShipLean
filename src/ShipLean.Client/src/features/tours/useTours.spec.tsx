import { expect, test } from '@playwright/experimental-ct-react';
import type { Page, Route } from 'playwright';
import type { MeDto } from '@shiplean/core/api/me';
import { componentTestIds } from '../../components/testIds';
import { appTestIds } from '../../testIds';
import { stubInstance } from '../auth/authFixtures';
import { meDto, stubShell } from '../shell/shellFixtures';
import { shellTestIds } from '../shell/testIds';
import { tourHarnessIds as ids } from './ct/harnessIds';
import { ItemModalStandIn } from './ct/ItemModalStandIn';
import { TourHarness } from './ct/TourHarness';
import { toursTestIds } from './testIds';
import { stubTours } from './tourFixtures';

const route = '/p/SHIP/backlogs/stories';
const seenAll = { 'harness-one': 1, 'harness-two': 1, 'harness-missing': 1 };
const toastText = "Could not save that you've seen this tour.";
const loadToastText = 'Could not start the tour. Reload the page and try again.';
const openItem = 'tour-spec-open-item';

function meWith(seen: Record<string, number> = {}, overrides: Partial<MeDto> = {}): MeDto {
  return meDto({
    timeZone: 'Asia/Bangkok',
    timeZoneLabel: 'Asia/Bangkok (UTC+07:00)',
    tours: { enabled: true, seen },
    ...overrides,
  });
}

async function setup(page: Page, me: MeDto = meWith(), fail = false) {
  const saved: unknown[] = [];
  await stubShell(page, { me });
  await stubInstance(page);
  await stubTours(page, { me, fail, onSaved: (seen) => saved.push(seen) });
  return saved;
}

// driver.js ignores the arrow keys while a step animates, so tests that step run without motion.
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

const mountOptions = { hooksConfig: { fullWindow: true, route } };

// Holds back the request for driver.js's chunk until released.
async function holdDriver(page: Page) {
  const held: Route[] = [];
  await page.route(/\/assets\/driver[^/]*\.js$/, (request) => {
    held.push(request);
  });
  return {
    requested: () => expect.poll(() => held.length).toBe(1),
    release: () => held[0].fallback(),
  };
}

const popoverOf = (page: Page) => page.getByTestId(toursTestIds.tourPopover);

// driver.js drops an arrow key until the frame that ends a step's transition has run.
const nextFrame = (page: Page) =>
  page.evaluate(
    () => new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(done))),
  );

test('useTours_WhenUnseen_ShouldRunFirstTourAndSaveOnDone', async ({ mount, page }) => {
  const saved = await setup(page);
  await mount(<TourHarness />, mountOptions);

  await page.getByTestId(ids.ready).click();

  const popover = popoverOf(page);
  await expect(popover).toHaveAttribute('data-tour', 'harness-one');
  await expect(popover).toHaveAttribute('data-step', '0');
  await expect(popover).toContainText('One, first step');
  await expect(popover).toContainText('1 of 2');
  await expect(page.getByTestId(toursTestIds.tourNext)).toHaveText('Next');
  await page.getByTestId(toursTestIds.tourNext).click();
  await expect(popover).toHaveAttribute('data-step', '1');
  await expect(page.getByTestId(toursTestIds.tourPrev)).toHaveText('Back');
  await expect(page.getByTestId(toursTestIds.tourDone)).toHaveText('Done');
  await page.getByTestId(toursTestIds.tourDone).click();

  await expect(popover).toHaveCount(0);
  await expect.poll(() => saved).toEqual([{ 'harness-one': 1 }]);
});

test('useTours_WhenArrowsPressed_ShouldStep', async ({ mount, page }) => {
  await setup(page);
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  const popover = popoverOf(page);
  await expect(popover).toHaveAttribute('data-step', '0');

  await nextFrame(page);
  await page.keyboard.press('ArrowRight');
  await expect(popover).toHaveAttribute('data-step', '1');
  await nextFrame(page);
  await page.keyboard.press('ArrowLeft');

  await expect(popover).toHaveAttribute('data-step', '0');
});

test('useTours_WhenSkipped_ShouldSaveTheVersion', async ({ mount, page }) => {
  const saved = await setup(page);
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();

  await page.getByTestId(toursTestIds.tourClose).click();

  await expect(popoverOf(page)).toHaveCount(0);
  await expect.poll(() => saved).toEqual([{ 'harness-one': 1 }]);
});

test('useTours_WhenEscPressed_ShouldSaveTheVersion', async ({ mount, page }) => {
  const saved = await setup(page);
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  await expect(popoverOf(page)).toBeVisible();

  await page.keyboard.press('Escape');

  await expect(popoverOf(page)).toHaveCount(0);
  await expect.poll(() => saved).toEqual([{ 'harness-one': 1 }]);
});

test('useTours_WhenOverlayClicked_ShouldSaveTheVersion', async ({ mount, page }) => {
  const saved = await setup(page);
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  await expect(popoverOf(page)).toBeVisible();
  // driver.js adds the overlay a frame after the popover: wait until it is what a click there would hit.
  await expect
    .poll(() => page.evaluate(() => document.elementFromPoint(1200, 700) instanceof SVGElement))
    .toBe(true);

  await page.mouse.click(1200, 700);

  await expect(popoverOf(page)).toHaveCount(0);
  await expect.poll(() => saved).toEqual([{ 'harness-one': 1 }]);
});

// With motion on: driver.js has not finished its first transition when the × is clicked.
test('useTours_WhenClosedWhileAnimating_ShouldSaveAndStayFree', async ({ mount, page }) => {
  await page.emulateMedia({ reducedMotion: 'no-preference' });
  const saved = await setup(page);
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();

  await page.getByTestId(toursTestIds.tourClose).click();

  await expect.poll(() => saved).toEqual([{ 'harness-one': 1 }]);
  await page.getByTestId(ids.replay).click();
  await expect(popoverOf(page)).toHaveAttribute('data-tour', 'harness-one');
});

const bodyHasClass = (page: Page, name: string) =>
  page.evaluate((value) => document.body.classList.contains(value), name);

test('useTours_WhenReducedMotion_ShouldNotAnimate', async ({ mount, page }) => {
  await setup(page);
  await mount(<TourHarness />, mountOptions);

  await page.getByTestId(ids.ready).click();

  await expect(popoverOf(page)).toBeVisible();
  expect(await bodyHasClass(page, 'driver-fade')).toBe(false);
});

test('useTours_WhenMotionAllowed_ShouldAnimate', async ({ mount, page }) => {
  await page.emulateMedia({ reducedMotion: 'no-preference' });
  await setup(page);
  await mount(<TourHarness />, mountOptions);

  await page.getByTestId(ids.ready).click();

  await expect(popoverOf(page)).toBeVisible();
  expect(await bodyHasClass(page, 'driver-fade')).toBe(true);
});

test('useTours_WhenClosed_ShouldReturnFocus', async ({ mount, page }) => {
  await setup(page);
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  await page.getByTestId(toursTestIds.tourNext).click();
  await expect(popoverOf(page)).toHaveAttribute('data-step', '1');

  await page.keyboard.press('Escape');

  await expect(popoverOf(page)).toHaveCount(0);
  await expect(page.getByTestId(ids.ready)).toBeFocused();
});

test('useTours_WhenSeen_ShouldRunTheNextPendingTour', async ({ mount, page }) => {
  const saved = await setup(page, meWith({ 'harness-one': 1 }));
  await mount(<TourHarness />, mountOptions);

  await page.getByTestId(ids.ready).click();

  await expect(popoverOf(page)).toHaveAttribute('data-tour', 'harness-two');
  await page.getByTestId(toursTestIds.tourDone).click();
  await expect.poll(() => saved).toEqual([{ 'harness-one': 1, 'harness-two': 1 }]);
});

test('useTours_WhenAllSeen_ShouldShowNothing', async ({ mount, page }) => {
  await setup(page, meWith(seenAll));
  await mount(<TourHarness />, mountOptions);

  await page.getByTestId(ids.ready).click();

  await expect(page.getByTestId(ids.decision)).toHaveText('none');
  await expect(popoverOf(page)).toHaveCount(0);
});

test('useTours_WhenTargetMissing_ShouldNotRunOrSave', async ({ mount, page }) => {
  const saved = await setup(page, meWith({ 'harness-one': 1, 'harness-two': 1 }));
  await mount(<TourHarness />, mountOptions);

  await page.getByTestId(ids.ready).click();

  await expect(page.getByTestId(ids.decision)).toHaveText('none');
  await expect(popoverOf(page)).toHaveCount(0);
  expect(saved).toEqual([]);
});

test('useTours_WhenDisabled_ShouldShowNothing', async ({ mount, page }) => {
  await setup(page, meWith({}, { tours: meDto().tours }));
  await mount(<TourHarness />, mountOptions);

  await page.getByTestId(ids.ready).click();

  await expect(page.getByTestId(ids.decision)).toHaveText('none');
  await expect(popoverOf(page)).toHaveCount(0);
});

test('useTours_WhenNotReady_ShouldWait', async ({ mount, page }) => {
  await setup(page);
  await mount(<TourHarness />, mountOptions);
  // The shell has its user, so only `ready` is left to wait for.
  await expect(page.getByTestId(shellTestIds.userButton)).toBeVisible();

  await expect(page.getByTestId(ids.decision)).toHaveText('');
  await expect(popoverOf(page)).toHaveCount(0);
  await page.getByTestId(ids.ready).click();

  await expect(popoverOf(page)).toHaveAttribute('data-tour', 'harness-one');
  await expect(page.getByTestId(ids.decision)).toHaveText('harness-one');
});

test('useTours_WhenItemModalOpen_ShouldNotStart', async ({ mount, page }) => {
  await setup(page);
  await mount(<TourHarness />, {
    hooksConfig: { fullWindow: true, route: `${route}?item=SHIP-1` },
  });
  await page.getByTestId(ids.ready).click();
  await expect(page.getByTestId(ids.ready)).toContainText('true');
  await expect(page.getByTestId(shellTestIds.userButton)).toBeVisible();

  await expect(page.getByTestId(ids.decision)).toHaveText('');
  await expect(popoverOf(page)).toHaveCount(0);
  await page.getByTestId(ids.closeItem).click();

  await expect(popoverOf(page)).toHaveAttribute('data-tour', 'harness-one');
});

test('useTours_WhenReplayRequested_ShouldRunEvenIfSeen', async ({ mount, page }) => {
  const saved = await setup(page, meWith(seenAll));
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  await expect(page.getByTestId(ids.decision)).toHaveText('none');

  await page.getByTestId(ids.replay).click();

  const popover = popoverOf(page);
  await expect(popover).toHaveAttribute('data-tour', 'harness-one');
  await expect(popover).toHaveCount(1);
  await page.getByTestId(toursTestIds.tourClose).click();
  await expect(popover).toHaveAttribute('data-tour', 'harness-two');
  await page.getByTestId(toursTestIds.tourDone).click();
  // harness-missing has nothing to point at: it is skipped and not saved again.
  await expect(popover).toHaveCount(0);
  await expect.poll(() => saved).toEqual([seenAll, seenAll]);
});

test('useTours_WhenReplayRequestedBeforeReady_ShouldWait', async ({ mount, page }) => {
  await setup(page, meDto({ timeZone: 'Asia/Bangkok' }));
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.replay).click();
  await expect(page.getByTestId(ids.replays)).toHaveText('1');
  await expect(popoverOf(page)).toHaveCount(0);

  await page.getByTestId(ids.ready).click();

  // Tours are disabled for this user: a replay runs all the same.
  await expect(popoverOf(page)).toHaveAttribute('data-tour', 'harness-one');
});

test('useTours_WhenReplayedToursCloseBeforeTheSave_ShouldKeepBoth', async ({ mount, page }) => {
  const saved = await setup(page);
  let release = () => {};
  const held = new Promise<void>((resolve) => (release = resolve));
  await page.route('**/api/me/preferences/tours', async (request) => {
    await held;
    await request.fallback();
  });
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.replay).click();
  await page.getByTestId(ids.ready).click();

  await page.getByTestId(toursTestIds.tourClose).click();
  await expect(popoverOf(page)).toHaveAttribute('data-tour', 'harness-two');
  await page.getByTestId(toursTestIds.tourClose).click();
  await expect(popoverOf(page)).toHaveCount(0);
  release();

  await expect
    .poll(() => saved)
    .toEqual([{ 'harness-one': 1 }, { 'harness-one': 1, 'harness-two': 1 }]);
});

test('useTours_WhenSaveFails_ShouldToast', async ({ mount, page }) => {
  await setup(page, meWith(), true);
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();

  await page.getByTestId(toursTestIds.tourClose).click();

  await expect(page.getByTestId(componentTestIds.toast)).toContainText(toastText);
});

test('useTours_WhenSaveFails_ShouldNotRunAgain', async ({ mount, page }) => {
  await setup(page, meWith(), true);
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  await page.getByTestId(toursTestIds.tourClose).click();
  await expect(page.getByTestId(componentTestIds.toast)).toContainText(toastText);
  await expect(popoverOf(page)).toHaveCount(0);
  await expect(page.getByTestId(ids.decision)).toHaveText('harness-one');

  await page.getByTestId(ids.replay).click();

  await expect(page.getByTestId(ids.replays)).toHaveText('1');
  await expect(popoverOf(page)).toHaveAttribute('data-tour', 'harness-one');
  await expect(popoverOf(page)).toHaveAttribute('data-step', '0');
});

test('useTours_WhenFirstTourDone_ShouldNotChainTheNext', async ({ mount, page }) => {
  const saved = await setup(page);
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  await page.getByTestId(toursTestIds.tourNext).click();
  await page.getByTestId(toursTestIds.tourDone).click();
  await expect.poll(() => saved).toEqual([{ 'harness-one': 1 }]);
  await expect(popoverOf(page)).toHaveCount(0);

  // harness-two is pending, and a flip of `ready` is another chance to start it.
  await page.getByTestId(ids.ready).click();
  await page.getByTestId(ids.ready).click();
  await expect(page.getByTestId(ids.ready)).toContainText('true');
  await expect(popoverOf(page)).toHaveCount(0);
  await page.getByTestId(ids.replay).click();

  await expect(page.getByTestId(ids.replays)).toHaveText('1');
  await expect(popoverOf(page)).toHaveAttribute('data-tour', 'harness-one');
  await expect(popoverOf(page)).toHaveAttribute('data-step', '0');
});

test('useTours_WhenUnmountedMidTour_ShouldNotSave', async ({ mount, page }) => {
  const saved = await setup(page);
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  await expect(popoverOf(page)).toBeVisible();

  // The tour turns pointer events off outside it, so the click is dispatched.
  await page.getByTestId(shellTestIds.navSprints).dispatchEvent('click');

  await expect(page.getByTestId(ids.location)).toHaveText('/p/SHIP/sprints');
  await expect(popoverOf(page)).toHaveCount(0);
  expect(await bodyHasClass(page, 'driver-active')).toBe(false);
  // Back again: a new mount, still unseen, and no tour left marked as running.
  await page.getByTestId(shellTestIds.navBacklogs).click();
  await page.getByTestId(ids.ready).click();
  await expect(popoverOf(page)).toHaveAttribute('data-tour', 'harness-one');
  expect(saved).toEqual([]);
});

test('useTours_WhenLeftWhileLoading_ShouldRunOnTheNextVisit', async ({ mount, page }) => {
  await setup(page);
  const driver = await holdDriver(page);
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  await driver.requested();

  await page.getByTestId(shellTestIds.navSprints).click();
  await expect(page.getByTestId(ids.location)).toHaveText('/p/SHIP/sprints');
  await driver.release();
  await page.getByTestId(shellTestIds.navBacklogs).click();
  await expect(page.getByTestId(ids.decision)).toHaveText('');
  await expect(popoverOf(page)).toHaveCount(0);
  await page.getByTestId(ids.ready).click();

  await expect(popoverOf(page)).toHaveAttribute('data-tour', 'harness-one');
  await expect(popoverOf(page)).toHaveCount(1);
});

test('useTours_WhenReplayRequestedWhileLoading_ShouldRunTheReplayOnly', async ({ mount, page }) => {
  await setup(page);
  const driver = await holdDriver(page);
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  await driver.requested();

  await page.getByTestId(ids.replay).click();
  await expect(page.getByTestId(ids.replays)).toHaveText('1');
  await driver.release();

  const popover = popoverOf(page);
  await expect(popover).toHaveAttribute('data-tour', 'harness-one');
  await expect(popover).toHaveCount(1);
  await page.getByTestId(toursTestIds.tourClose).click();
  await expect(popover).toHaveAttribute('data-tour', 'harness-two');
  await page.getByTestId(toursTestIds.tourClose).click();
  await expect(popover).toHaveCount(0);
});

test('useTours_WhenDriverFailsToLoad_ShouldNotStayRunning', async ({ mount, page }) => {
  await setup(page);
  await page.route(/\/assets\/driver[^/]*\.js$/, (request) => request.abort());
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  await expect(page.getByTestId(ids.decision)).toHaveText('none');

  // A new mount decides again only if the failed one let go.
  await page.getByTestId(shellTestIds.navSprints).click();
  await page.getByTestId(shellTestIds.navBacklogs).click();
  await expect(page.getByTestId(ids.decision)).toHaveText('');
  await page.getByTestId(ids.ready).click();

  await expect(page.getByTestId(ids.decision)).toHaveText('none');
  await expect(popoverOf(page)).toHaveCount(0);
  await expect(page.getByTestId(componentTestIds.toast)).toHaveCount(0);
});

test('useTours_WhenDriverFailsToLoadForAReplay_ShouldToast', async ({ mount, page }) => {
  await setup(page, meWith(seenAll));
  await page.route(/\/assets\/driver[^/]*\.js$/, (request) => request.abort());
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  await expect(page.getByTestId(ids.decision)).toHaveText('none');

  await page.getByTestId(ids.replay).click();

  await expect(page.getByTestId(componentTestIds.toast)).toHaveText(new RegExp(loadToastText));
  await expect(popoverOf(page)).toHaveCount(0);
});

// Closing the item modal with Esc starts the waiting tour on keydown; the keyup is still to come.
test('useTours_WhenEscClosedTheItemModal_ShouldKeepTheTour', async ({ mount, page }) => {
  const saved = await setup(page);
  await mount(
    <div>
      <TourHarness />
      <ItemModalStandIn openTestId={openItem} />
    </div>,
    { hooksConfig: { fullWindow: true, route: `${route}?item=SHIP-1` } },
  );
  await expect(page.getByTestId(componentTestIds.dialog)).toBeFocused();
  // The modal covers the page, so the click is dispatched.
  await page.getByTestId(ids.ready).dispatchEvent('click');

  await page.keyboard.down('Escape');
  await expect(popoverOf(page)).toBeVisible();
  // A held key repeats; a repeat is not a new press.
  await page.keyboard.down('Escape');
  await page.keyboard.up('Escape');

  await nextFrame(page);
  await expect(popoverOf(page)).toBeVisible();
  expect(saved).toEqual([]);
  await page.keyboard.press('Escape');
  await expect(popoverOf(page)).toHaveCount(0);
  await expect.poll(() => saved).toEqual([{ 'harness-one': 1 }]);
});

test('useTours_WhenItemOpensMidTour_ShouldTearDownWithoutSaving', async ({ mount, page }) => {
  const saved = await setup(page);
  await mount(
    <div>
      <TourHarness />
      <ItemModalStandIn openTestId={openItem} />
    </div>,
    mountOptions,
  );
  await page.getByTestId(ids.ready).click();
  await expect(popoverOf(page)).toBeVisible();
  // The lit element still takes clicks.
  await page.getByTestId(ids.targetA).click({ trial: true });

  await page.getByTestId(openItem).dispatchEvent('click');

  await expect(page.getByTestId(componentTestIds.dialog)).toBeVisible();
  await expect(popoverOf(page)).toHaveCount(0);
  expect(await bodyHasClass(page, 'driver-active')).toBe(false);
  await page.getByTestId(componentTestIds.dialogClose).click();
  // No second automatic run on this mount; a replay finds nothing left running.
  await expect(page.getByTestId(componentTestIds.dialog)).toHaveCount(0);
  await expect(popoverOf(page)).toHaveCount(0);
  expect(saved).toEqual([]);
  await page.getByTestId(ids.replay).click();
  await expect(popoverOf(page)).toHaveAttribute('data-tour', 'harness-one');
});

test('useTours_WhenReadyDropsMidTour_ShouldTearDownAndDropTheQueue', async ({ mount, page }) => {
  const saved = await setup(page, meWith(seenAll));
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  await page.getByTestId(ids.replay).click();
  await expect(popoverOf(page)).toHaveAttribute('data-tour', 'harness-one');

  await page.getByTestId(ids.ready).dispatchEvent('click');

  await expect(page.getByTestId(ids.ready)).toContainText('false');
  await expect(popoverOf(page)).toHaveCount(0);
  await page.getByTestId(ids.ready).click();
  await expect(page.getByTestId(ids.ready)).toContainText('true');
  // harness-two was queued behind the torn-down tour.
  await expect(popoverOf(page)).toHaveCount(0);
  expect(saved).toEqual([]);
  await page.getByTestId(ids.replay).click();
  await expect(popoverOf(page)).toHaveAttribute('data-tour', 'harness-one');
});

test('useTours_WhenEnterPressedTwice_ShouldStepThroughToDone', async ({ mount, page }) => {
  const saved = await setup(page);
  await mount(<TourHarness />, mountOptions);
  await page.getByTestId(ids.ready).click();
  await expect(page.getByTestId(toursTestIds.tourNext)).toBeFocused();

  await nextFrame(page);
  await page.keyboard.press('Enter');
  await expect(popoverOf(page)).toHaveAttribute('data-step', '1');
  await expect(page.getByTestId(toursTestIds.tourDone)).toBeFocused();
  await nextFrame(page);
  await page.keyboard.press('Enter');

  await expect(popoverOf(page)).toHaveCount(0);
  await expect.poll(() => saved).toEqual([{ 'harness-one': 1 }]);
});

const backgroundOf = (page: Page, testId: string) =>
  page.getByTestId(testId).evaluate((element) => getComputedStyle(element).backgroundColor);

test('useTours_WhenDarkTheme_ShouldUseTokens', async ({ mount, page }) => {
  await setup(page, meWith({}, { theme: 'dark' }));
  await mount(<TourHarness />, mountOptions);

  await page.getByTestId(ids.ready).click();

  await expect(popoverOf(page)).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.dataset.theme)).toBe('dark');
  const panel = await backgroundOf(page, appTestIds.shellTopBar);
  expect(await backgroundOf(page, toursTestIds.tourPopover)).toBe(panel);
});
