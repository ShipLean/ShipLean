import { expect, test } from '@playwright/experimental-ct-react';
import type { ProjectSettingsDto } from '@shiplean/core/api/projects';
import { WORK_ITEM_TYPE_IDS } from '@shiplean/core/api/refs';
import { designReviewTestIds as dr } from '../../designReview/testIds';
import { settingsTestIds as ids } from '../testIds';
import { SettingsDraftHarness } from './ct/SettingsDraftHarness';
import { PROJECT_ID } from './ct/projectDto';

const joel = {
  id: 'u-joel',
  name: 'Joel Dickson',
  initials: 'JD',
  avatarColour: '#5b6b8c',
  photoUrl: null,
};

const saved = (): ProjectSettingsDto => ({
  general: {
    key: 'SHIP',
    name: 'Storefront',
    description: 'Shop',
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
  },
  members: [{ user: joel, email: 'joel@shiplean.local', role: 'admin', status: 'active' }],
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

interface Routable {
  route(
    url: string,
    handler: (route: { fulfill(response: { json: unknown }): Promise<void> }) => Promise<void>,
  ): Promise<unknown>;
}

const stub = async (page: Routable) => {
  await page.route('**/api/holidays/countries', async (route) => {
    await route.fulfill({ json: [] });
  });
  await page.route(`**/api/projects/${PROJECT_ID}/settings`, async (route) => {
    await route.fulfill({ json: saved() });
  });
};

test('DesignPanel_WhenAdmin_ShouldToggleAndCountAsAnUnsavedChange', async ({ mount, page }) => {
  await stub(page);
  const view = await mount(<SettingsDraftHarness role="admin" />, {
    hooksConfig: { route: '/p/SHIP/settings/general' },
  });
  const design = view.getByTestId(ids.designEnabled);
  await expect(design).not.toBeChecked();
  await expect(view.getByTestId(ids.designPanel)).toContainText('Show the design system in SHIP');
  await expect(view.getByTestId(ids.designPanel)).toContainText(
    'Adds Design to the navigation after Boards: the tier and checks of the repository’s design system',
  );

  await design.check();
  await expect(view.getByTestId(ids.unsaved)).toContainText('1 unsaved change');

  await design.uncheck();
  await expect(view.getByTestId(ids.unsaved)).toHaveCount(0);
});

test('DesignPanel_WhenReadOnly_ShouldDisableTheCheckbox', async ({ mount, page }) => {
  await stub(page);
  const view = await mount(<SettingsDraftHarness role="member" />, {
    hooksConfig: { route: '/p/SHIP/settings/general' },
  });

  await expect(view.getByTestId(ids.designEnabled)).toBeDisabled();
});

test('DesignPanel_ShouldSitBeforeMeetings', async ({ mount, page }) => {
  await stub(page);
  const view = await mount(<SettingsDraftHarness role="admin" />, {
    hooksConfig: { route: '/p/SHIP/settings/general' },
  });
  const design = await view.getByTestId(ids.designPanel).boundingBox();
  const meetings = await view.getByTestId(ids.meetingsPanel).boundingBox();

  expect(design!.y).toBeLessThan(meetings!.y);
});

test('DesignPanel_WhenDesignOff_ShouldDisableTheReviewSwitch', async ({ mount, page }) => {
  await stub(page);
  await page.route(`**/api/projects/${PROJECT_ID}/settings`, async (route) => {
    const dto = saved();
    await route.fulfill({
      json: { ...dto, general: { ...dto.general, designReviewEnabled: true } },
    });
  });
  const view = await mount(<SettingsDraftHarness role="admin" />, {
    hooksConfig: { route: '/p/SHIP/settings/general' },
  });
  const review = view.getByTestId(dr.settingsSwitch);

  await expect(review).toBeChecked();
  await expect(review).toBeDisabled();
  await expect(view.getByTestId(dr.settingsSwitchNote)).toContainText('needs Design to be on');
  await view.getByTestId(ids.designEnabled).check();
  await expect(review).toBeEnabled();
  await expect(view.getByTestId(dr.settingsSwitchNote)).toHaveCount(0);
});

test('DesignPanel_WhenAnAgentIsConnected_ShouldNameIt', async ({ mount, page }) => {
  await stub(page);
  await page.route(`**/api/projects/${PROJECT_ID}/settings`, async (route) => {
    const dto = saved();
    const connection = { id: 'c1', name: 'agent-relay', archived: false };
    await route.fulfill({
      json: {
        ...dto,
        general: { ...dto.general, agentConnectionId: 'c1', agentConnections: [connection] },
      },
    });
  });
  const view = await mount(<SettingsDraftHarness role="admin" />, {
    hooksConfig: { route: '/p/SHIP/settings/general' },
  });

  await expect(view.getByTestId(dr.settingsAgentLine)).toHaveText('Agent: agent-relay, connected.');
});

test('DesignPanel_WhenNoAgentIsConnected_ShouldShowNoAgentLine', async ({ mount, page }) => {
  await stub(page);
  const view = await mount(<SettingsDraftHarness role="admin" />, {
    hooksConfig: { route: '/p/SHIP/settings/general' },
  });

  await expect(view.getByTestId(ids.designPanel)).toBeVisible();
  await expect(view.getByTestId(dr.settingsAgentLine)).toHaveCount(0);
});

test('DesignPanel_WhenReviewSwitchChanged_ShouldCountAsAnUnsavedChange', async ({
  mount,
  page,
}) => {
  await stub(page);
  const view = await mount(<SettingsDraftHarness role="admin" />, {
    hooksConfig: { route: '/p/SHIP/settings/general' },
  });
  await view.getByTestId(ids.designEnabled).check();
  await view.getByTestId(dr.settingsSwitch).check();

  await expect(view.getByTestId(ids.unsaved)).toContainText('2 unsaved changes');
});
