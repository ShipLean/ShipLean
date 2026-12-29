import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { stubInstance } from '../auth/authFixtures';
import { meDto, stubShell } from '../shell/shellFixtures';
import { shellTestIds } from '../shell/testIds';
import { tourHarnessIds as ids } from './ct/harnessIds';
import { TourHarness } from './ct/TourHarness';
import { stubTours } from './tourFixtures';

const route = '/p/SHIP/backlogs/stories';
// With a zone set, the shell has none to store.
const me = meDto({ timeZone: 'Asia/Bangkok', timeZoneLabel: 'Asia/Bangkok (UTC+07:00)' });

async function stubs(page: Page) {
  await stubShell(page, { me });
  // The shell's user menu reads it; stubShell leaves it out.
  await stubInstance(page);
  await stubTours(page);
}

test('TourHarness_WhenMounted_ShouldShowBothTargets', async ({ mount, page }) => {
  const unstubbed: string[] = [];
  // First, so every stub registered after it wins.
  await page.route('**/api/**', (request) => {
    unstubbed.push(request.request().url());
    return request.abort();
  });
  await stubs(page);
  await mount(<TourHarness />, { hooksConfig: { fullWindow: true, route } });

  await expect(page.getByTestId(shellTestIds.projectButton)).toContainText('Shipping');
  await expect(page.getByTestId(ids.targetA)).toBeVisible();
  await expect(page.getByTestId(ids.targetB)).toBeVisible();
  await expect(page.getByTestId(ids.replays)).toHaveText('0');
  await expect(page.getByTestId(ids.decision)).toHaveText('');
  expect(unstubbed).toEqual([]);
});

test('TourHarness_WhenReplayClicked_ShouldCountTheRequest', async ({ mount, page }) => {
  await stubs(page);
  await mount(<TourHarness />, { hooksConfig: { fullWindow: true, route } });

  await page.getByTestId(ids.replay).click();

  await expect(page.getByTestId(ids.replays)).toHaveText('1');
});

test('TourHarness_WhenCloseItemClicked_ShouldDropTheItemQuery', async ({ mount, page }) => {
  await stubs(page);
  await mount(<TourHarness />, {
    hooksConfig: { fullWindow: true, route: `${route}?mode=tree&item=SHIP-1` },
  });
  await expect(page.getByTestId(ids.location)).toHaveText(`${route}?mode=tree&item=SHIP-1`);

  await page.getByTestId(ids.closeItem).click();

  await expect(page.getByTestId(ids.location)).toHaveText(`${route}?mode=tree`);
});

const saveThenRead = (page: Page) =>
  page.evaluate(async () => {
    const put = await fetch('/api/me/preferences/tours', {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ 'harness-one': 1 }),
    });
    const read = (await (await fetch('/api/me')).json()) as { tours: unknown };
    return { status: put.status, tours: read.tours };
  });

test('stubTours_WhenSavedThenRefetched_ShouldServeTheSavedSeen', async ({ mount, page }) => {
  const saved: unknown[] = [];
  await stubShell(page, { me });
  await stubTours(page, {
    me: { ...me, tours: { enabled: true, seen: { 'harness-two': 1 } } },
    onSaved: (seen) => saved.push(seen),
  });
  await mount(<TourHarness />, { hooksConfig: { fullWindow: true, route } });

  const result = await saveThenRead(page);

  expect(result).toEqual({ status: 204, tours: { enabled: true, seen: { 'harness-one': 1 } } });
  expect(saved).toEqual([{ 'harness-one': 1 }]);
});

test('stubTours_WhenSaveFails_ShouldRefuseAndKeepSeen', async ({ mount, page }) => {
  const saved: unknown[] = [];
  await stubShell(page, { me });
  await stubTours(page, { me, fail: true, onSaved: (seen) => saved.push(seen) });
  await mount(<TourHarness />, { hooksConfig: { fullWindow: true, route } });

  const result = await saveThenRead(page);

  expect(result).toEqual({ status: 400, tours: { enabled: false, seen: {} } });
  expect(saved).toEqual([{ 'harness-one': 1 }]);
});
