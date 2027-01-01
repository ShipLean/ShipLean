import { expect } from '@playwright/experimental-ct-react';
import { WORK_ITEM_TYPE_IDS } from '@shiplean/core/api/refs';
import { findingsTestIds } from '../../features/findings/testIds';
import { settingsTestIds as ids } from '../../features/settings/testIds';
import { projectSettings } from './fixtures/workItemSettings';
import { stubShell, stubSprintsOff } from './shellStub';
import { pageShots, type Page } from './shoot';

// Project settings › General on a desktop, at the Agent panel. Regenerate with
// scripts/update-page-shots.sh src/pages/screenshots/projectSettings.spec.tsx.

pageShots([
  {
    name: 'project-settings-general-agent',
    route: '/p/SHIP/settings/general',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await page.route('**/api/holidays/countries', (route) =>
        route.fulfill({ json: [{ code: 'AU', name: 'Australia' }] }),
      );
      await page.route('**/api/projects/p1/settings', (route) =>
        route.fulfill({
          json: {
            ...projectSettings,
            general: { ...projectSettings.general, uiSourceFolders: ['web/src', 'mobile/src'] },
          },
        }),
      );
    },
    ready: async (page) => {
      await expect(page.getByTestId(ids.generalUiSourceFolders)).toHaveValue('web/src\nmobile/src');
      await page.getByTestId(ids.generalUiSourceFolders).scrollIntoViewIfNeeded();
    },
  },
]);

// Save checks every type's states before it asks the server, so the refused shot needs a whole set.
const savable = WORK_ITEM_TYPE_IDS.flatMap((type) =>
  (['proposed', 'completed'] as const).map((category, order) => ({
    id: `${type}-${category}`,
    type,
    name: category === 'proposed' ? 'New' : 'Done',
    category,
    order,
    itemCount: 0,
  })),
);

// Findings (SHIP-3283, mock-up findings-screens, "Turning it on"): the box ticked, and the name refused by the server.
pageShots([
  {
    name: 'project-settings-general-findings-refused',
    route: '/p/SHIP/settings/general',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await page.route('**/api/holidays/countries', (route) =>
        route.fulfill({ json: [{ code: 'AU', name: 'Australia' }] }),
      );
      await page.route('**/api/projects/p1/settings', (route) =>
        route.request().method() === 'PUT'
          ? route.fulfill({
              status: 400,
              json: {
                error: 'Another project already collects findings for this app name.',
                code: 'validation',
                field: 'findingsAppName',
              },
            })
          : route.fulfill({ json: { ...projectSettings, states: savable } }),
      );
    },
    ready: async (page) => {
      await page.getByTestId(findingsTestIds.settingsEnabled).check();
      await page.getByTestId(findingsTestIds.settingsAppName).fill('Notes App');
      await page.getByTestId(ids.save).click();
      await expect(page.getByTestId(findingsTestIds.settingsAppNameError)).toBeVisible();
      await page.getByTestId(findingsTestIds.settingsPanel).scrollIntoViewIfNeeded();
    },
  },
]);

// Sprints off (SHIP-810, mock-up sprintless-mode, 1): the "Plan SHIP in sprints" panel, on, stopped by a running sprint,
// and off.
async function arrangeSprints(page: Page, sprintsEnabled: boolean) {
  await stubShell(page);
  if (!sprintsEnabled) await stubSprintsOff(page);
  await page.route('**/api/holidays/countries', (route) =>
    route.fulfill({ json: [{ code: 'AU', name: 'Australia' }] }),
  );
  await page.route('**/api/projects/p1/settings/sprints-to-close', (route) =>
    route.fulfill({ json: [{ id: 'sprint-24', name: 'Sprint 24', status: 'current' }] }),
  );
  await page.route('**/api/projects/p1/settings', (route) =>
    route.fulfill({
      json: { ...projectSettings, general: { ...projectSettings.general, sprintsEnabled } },
    }),
  );
}

const toPanel = async (page: Page) => {
  await expect(page.getByTestId(ids.sprintsEnabled)).toBeVisible();
  await page.getByTestId(ids.sprintsSwitchPanel).scrollIntoViewIfNeeded();
};

pageShots([
  {
    name: 'project-settings-sprints-stop',
    route: '/p/SHIP/settings/general',
    shell: true,
    arrange: (page) => arrangeSprints(page, true),
    ready: toPanel,
    act: async (page) => {
      await page.getByTestId(ids.sprintsEnabled).uncheck();
      await expect(page.getByTestId(ids.sprintStop)).toBeVisible();
      await page.getByTestId(ids.sprintStop).scrollIntoViewIfNeeded();
    },
  },
  {
    name: 'project-settings-sprints-off',
    route: '/p/SHIP/settings/general',
    shell: true,
    arrange: (page) => arrangeSprints(page, false),
    ready: async (page) => {
      await toPanel(page);
      await expect(page.getByTestId(ids.tabSprints)).toHaveCount(0);
      await expect(page.getByTestId(ids.sprintsEnabled)).not.toBeChecked();
    },
  },
  {
    // Further down, what Working days and Public holidays say without sprints.
    name: 'project-settings-sprints-off-days',
    route: '/p/SHIP/settings/general',
    shell: true,
    arrange: (page) => arrangeSprints(page, false),
    ready: async (page) => {
      await expect(page.getByTestId(ids.holidaysPanel)).toContainText('Australia');
      await page.getByTestId(ids.holidaysPanel).scrollIntoViewIfNeeded();
    },
  },
]);
