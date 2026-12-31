import { expect } from '@playwright/experimental-ct-react';
import { settingsTestIds as ids } from '../../features/settings/testIds';
import { projectSettings } from './fixtures/workItemSettings';
import { stubShell } from './shellStub';
import { pageShots } from './shoot';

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
