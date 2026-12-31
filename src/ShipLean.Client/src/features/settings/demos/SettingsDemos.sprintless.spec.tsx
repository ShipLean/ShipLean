import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import { componentTestIds } from '../../../components/testIds';
import { demosTestIds as ids } from '../../demos/testIds';
import {
  demoSettings,
  demoSettingsRoute,
  stubDemoSettingsPage,
  summary,
} from './ct/sprintlessSettings';

const NOTE =
  'A finished Feature shows Create demo, and someone presses it. To make them on a schedule, use a ritual.';
const blocked = {
  ready: false,
  block: 'noConnection' as const,
  message: "This project has no agent connection. Choose one in the project's General settings.",
};

test('DemoSettings_WhenSprintsOff_ShouldPointToRituals', async ({ mount, page }) => {
  await stubDemoSettingsPage(page, { sprintsEnabled: false });
  await mount(<AppRoutes />, demoSettingsRoute);

  const note = page.getByTestId(ids.demoSettingsSprintless);
  await expect(note).toHaveText(NOTE);
  await expect(note.getByRole('link', { name: 'ritual' })).toHaveAttribute(
    'href',
    '/p/SHIP/rituals',
  );
  await expect(page.getByTestId(ids.demoSettingsAutomatic)).toHaveCount(0);
  await expect(page.getByTestId(ids.demoSettingsPanel)).not.toContainText('sprint');
  await expect(page.getByTestId(ids.demoSettingsEnvironment)).toBeVisible();
  await expect(page.getByTestId(ids.demoBrandPanel)).toBeVisible();
  await expect(page.getByTestId(ids.demoAssetsPanel)).toBeVisible();
  await expect(page.getByTestId(ids.youtubePanel)).toBeVisible();
});

for (const automatic of [true, false]) {
  test(`DemoSettings_WhenSprintsOffAndSaved_ShouldKeepTheAutomaticSetting_${automatic}`, async ({
    mount,
    page,
  }) => {
    const puts = await stubDemoSettingsPage(page, {
      sprintsEnabled: false,
      settings: { ...demoSettings, automatic },
    });
    await mount(<AppRoutes />, demoSettingsRoute);

    await expect(page.getByTestId(ids.demoSettingsSprintless)).toBeVisible();
    await page.getByTestId(ids.demoSettingsEnvironment).fill('make dev');
    await page.getByTestId(ids.demoSettingsSave).click();

    await expect.poll(() => puts).toEqual([{ automatic, environment: 'make dev' }]);
  });
}

test('DemoSettings_WhenSprintsAreSwitchedOffWhileOpen_ShouldKeepTheAutomaticSetting', async ({
  mount,
  page,
}) => {
  const puts = await stubDemoSettingsPage(page, { sprintsEnabled: true });
  let sprintsEnabled = true;
  await page.route('**/api/projects', (route) =>
    route.fulfill({ json: [summary(sprintsEnabled)] }),
  );
  await mount(<AppRoutes />, demoSettingsRoute);

  await page.getByTestId(ids.demoSettingsAutomatic).check();
  sprintsEnabled = false;
  // Coming back to the window reads the project list again.
  await page.evaluate(() => window.dispatchEvent(new Event('visibilitychange')));
  await expect(page.getByTestId(ids.demoSettingsSprintless)).toBeVisible();
  await page.getByTestId(ids.demoSettingsSave).click();

  await expect.poll(() => puts.map((put) => put.automatic)).toEqual([false]);
});

test('DemoSettings_WhenTheListStillLoadsAndSaysOff_ShouldNotSaveTheTickedBox', async ({
  mount,
  page,
}) => {
  const puts = await stubDemoSettingsPage(page, { sprintsEnabled: false });
  let answer = () => {};
  const held = new Promise<void>((resolve) => (answer = resolve));
  await page.route('**/api/projects', async (route) => {
    await held;
    await route.fulfill({ json: [summary(false)] });
  });
  await mount(<AppRoutes />, demoSettingsRoute);

  const save = page.getByTestId(ids.demoSettingsSave);
  await expect(save).toBeEnabled();
  await page.getByTestId(ids.demoSettingsAutomatic).check();
  await expect(save).toBeDisabled();
  answer();
  await expect(page.getByTestId(ids.demoSettingsSprintless)).toBeVisible();
  await save.click();

  await expect.poll(() => puts.map((put) => put.automatic)).toEqual([false]);
});

