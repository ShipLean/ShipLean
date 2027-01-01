import { expect, test } from '@playwright/experimental-ct-react';
import type { ProjectSettingsDto } from '@shiplean/core/api/projects';
import { WORK_ITEM_TYPE_IDS } from '@shiplean/core/api/refs';
import { settingsTestIds } from '../../settings/testIds';
import { SettingsDraftHarness } from '../../settings/draft/ct/SettingsDraftHarness';
import { PROJECT_ID } from '../../settings/draft/ct/projectDto';
import type { Page } from '../../../pages/screenshots/shoot';
import { findingsTestIds as ids } from '../testIds';

const TAKEN = 'Another project already collects findings for this app name.';

const saved = (general: Partial<ProjectSettingsDto['general']> = {}): ProjectSettingsDto => ({
  general: {
    key: 'SHIP',
    name: 'Notes App',
    description: '',
    workingDays: [1, 2, 3, 4, 5],
    agentConnectionId: null,
    repoUrl: null,
    repoBaseBranch: null,
    holidayCountry: null,
    agentConnections: [],
    bugSeverityWeights: { 1: 8, 2: 4, 3: 2, 4: 1 },
    uiSourceFolders: [],
    meetingsEnabled: false,
    sprintsEnabled: true,
    designEnabled: false,
    designReviewEnabled: false,
    ritualsEnabled: false,
    findingsEnabled: false,
    findingsAppName: null,
    ...general,
  },
  members: [],
  sprints: { velocityWindow: 3, velocityOverride: null, sprintNaming: 'number' },
  states: WORK_ITEM_TYPE_IDS.flatMap((type) => [
    { id: `${type}-new`, type, name: 'New', category: 'proposed' as const, order: 1, itemCount: 0 },
    {
      id: `${type}-done`,
      type,
      name: 'Done',
      category: 'completed' as const,
      order: 2,
      itemCount: 0,
    },
  ]),
});

const stub = async (page: Page, dto: ProjectSettingsDto = saved()) => {
  await page.route('**/api/holidays/countries', async (r) => {
    await r.fulfill({ json: [] });
  });
  await page.route(`**/api/projects/${PROJECT_ID}/settings`, async (r) => {
    await r.fulfill({ json: dto });
  });
};

const refuseTheName = async (page: Page) => {
  await stub(page);
  await page.route(`**/api/projects/${PROJECT_ID}/settings`, async (r) => {
    if (r.request().method() !== 'PUT') {
      await r.fulfill({ json: saved() });
      return;
    }
    await r.fulfill({
      status: 400,
      json: { error: TAKEN, code: 'validation', field: 'findingsAppName' },
    });
  });
};

const general = { hooksConfig: { route: '/p/SHIP/settings/general' } };

test('FindingsPanel_WhenTurnedOnWithoutAName_ShouldFillInTheProjectsName', async ({
  mount,
  page,
}) => {
  await stub(page);
  const view = await mount(<SettingsDraftHarness role="admin" />, general);
  const box = view.getByTestId(ids.settingsEnabled);
  const name = view.getByTestId(ids.settingsAppName);
  await expect(view.getByTestId(ids.settingsPanel)).toContainText('Collect findings for SHIP');
  await expect(box).not.toBeChecked();
  await expect(name).toHaveCount(0);

  await box.check();
  await expect(name).toHaveValue('Notes App');
  await expect(view.getByTestId(settingsTestIds.unsaved)).toContainText('2 unsaved changes');

  await box.uncheck();
  await expect(name).toHaveCount(0);
  await expect(view.getByTestId(settingsTestIds.unsaved)).toHaveCount(0);
});

test('FindingsPanel_WhenTurnedOnWithASavedName_ShouldKeepIt', async ({ mount, page }) => {
  await stub(page, saved({ findingsAppName: 'ExampleApp' }));
  const view = await mount(<SettingsDraftHarness role="admin" />, general);

  await view.getByTestId(ids.settingsEnabled).check();

  await expect(view.getByTestId(ids.settingsAppName)).toHaveValue('ExampleApp');
});

