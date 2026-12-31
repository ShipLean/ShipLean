import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { AppRoutes } from '../../AppRoutes';
import { stubShell } from '../../pages/screenshots/shellStub';
import { RetroActionDialogProvider } from '../retroShared/actionDialog/RetroActionDialogProvider';
import { retroSharedTestIds as shared } from '../retroShared/testIds';
import { shellProjects, stubSprintsOff } from '../shell/shellFixtures';
import { shellTestIds as shell } from '../shell/testIds';
import { ActionWhy } from './actionItem/ActionWhy';
import { InsightsAddressHarness } from './ct/InsightsAddressHarness';
import { SearchAddressHarness } from './ct/SearchAddressHarness';
import { retroActionDetail, retroSearch, stubRetros } from './ct/retroFixtures';
import { insightsProject } from './insights/ct/insightsProject';
import { retrosTestIds as ids } from './testIds';

// The Retrospectives section with the project's sprints setting off (SHIP-810), and the sprints-on side of each.

const open = (route: string) => ({ hooksConfig: { fullWindow: true, route } });
const sprint = retroSearch.selected!.sprint!;
const insights = '/p/SHIP/retros/insights';

const json = (body: unknown) => ({
  status: 200,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

const answerSearch = (page: Page, body: unknown) =>
  page.route(
    (url) => /^\/api\/projects\/[^/]+\/retros$/.test(url.pathname),
    (route) => route.fulfill(json(body)),
  );

/** The browser remembers sprints off, and the project list, held until `release`, says they are on. */
async function rememberOffThenSayOn(page: Page) {
  await page.evaluate(() => localStorage.setItem('shiplean.sprints.SHIP', 'off'));
  let release: () => void = () => undefined;
  const held = new Promise<void>((resolve) => {
    release = resolve;
  });
  const project = { ...shellProjects[0], key: 'SHIP', sprintsEnabled: true };
  await page.route('**/api/projects', async (route) => {
    await held;
    await route.fulfill(json([project]));
  });
  return release;
}

const rangeValues = (page: Page) =>
  page
    .getByTestId(ids.retroInsightsRange)
    .locator('option')
    .evaluateAll((options) => options.map((option) => (option as HTMLOptionElement).value));

test('RangeSelect_WhenSprintsOff_ShouldOfferOnlyWeeks', async ({ mount, page }) => {
  await stubShell(page);
  const stub = await stubRetros(page);
  await stubSprintsOff(page);
  await mount(<InsightsAddressHarness project={insightsProject} />, {
    hooksConfig: { route: `${insights}?range=3` },
  });

  const range = page.getByTestId(ids.retroInsightsRange);
  await expect(range).toHaveValue('w6');
  expect(await rangeValues(page)).toEqual(['w6', 'w12']);
  await expect.poll(() => stub.reads('/retros/insights').at(-1)?.query).toBe('range=w6');
  await expect(page.getByTestId('test-address')).toHaveText('?range=3');

  await page.getByTestId(ids.retroTipStatusHead).getByText('Status').hover();
  const tip = page.getByRole('tooltip');
  await expect(tip).toContainText('Worked out from every week');
  await expect(tip).not.toContainText(/sprint/i);

  await range.selectOption('w12');
  await expect(page.getByTestId('test-address')).toHaveText('?range=w12');
});

test('RangeSelect_WhenSprintsOn_ShouldOfferSprintsAndWeeks', async ({ mount, page }) => {
  await stubShell(page);
  await stubRetros(page);
  await mount(<InsightsAddressHarness project={insightsProject} />, {
    hooksConfig: { route: `${insights}?range=3` },
  });

  await expect(page.getByTestId(ids.retroInsightsRange)).toHaveValue('3');
  expect(await rangeValues(page)).toEqual(['6', '3', 'all', 'w6', 'w12']);
});

test('RangeSelect_WhenRememberedOffButTheListSaysOn_ShouldShowTheAddressRange', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  const stub = await stubRetros(page);
  const release = await rememberOffThenSayOn(page);
  await mount(<AppRoutes />, open(`${insights}?range=3`));
  await expect
    .poll(() => stub.reads('/retros/insights').map((call) => call.query))
    .toEqual(['range=w6']);

  release();
  await expect(page.getByTestId(ids.retroInsightsRange)).toHaveValue('3');
  await expect.poll(() => stub.reads('/retros/insights').at(-1)?.query).toBe('range=3');
});

test('RetroSearch_WhenSprintsOff_ShouldHaveNoSprintFilter', async ({ mount, page }) => {
  await stubShell(page);
  const stub = await stubRetros(page);
  await stubSprintsOff(page);
  await mount(<AppRoutes />, open(`/p/SHIP/retros?sprint=${sprint.id}&noSprint=true`));

  await expect(page.getByTestId(ids.retrosFilterCategory)).toBeVisible();
  await expect(page.getByTestId(ids.retrosFilterSprint)).toHaveCount(0);
  await expect(page.getByTestId(ids.retrosFilterNosprint)).toHaveCount(0);
  await expect.poll(() => stub.reads('/retros').at(-1)?.query).toBe('');
  // The sprint a retro was written in stays, without a way to its page.
  await expect(page.getByTestId(ids.retroSprintName)).toHaveText(sprint.name);
  await expect(page.getByTestId(ids.retrosSelected).locator('a[href*="/sprints/"]')).toHaveCount(0);
  await expect(page.getByTestId(ids.retrosRows).locator('th')).toHaveCount(6);
});

test('RetroSearch_WhenSprintsOn_ShouldKeepTheSprintFiltersAndLink', async ({ mount, page }) => {
  await stubShell(page);
  const stub = await stubRetros(page);
  await mount(<AppRoutes />, open(`/p/SHIP/retros?sprint=${sprint.id}`));

  await expect(page.getByTestId(ids.retrosFilterSprint)).toHaveValue(sprint.id);
  await expect(page.getByTestId(ids.retrosFilterNosprint)).toBeVisible();
  await expect.poll(() => stub.reads('/retros').at(-1)?.query).toBe(`sprint=${sprint.id}`);
  await expect(page.getByTestId(ids.retrosSelected).locator('a[href*="/sprints/"]')).toHaveCount(1);
  await expect(page.getByTestId(ids.retroSprintName)).toHaveCount(0);
});

test('RetroSearch_WhenRememberedOffButTheListSaysOn_ShouldAskForTheSprint', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  const stub = await stubRetros(page);
  const release = await rememberOffThenSayOn(page);
  await mount(<AppRoutes />, open(`/p/SHIP/retros?sprint=${sprint.id}`));
  await expect.poll(() => stub.reads('/retros').map((call) => call.query)).toEqual(['']);

  release();
  await expect(page.getByTestId(ids.retrosFilterSprint)).toHaveValue(sprint.id);
  await expect.poll(() => stub.reads('/retros').at(-1)?.query).toBe(`sprint=${sprint.id}`);
});

