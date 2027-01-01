import { expect, test } from '@playwright/experimental-ct-react';
import { stubFindings } from '../../features/findings/ct/stubFindings';
import { FindingsHarness } from '../../features/findings/ct/FindingsHarness';
import { findingsHarnessIds } from '../../features/findings/ct/harnessIds';
import { findingsTestIds as ids } from '../../features/findings/testIds';
import {
  edgeNames,
  FINDINGS_ROUTE,
  LONG_HOST,
  LONG_NAME,
  longHost,
  manyCalls,
  stubFindingsShell,
} from './fixtures/findings';
import { phonePageShots } from './shootPhone';

// The Findings page on a phone (390×844): two-line rows and a select. The wide page is findings.spec.tsx.
const at = { hooksConfig: { fullWindow: true, route: FINDINGS_ROUTE } };

test('Findings_OnAPhone_ShouldShowRowsWithoutSidewaysScrolling', async ({ mount, page }) => {
  expect(page.viewportSize()).toEqual({ width: 390, height: 844 });
  await stubFindingsShell(page);
  await stubFindings(page);

  await mount(<FindingsHarness />, at);

  const rows = page.getByTestId(ids.nameRow);
  await expect(rows).toHaveCount(8);
  await expect(rows.first()).toHaveText('check_noteMCP tool · 19 people (23%)412+37% from 301');
  // The top bar names the screen; the title stays for screen readers, in a box of one pixel.
  await expect(page.getByTestId(ids.title)).toHaveText('Findings');
  expect((await page.getByTestId(ids.title).boundingBox())!.width).toBeLessThanOrEqual(1);
  await expect(page.getByTestId(ids.header)).toHaveText(
    'FindingsLast 28 days, compared with the 28 before · all 3 installations · 84 active people',
  );
  await expect(page.getByTestId(ids.installationButton)).toHaveCount(0);
  const select = page.getByTestId(ids.installationSelect);
  expect((await select.boundingBox())!.height).toBeGreaterThanOrEqual(32);
  const sizes = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    client: document.documentElement.clientWidth,
  }));
  expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
  // The list does not scroll inside its own panel either.
  const panel = await page
    .getByTestId(ids.names)
    .evaluate((names) => ({ scroll: names.scrollWidth, client: names.clientWidth }));
  expect(panel.scroll).toBeLessThanOrEqual(panel.client);

  await select.selectOption('notes.example.org');

  await expect(page.getByTestId(findingsHarnessIds.location)).toHaveText(
    '/p/SHIP/findings?installation=notes.example.org',
  );
});

test('Findings_OnAPhone_WhenANameIsNewAndLong_ShouldSayNewAloneWithinTheWidth', async ({
  mount,
  page,
}) => {
  await stubFindingsShell(page);
  await stubFindings(page, edgeNames);

  await mount(<FindingsHarness />, at);

  const first = page.getByTestId(ids.nameRow).first();
  // No people where no use carries a person, and no "from" for a new name.
  await expect(first).toHaveText(`${LONG_NAME}Web1,204New`);
  const box = (await first.boundingBox())!;
  expect(box.x + box.width).toBeLessThanOrEqual(390);
  const sizes = await page
    .getByTestId(ids.names)
    .evaluate((names) => ({ scroll: names.scrollWidth, client: names.clientWidth }));
  expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
});

test('Findings_OnAPhone_WhenAHostIsLong_ShouldNotScrollSideways', async ({ mount, page }) => {
  await stubFindingsShell(page);
  await stubFindings(page, longHost);

  await mount(<FindingsHarness />, {
    hooksConfig: { fullWindow: true, route: `${FINDINGS_ROUTE}?installation=${LONG_HOST}` },
  });

  await expect(page.getByTestId(ids.header)).toContainText(LONG_HOST);
  await expect(page.getByTestId(ids.installationSelect)).toHaveValue(LONG_HOST);
  const sizes = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    client: document.documentElement.clientWidth,
  }));
  expect(sizes.client).toBe(390);
  expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
});

test('Findings_OnAPhone_WhenCallsRunToMillions_ShouldKeepTheLabelsInTheirColumn', async ({
  mount,
  page,
}) => {
  await stubFindingsShell(page);
  await stubFindings(page, manyCalls);

  await mount(<FindingsHarness />, at);

  const rows = page.getByTestId(ids.agentRow);
  await expect(rows).toHaveCount(2);
  const overflow = await rows.evaluateAll((items) =>
    items.map((item) => item.lastElementChild!.scrollWidth - item.lastElementChild!.clientWidth),
  );
  expect(overflow).toEqual([0, 0]);
});

phonePageShots([
  {
    name: 'findings',
    route: FINDINGS_ROUTE,
    shell: true,
    fullPage: true,
    arrange: async (page) => {
      await stubFindingsShell(page);
      await stubFindings(page);
    },
    ready: async (page) => {
      await expect(page.getByTestId(ids.agentRow)).toHaveCount(4);
    },
  },
]);
