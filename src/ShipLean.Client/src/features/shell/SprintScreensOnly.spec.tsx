import { expect, test } from '@playwright/experimental-ct-react';
import { shellHarnessIds as ids } from './ct/harnessIds';
import { SprintGuardHarness } from './ct/SprintGuardHarness';
import { shellProjects, stubShell } from './shellFixtures';

// Sprints turned off while a sprint screen is open (SHIP-810): unsaved edits are not dropped.

type Page = Parameters<typeof stubShell>[0];

// The project list with a setting the test can turn off.
async function stubSetting(page: Page) {
  await stubShell(page);
  let sprintsEnabled = true;
  await page.route('**/api/projects', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify([{ ...shellProjects[0], sprintsEnabled }]),
    }),
  );
  return () => {
    sprintsEnabled = false;
  };
}

const at = { hooksConfig: { route: '/p/SHIP/sprints?item=SHIP-5' } };
const taskBoards = '/p/SHIP/task-boards?item=SHIP-5';

const CASES = [
  ['Modal', true, ids.save],
  ['Modal', true, ids.discard],
  ['Modal', true, ids.removeForm],
  ['Page', false, ids.save],
  ['Page', false, ids.discard],
] as const;

for (const [scope, modal, cleanedBy] of CASES) {
  test(`SprintScreen_When${scope}FormIsDirty_ShouldStayUntilCleanBy_${cleanedBy}`, async ({
    mount,
    page,
  }) => {
    const turnOff = await stubSetting(page);
    await mount(<SprintGuardHarness modal={modal} />, at);
    await expect(page.getByTestId(ids.setting)).toHaveText('true');
    await page.getByTestId(ids.input).fill('typed');

    turnOff();
    await page.getByTestId(ids.reload).click();
    await expect(page.getByTestId(ids.setting)).toHaveText('false');
    await expect(page.getByTestId(ids.input)).toHaveValue('typed');
    await expect(page.getByTestId(ids.location)).toHaveCount(0);

    await page.getByTestId(cleanedBy).click();
    await expect(page.getByTestId(ids.location)).toHaveText(taskBoards);
    await expect(page.getByTestId(ids.page)).toHaveCount(0);
  });
}

test('SprintScreen_WhenFormsAreClean_ShouldRedirectAtOnce', async ({ mount, page }) => {
  const turnOff = await stubSetting(page);
  await mount(<SprintGuardHarness modal />, at);
  await expect(page.getByTestId(ids.input)).toBeVisible();

  turnOff();
  await page.getByTestId(ids.reload).click();
  await expect(page.getByTestId(ids.location)).toHaveText(taskBoards);
  await expect(page.getByTestId(ids.page)).toHaveCount(0);
});

test('SprintScreen_WhenNeverShownWithSprintsOn_ShouldRedirectDespiteADirtyForm', async ({
  mount,
  page,
}) => {
  const turnOff = await stubSetting(page);
  turnOff();
  let answer = () => {};
  const held = new Promise<void>((resolve) => (answer = resolve));
  await page.route('**/api/projects', async (route) => {
    await held;
    await route.fallback();
  });
  await mount(<SprintGuardHarness outsideForm />, at);
  await page.getByTestId(ids.input).fill('typed');

  answer();
  await expect(page.getByTestId(ids.location)).toHaveText(taskBoards);
  await expect(page.getByTestId(ids.page)).toHaveCount(0);
});
