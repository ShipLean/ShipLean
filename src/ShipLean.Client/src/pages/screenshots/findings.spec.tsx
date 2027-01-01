import { expect, test } from '@playwright/experimental-ct-react';
import { findingsSample, stubFindings } from '../../features/findings/ct/stubFindings';
import { FindingsHarness } from '../../features/findings/ct/FindingsHarness';
import { findingsHarnessIds } from '../../features/findings/ct/harnessIds';
import { findingsTestIds as ids } from '../../features/findings/testIds';
import {
  edgeNames,
  emptyFindings,
  FINDINGS_ROUTE,
  LONG_HOST,
  longHost,
  manyCalls,
  sevenInstallations,
  stubFindingsShell,
} from './fixtures/findings';
import { pageShots, type Page } from './shoot';

// The Findings page (SHIP-3260, mock-up findings-screens.html) at 1440 px, and its pictures. The phone is
// findings.phone.spec.tsx.
const at = (route: string = FINDINGS_ROUTE) => ({ hooksConfig: { fullWindow: true, route } });

const installationOf = (url: string) => new URL(url).searchParams.get('installation');

test('Findings_WhenOpened_ShouldShowEveryNameWithItsNumbers', async ({ mount, page }) => {
  await stubFindingsShell(page);
  await stubFindings(page);

  await mount(<FindingsHarness />, at());

  const rows = page.getByTestId(ids.nameRow);
  await expect(page.getByTestId(ids.title)).toHaveText('Findings');
  expect(await page.getByTestId(ids.title).evaluate((title) => title.tagName)).toBe('H1');
  await expect(page.getByTestId(ids.installations)).toHaveAttribute('role', 'group');
  await expect(page.getByTestId(ids.installations)).toHaveAccessibleName('Installation');
  await expect(page.getByTestId(ids.agents).locator('h2')).toHaveText(
    'Agents 575 tool calls in the same 28 days',
  );
  await expect(rows.locator('th[scope="row"]')).toHaveCount(8);
  await expect(page.getByTestId(ids.header)).toContainText(
    'Last 28 days, compared with the 28 before · all 3 installations · 84 active people',
  );
  await expect(rows).toHaveCount(8);
  await expect(rows).toHaveText(
    findingsSample.names.map((row) =>
      [
        row.name,
        row.sourceLabel,
        row.peopleLabel,
        row.usesLabel,
        row.usesBeforeLabel,
        row.changeLabel,
      ].join(''),
    ),
  );
  await expect(page.getByTestId(ids.installationButton)).toHaveText([
    'All 3',
    'notes.example.com',
    'notes.example.org',
    'team.example.net, new this week',
  ]);
  await expect(page.getByTestId(ids.agents)).toContainText('575 tool calls in the same 28 days');
  const agents = page.getByTestId(ids.agentRow);
  await expect(agents).toHaveText([
    'Claude Code391 (68%)',
    'Codex CLI132 (23%)',
    'Cursor40 (7%)',
    'Unknown12 (2%)',
  ]);
  // The bars are as long as the server says, against the largest.
  const widths = await agents.evaluateAll((items) =>
    items.map((item) => item.querySelector('i')!.getBoundingClientRect().width),
  );
  expect(widths[1] / widths[0]).toBeCloseTo(0.338, 2);
  expect(widths[3] / widths[0]).toBeCloseTo(0.031, 2);
  await expect(page.getByTestId(ids.namesNote)).toHaveCount(0);
});

test('Findings_WhenAnInstallationIsPicked_ShouldAskForItAndKeepItInTheAddress', async ({
  mount,
  page,
}) => {
  await stubFindingsShell(page);
  const { requests } = await stubFindings(page);
  await mount(<FindingsHarness />, at());
  const buttons = page.getByTestId(ids.installationButton);
  const address = page.getByTestId(findingsHarnessIds.location);
  await expect(buttons.first()).toHaveAttribute('aria-pressed', 'true');
  expect(installationOf(requests[0])).toBeNull();

  await buttons.filter({ hasText: 'notes.example.org' }).click();

  await expect(address).toHaveText('/p/SHIP/findings?installation=notes.example.org');
  await expect.poll(() => installationOf(requests.at(-1)!)).toBe('notes.example.org');
  await expect(buttons.filter({ hasText: 'notes.example.org' })).toHaveAttribute(
    'aria-pressed',
    'true',
  );
  await expect(buttons.first()).toHaveAttribute('aria-pressed', 'false');

  await buttons.first().click();

  await expect(address).toHaveText('/p/SHIP/findings');
  await expect(buttons.first()).toHaveAttribute('aria-pressed', 'true');
  expect(requests.filter((url) => url.endsWith('installation='))).toEqual([]);
});

