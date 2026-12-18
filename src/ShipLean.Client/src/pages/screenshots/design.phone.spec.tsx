import { expect } from '@playwright/experimental-ct-react';
import { designOnShell as designShell } from '../../features/design/ct/designShell';
import { designTestIds as ids } from '../../features/design/testIds';
import { touchTestIds } from '../../touch/testIds';
import { designSystemOk } from '../../features/design/ct/designSystemFixture';
import { tokensSystem } from '../../features/design/tokens/tokensFixture';
import { mockupFeatures, mockupsList } from './fixtures/design';
import { stubShell } from './shellStub';
import { phonePageShots } from './shootPhone';
import type { Page } from './shoot';

// Design › Mock-ups on a phone, and the menu drawer with Design on (design/mobile/images/design-mockups, design-nav).
// Regenerate with scripts/update-page-shots.sh src/pages/screenshots/design.phone.spec.tsx.

const arrange = async (page: Page) => {
  await stubShell(page, designShell);
  await page.route('**/api/projects/p1/design/mockups', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(mockupsList),
    }),
  );
};

const arrangeSystem = (system: unknown) => async (page: Page) => {
  await stubShell(page, designShell);
  await page.route('**/api/projects/p1/design/system', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(system),
    }),
  );
};

phonePageShots([
  {
    name: 'design',
    route: '/p/SHIP/design',
    shell: true,
    arrange: arrangeSystem(designSystemOk),
    ready: async (page) => {
      await expect(page.getByTestId(ids.overviewBody)).toBeVisible();
    },
  },
  {
    name: 'design-tokens',
    route: '/p/SHIP/design/tokens',
    shell: true,
    arrange: arrangeSystem(tokensSystem),
    ready: async (page) => {
      await expect(page.getByTestId(ids.tokensBody)).toBeVisible();
    },
  },
  {
    name: 'design-mockups',
    route: '/p/SHIP/design/mockups',
    shell: true,
    arrange,
    ready: async (page) => {
      await expect(page.getByTestId(ids.listRow)).toHaveCount(mockupFeatures.length);
    },
  },
  {
    name: 'design-nav',
    route: '/p/SHIP/design/mockups',
    shell: false,
    arrange,
    ready: async (page) => {
      await expect(page.getByTestId(ids.listRow)).toHaveCount(mockupFeatures.length);
    },
    act: async (page) => {
      await page.getByTestId(touchTestIds.topBarMenu).tap();
      await expect(page.getByTestId(touchTestIds.drawer).getByTestId(ids.menuItem)).toBeVisible();
    },
  },
]);