test('RetroSearch_WhenSprintsOffAndThereNeverWasASprint_ShouldHaveNoSprintColumn', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await stubRetros(page);
  await stubSprintsOff(page);
  await answerSearch(page, {
    ...retroSearch,
    sprints: [],
    rows: retroSearch.rows.map((row) => ({ ...row, sprint: null })),
    selected: { ...retroSearch.selected, sprint: null },
  });
  await mount(<AppRoutes />, open('/p/SHIP/retros'));

  await expect(page.getByTestId(ids.retrosRow).first()).toBeVisible();
  await expect(page.getByTestId(ids.retrosRows).locator('th')).toHaveCount(5);
  await expect(page.getByTestId(ids.retrosRow).first().locator('td')).toHaveCount(5);
});

test('RetroSearch_WhenSprintsOffAndTheOnlySprintIsPlanned_ShouldHaveNoSprintColumn', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await stubRetros(page);
  await stubSprintsOff(page);
  await answerSearch(page, {
    ...retroSearch,
    sprints: [{ ...sprint, status: 'planned' }],
    rows: retroSearch.rows.map((row) => ({ ...row, sprint: null })),
    selected: { ...retroSearch.selected, sprint: null },
  });
  await mount(<AppRoutes />, open('/p/SHIP/retros'));

  await expect(page.getByTestId(ids.retrosRow).first()).toBeVisible();
  await expect(page.getByTestId(ids.retrosRows).locator('th')).toHaveCount(5);
  await expect(page.getByTestId(ids.retrosRow).first().locator('td')).toHaveCount(5);
});