test('Findings_WhileAnotherInstallationLoads_ShouldKeepTheLastAnswerAndSayItIsBusy', async ({
  mount,
  page,
}) => {
  await stubFindingsShell(page);
  await stubFindings(page);
  let answer = () => {};
  const held = new Promise<void>((resolve) => (answer = resolve));
  await page.route(/\/findings\?installation=/, async (route) => {
    await held;
    await route.fulfill({
      json: { ...findingsSample, installationsLabel: 'notes.example.org', agents: null },
    });
  });
  await mount(<FindingsHarness />, at());
  const content = page.getByTestId(ids.content);
  await expect(page.getByTestId(ids.nameRow)).toHaveCount(8);
  await expect(content).toHaveAttribute('aria-busy', 'false');
  const button = page.getByTestId(ids.installationButton).filter({ hasText: 'notes.example.org' });

  await button.click();

  await expect(content).toHaveAttribute('aria-busy', 'true');
  await expect(content).toHaveCSS('opacity', '0.6');
  await expect(page.getByTestId(ids.nameRow)).toHaveCount(8);
  await expect(page.getByTestId(ids.header)).toContainText('all 3 installations');
  await expect(button).toBeFocused();

  answer();

  await expect(content).toHaveAttribute('aria-busy', 'false');
  await expect(content).toHaveCSS('opacity', '1');
  await expect(page.getByTestId(ids.header)).toContainText('notes.example.org');
  await expect(page.getByTestId(ids.agents)).toHaveCount(0);
  await expect(button).toBeFocused();
});

test('Findings_OnATablet_WhenAHostIsLong_ShouldNotScrollSideways', async ({ mount, page }) => {
  await page.setViewportSize({ width: 768, height: 900 });
  await stubFindingsShell(page);
  await stubFindings(page, longHost);

  await mount(<FindingsHarness />, at(`${FINDINGS_ROUTE}?installation=${LONG_HOST}`));

  expect(LONG_HOST).toHaveLength(118);
  await expect(page.getByTestId(ids.header)).toContainText(LONG_HOST);
  const button = page.getByTestId(ids.installationButton).filter({ hasText: LONG_HOST });
  await expect(button).toHaveAttribute('title', LONG_HOST);
  await expect(button).toHaveAccessibleName(LONG_HOST);
  expect((await button.boundingBox())!.width).toBeLessThanOrEqual(320);
  const sizes = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    client: document.documentElement.clientWidth,
  }));
  expect(sizes.scroll).toBeLessThanOrEqual(sizes.client);
});

test('Findings_WhenCallsRunToMillions_ShouldKeepTheLabelsInTheirColumn', async ({
  mount,
  page,
}) => {
  await stubFindingsShell(page);
  await stubFindings(page, manyCalls);

  await mount(<FindingsHarness />, at());

  const rows = page.getByTestId(ids.agentRow);
  await expect(rows).toHaveCount(2);
  const overflow = await rows.evaluateAll((items) =>
    items.map((item) => item.lastElementChild!.scrollWidth - item.lastElementChild!.clientWidth),
  );
  expect(overflow).toEqual([0, 0]);
});

test('Findings_WhenTheAddressNamesTheOnlyInstallation_ShouldAskForItAndOfferAll', async ({
  mount,
  page,
}) => {
  await stubFindingsShell(page);
  const { requests } = await stubFindings(page, {
    ...findingsSample,
    installation: 'notes.example.com',
    installations: [findingsSample.installations[0]],
  });

  await mount(<FindingsHarness />, at(`${FINDINGS_ROUTE}?installation=notes.example.com`));

  await expect(page.getByTestId(ids.installationButton)).toHaveText(['All 1', 'notes.example.com']);
  expect(requests.map(installationOf)).toEqual(['notes.example.com']);
});

test('Findings_WhenThereIsOneInstallation_ShouldShowNoFilter', async ({ mount, page }) => {
  await stubFindingsShell(page);
  await stubFindings(page, {
    ...findingsSample,
    installations: [findingsSample.installations[0]],
  });

  await mount(<FindingsHarness />, at());

  await expect(page.getByTestId(ids.nameRow)).toHaveCount(8);
  await expect(page.getByTestId(ids.installations)).toHaveCount(0);
});

test('Findings_WhenThereAreSevenInstallations_ShouldShowASelect', async ({ mount, page }) => {
  await stubFindingsShell(page);
  const { requests } = await stubFindings(page, sevenInstallations);
  await mount(<FindingsHarness />, at());
  const select = page.getByTestId(ids.installationSelect);
  await expect(select).toHaveValue('');
  await expect(select.locator('option')).toHaveCount(8);
  await expect(select.locator('option').first()).toHaveText('All 7 installations');
  await expect(page.getByTestId(ids.installationButton)).toHaveCount(0);

  await select.selectOption('team3.example.com');

  await expect(page.getByTestId(findingsHarnessIds.location)).toHaveText(
    '/p/SHIP/findings?installation=team3.example.com',
  );
  await expect.poll(() => installationOf(requests.at(-1)!)).toBe('team3.example.com');

  await select.selectOption('');

  await expect(page.getByTestId(findingsHarnessIds.location)).toHaveText('/p/SHIP/findings');
});