test('DemoSettings_WhenRememberedOffButTheListSaysOn_ShouldSaveTheTickedBox', async ({
  mount,
  page,
}) => {
  const puts = await stubDemoSettingsPage(page, { sprintsEnabled: true });
  await page.evaluate(() => localStorage.setItem('shiplean.sprints.SHIP', 'off'));
  await mount(<AppRoutes />, demoSettingsRoute);

  await page.getByTestId(ids.demoSettingsAutomatic).check();
  await page.getByTestId(ids.demoSettingsSave).click();

  await expect.poll(() => puts.map((put) => put.automatic)).toEqual([true]);
});

// With sprints off the server skips the agent check, so the refusal left is about the environment text.
test('DemoSettings_WhenSaveIsRefused_ShouldSayWhy', async ({ mount, page }) => {
  const refusal = 'The environment text can be at most 4000 characters.';
  const puts = await stubDemoSettingsPage(page, {
    sprintsEnabled: false,
    settings: { ...demoSettings, automatic: true, agentCheck: blocked },
    refusal,
  });
  await mount(<AppRoutes />, demoSettingsRoute);

  const why = page.getByTestId(ids.demoSettingsAutomaticBlocked);
  await expect(why).toHaveText(
    `Create demo can't start an agent yet. ${blocked.message} Open General settings`,
  );
  await expect(why.getByRole('link')).toHaveAttribute('href', '/p/SHIP/settings/general');
  await page.getByTestId(ids.demoSettingsSave).click();

  await expect(page.getByTestId(componentTestIds.toast)).toContainText(refusal);
  expect(puts.map((put) => put.automatic)).toEqual([true]);
});

test('DemoSettings_WhenSprintsOnAndAgentNotReady_ShouldSayOnlyTheReason', async ({
  mount,
  page,
}) => {
  await stubDemoSettingsPage(page, {
    sprintsEnabled: true,
    settings: { ...demoSettings, agentCheck: blocked },
  });
  await mount(<AppRoutes />, demoSettingsRoute);

  await expect(page.getByTestId(ids.demoSettingsAutomaticBlocked)).toHaveText(
    `${blocked.message} Open General settings`,
  );
});

test('DemoSettings_WhenSprintsOn_ShouldBeUnchanged', async ({ mount, page }) => {
  const puts = await stubDemoSettingsPage(page, { sprintsEnabled: true });
  await mount(<AppRoutes />, demoSettingsRoute);

  const panel = page.getByTestId(ids.demoSettingsPanel);
  await expect(panel).toContainText('Make the demo when a sprint closes');
  await expect(panel).toContainText(
    'Off, a closed sprint shows Create demo and someone presses it. On, the agent starts as the ' +
      'sprint closes. The demo runs as a BAU item (Business As Usual: background work that is ' +
      'never on a sprint).',
  );
  await expect(page.getByTestId(ids.demoSettingsSprintless)).toHaveCount(0);
  await page.getByTestId(ids.demoSettingsAutomatic).check();
  await page.getByTestId(ids.demoSettingsSave).click();

  await expect
    .poll(() => puts)
    .toEqual([{ automatic: true, environment: demoSettings.environment }]);
});

for (const theme of ['light', 'dark'] as const) {
  test(`DemoSettings_WhenSprintsOff_ShouldMatchItsScreenshot_${theme}`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubDemoSettingsPage(page, { sprintsEnabled: false });
    await mount(<AppRoutes />, demoSettingsRoute);

    await expect(page.getByTestId(ids.demoSettingsSprintless)).toBeVisible();
    await expect(page.getByTestId(ids.demoSettingsPanel)).toHaveScreenshot(
      `settings-demos-sprintless.${theme}.png`,
      { animations: 'disabled' },
    );
  });
}

for (const theme of ['light', 'dark'] as const) {
  test(`DemoSettings_WhenSprintsOffAndAgentNotReady_ShouldMatchItsScreenshot_${theme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubDemoSettingsPage(page, {
      sprintsEnabled: false,
      settings: { ...demoSettings, agentCheck: blocked },
    });
    await mount(<AppRoutes />, demoSettingsRoute);

    await expect(page.getByTestId(ids.demoSettingsSprintless)).toBeVisible();
    await expect(page.getByTestId(ids.demoSettingsAutomaticBlocked)).toBeVisible();
    await expect(page.getByTestId(ids.demoSettingsPanel)).toHaveScreenshot(
      `settings-demos-sprintless-blocked.${theme}.png`,
      { animations: 'disabled' },
    );
  });
}