test('RetroSearch_WhenSprintsOffAndAnotherFilterChanges_ShouldKeepTheSprintInTheAddress', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  const stub = await stubRetros(page);
  await stubSprintsOff(page);
  await mount(<SearchAddressHarness project={insightsProject} />, {
    hooksConfig: { route: `/p/SHIP/retros?sprint=${sprint.id}&noSprint=true` },
  });
  await expect(page.getByTestId(ids.retrosFilterSprint)).toHaveCount(0);

  await page.getByTestId(ids.retrosFilterCategory).selectOption('improve');

  await expect(page.getByTestId('test-address')).toHaveText(
    `?sprint=${sprint.id}&category=improve&noSprint=true`,
  );
  await expect.poll(() => stub.reads('/retros').at(-1)?.query).toBe('category=improve');
});

for (const sprintsOn of [true, false]) {
  const range = sprintsOn ? '6' : 'w6';
  const side = sprintsOn ? 'On' : 'Off';
  test(`RecurringCount_WhenSprints${side}_ShouldShareTheReadOfInsights`, async ({
    mount,
    page,
  }) => {
    await stubShell(page);
    const stub = await stubRetros(page);
    if (!sprintsOn) await stubSprintsOff(page);
    await mount(<AppRoutes />, open(insights));

    await expect(page.getByTestId(shell.navRetrosInsightsCount)).toBeVisible();
    await expect(page.getByTestId(ids.retroInsightsRange)).toHaveValue(range);
    const asked = stub.reads('/retros/insights').map((call) => call.query);
    expect([...new Set(asked)]).toEqual([`range=${range}`]);
  });
}

for (const sprintsOn of [false, true]) {
  const side = sprintsOn ? 'On' : 'Off';
  test(`SprintRetroCard_WhenSprints${side}_ShouldAddAPointToThatSprint`, async ({
    mount,
    page,
  }) => {
    await stubShell(page);
    const stub = await stubRetros(page);
    if (!sprintsOn) await stubSprintsOff(page);
    await answerSearch(page, {
      ...retroSearch,
      selected: { ...retroSearch.selected, workItem: null },
    });
    await mount(<AppRoutes />, open('/p/SHIP/retros'));
    const card = page.getByTestId(ids.retrosSelected);
    await card.getByTestId(shared.retroBoardAdd).first().click();

    // The box is drawn, so the About choice has had its chance to be.
    await expect(page.getByTestId(shared.retroBoardAddText)).toBeVisible();
    await expect(page.getByTestId(shared.retroBoardAddAbout)).toHaveCount(sprintsOn ? 1 : 0);
    await page.getByTestId(shared.retroBoardAddText).fill('Still worth writing down');
    await page.getByTestId(shared.retroBoardAddSave).click();
    await expect
      .poll(() => stub.writes().at(-1)?.body)
      .toMatchObject({
        sprintId: sprint.id,
        workItemId: null,
      });
  });
}

for (const sprintsOn of [false, true]) {
  const side = sprintsOn ? 'On_ShouldLinkTheSprintRetro' : 'Off_ShouldNameTheSprintWithoutALink';
  test(`QuotedPoint_WhenSprints${side}`, async ({ mount, page }) => {
    await stubRetros(page);
    if (!sprintsOn) await stubSprintsOff(page);
    await page.route(/\/api\/retros\/actions\/[^/]+$/, (route) =>
      route.fulfill(
        json({
          ...retroActionDetail,
          points: [{ ...retroActionDetail.points[0], workItem: null }],
        }),
      ),
    );
    await mount(
      <RetroActionDialogProvider projectId="p1">
        <ActionWhy projectId="p1" projectKey="SHIP" workItemId="w189" itemType="action" />
      </RetroActionDialogProvider>,
      { hooksConfig: { route: '/p/SHIP/items/SHIP-189' } },
    );

    const quoted = page.getByTestId(ids.retroActionWhyPoint);
    await expect(quoted).toContainText(sprint.name);
    await expect(quoted.getByTestId(ids.retroActionWhyLink)).toHaveCount(sprintsOn ? 1 : 0);
    await expect(quoted.getByTestId(ids.retroSprintName)).toHaveCount(sprintsOn ? 0 : 1);
  });
}