test('Findings_WhenThereAreSixInstallations_ShouldShowButtons', async ({ mount, page }) => {
  await stubFindingsShell(page);
  await stubFindings(page, {
    ...sevenInstallations,
    installations: sevenInstallations.installations.slice(0, 6),
  });

  await mount(<FindingsHarness />, at());

  await expect(page.getByTestId(ids.installationButton)).toHaveCount(7);
  await expect(page.getByTestId(ids.installationSelect)).toHaveCount(0);
});

test('Findings_WhenNothingHasArrived_ShouldSayHowToStart', async ({ mount, page }) => {
  await stubFindingsShell(page);
  await stubFindings(page, emptyFindings);

  await mount(<FindingsHarness />, at());

  const empty = page.getByTestId(ids.empty);
  await expect(empty).toContainText('Nothing has arrived from Notes App yet');
  await expect(empty).toContainText('ask your coding agent to read findings_guide.');
  await expect(page.getByTestId(ids.header)).toHaveText('Findings');
  await expect(page.getByTestId(ids.installations)).toHaveCount(0);
  await expect(page.getByTestId(ids.names)).toHaveCount(0);
  await expect(page.getByTestId(ids.agents)).toHaveCount(0);
});

test('Findings_WhenNoNameWasUsed_ShouldSaySo', async ({ mount, page }) => {
  await stubFindingsShell(page);
  await stubFindings(page, { ...findingsSample, names: [], agents: null });

  await mount(<FindingsHarness />, at());

  await expect(page.getByTestId(ids.noUses)).toHaveText('No uses in the last 56 days.');
  await expect(page.getByTestId(ids.empty)).toHaveCount(0);
});

test('Findings_WhenNamesWereCut_ShouldSayHowMany', async ({ mount, page }) => {
  await stubFindingsShell(page);
  await stubFindings(page, edgeNames);

  await mount(<FindingsHarness />, at());

  await expect(page.getByTestId(ids.namesNote)).toHaveText('200 of 340 names');
  await expect(page.getByTestId(ids.header)).not.toContainText('active');
});

test('Findings_WhenThereAreNoToolCalls_ShouldLeaveOutTheAgents', async ({ mount, page }) => {
  await stubFindingsShell(page);
  await stubFindings(page);
  const first = await mount(<FindingsHarness />, at());
  await expect(page.getByTestId(ids.agents)).toBeVisible();

  await first.unmount();
  await stubFindings(page, { ...findingsSample, agents: null });
  await mount(<FindingsHarness />, at());

  await expect(page.getByTestId(ids.nameRow)).toHaveCount(8);
  await expect(page.getByTestId(ids.agents)).toHaveCount(0);
});

// Answers the page's read with an API error.
async function refuseFindings(page: Page, status: number, code: string) {
  await page.route(/\/api\/projects\/[^/]+\/findings(\?.*)?$/, (route) =>
    route.fulfill({ status, json: { error: 'Refused', code } }),
  );
}

test('Findings_WhenItCannotLoad_ShouldOfferToTryAgain', async ({ mount, page }) => {
  await stubFindingsShell(page);
  await refuseFindings(page, 500, 'internal_error');
  await mount(<FindingsHarness />, at());
  await expect(page.getByTestId(ids.error)).toContainText('Could not load Findings');
  await expect(page.getByTestId(ids.title)).toBeVisible();

  await stubFindings(page);
  await page.getByTestId(ids.retry).click();

  await expect(page.getByTestId(ids.nameRow)).toHaveCount(8);
  await expect(page.getByTestId(ids.error)).toHaveCount(0);
});

test('Findings_WhenTurnedOff_ShouldSaySoWithoutARetry', async ({ mount, page }) => {
  await stubFindingsShell(page);
  await refuseFindings(page, 403, 'findings_disabled');

  await mount(<FindingsHarness />, at());

  const off = page.getByTestId(ids.off);
  await expect(off).toContainText('Findings is turned off for this project.');
  await expect(off.getByRole('link')).toHaveAttribute('href', '/p/SHIP/settings/general');
  await expect(page.getByTestId(ids.retry)).toHaveCount(0);
  await expect(page.getByTestId(ids.error)).toHaveCount(0);
  await expect(page.getByTestId(ids.title)).toHaveCount(0);
});

pageShots([
  {
    name: 'findings',
    route: FINDINGS_ROUTE,
    shell: true,
    arrange: async (page) => {
      await stubFindingsShell(page);
      await stubFindings(page);
    },
    ready: async (page) => {
      await expect(page.getByTestId(ids.agentRow)).toHaveCount(4);
      await expect(page.getByTestId(ids.menuItem)).toBeVisible();
    },
  },
  {
    name: 'findings-empty',
    route: FINDINGS_ROUTE,
    shell: true,
    arrange: async (page) => {
      await stubFindingsShell(page);
      await stubFindings(page, emptyFindings);
    },
    ready: async (page) => {
      await expect(page.getByTestId(ids.empty)).toBeVisible();
      await expect(page.getByTestId(ids.menuItem)).toBeVisible();
    },
  },
]);