test('FindingsPanel_WhenTheNameIsTaken_ShouldShowTheRefusalUnderTheField', async ({
  mount,
  page,
}) => {
  await refuseTheName(page);
  const view = await mount(<SettingsDraftHarness role="admin" />, general);
  await view.getByTestId(ids.settingsEnabled).check();
  const name = view.getByTestId(ids.settingsAppName);
  const error = view.getByTestId(ids.settingsAppNameError);
  await expect(error).toHaveCount(0);

  await view.getByTestId(settingsTestIds.save).click();

  await expect(error).toHaveText(TAKEN);
  await expect(name).toBeFocused();
  const field = await name.boundingBox();
  const refusal = await error.boundingBox();
  expect(refusal!.y).toBeGreaterThanOrEqual(field!.y + field!.height);
  await expect(view.getByTestId(settingsTestIds.saveError)).toHaveCount(0);
});

test('FindingsPanel_WhenTheBoxOrTheNameChangesAfterARefusal_ShouldDropIt', async ({
  mount,
  page,
}) => {
  await refuseTheName(page);
  const view = await mount(<SettingsDraftHarness role="admin" />, general);
  const box = view.getByTestId(ids.settingsEnabled);
  const error = view.getByTestId(ids.settingsAppNameError);
  const save = view.getByTestId(settingsTestIds.save);
  // A change of its own, so Save and Discard still have something to do once the box is unticked.
  await view.getByTestId(settingsTestIds.generalDescription).fill('Notes');
  await box.check();
  await save.click();
  await expect(save).toHaveText('Fix 1 error');

  await box.uncheck();
  await expect(save).toHaveText('Save');
  await expect(save).toBeEnabled();
  await expect(view.getByTestId(settingsTestIds.discard)).toBeEnabled();

  await box.check();
  await expect(view.getByTestId(ids.settingsAppName)).toHaveValue('Notes App');
  await expect(error).toHaveCount(0);

  await save.click();
  await expect(error).toHaveText(TAKEN);
  await view.getByTestId(ids.settingsAppName).fill('ExampleApp');
  await expect(error).toHaveCount(0);
  await expect(save).toHaveText('Save');
});

test('FindingsPanel_WhenNotAnAdmin_ShouldBeReadOnly', async ({ mount, page }) => {
  await stub(page, saved({ findingsEnabled: true, findingsAppName: 'Notes App' }));
  const view = await mount(<SettingsDraftHarness role="member" />, general);

  await expect(view.getByTestId(ids.settingsEnabled)).toBeChecked();
  await expect(view.getByTestId(ids.settingsEnabled)).toBeDisabled();
  await expect(view.getByTestId(ids.settingsAppName)).toHaveValue('Notes App');
  await expect(view.getByTestId(ids.settingsAppName)).toBeDisabled();
});

test.describe('on a phone', () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });

  test('FindingsPanel_OnAPhone_ShouldKeepTouchTargets', async ({ mount, page }) => {
    await stub(page, saved({ findingsEnabled: true, findingsAppName: 'N'.repeat(60) }));
    const view = await mount(<SettingsDraftHarness role="admin" />, general);

    const box = await view.getByTestId(ids.settingsEnabled).boundingBox();
    const name = await view.getByTestId(ids.settingsAppName).boundingBox();

    expect(box!.width).toBeGreaterThanOrEqual(32); // --touch-target (docs/mobile.md);
    expect(box!.height).toBeGreaterThanOrEqual(32); // --touch-target (docs/mobile.md);
    expect(name!.height).toBeGreaterThanOrEqual(32); // --touch-target (docs/mobile.md);
    expect(name!.x + name!.width).toBeLessThanOrEqual(390);
    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    );
    expect(overflow).toBe(0);
  });
});
