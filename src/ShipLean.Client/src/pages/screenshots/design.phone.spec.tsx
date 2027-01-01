import { expect } from '@playwright/experimental-ct-react';
import { designOnShell as designShell } from '../../features/design/ct/designShell';
import { designTestIds as ids } from '../../features/design/testIds';
import { touchTestIds } from '../../touch/testIds';
import { okShotSystem, tokensShotSystem } from './fixtures/designSystem';
import {
  mockupFeatures,
  mockupFrameBase,
  mockupPageHtml,
  mockupsList,
  shippedViewerFeature,
} from './fixtures/design';
import { stubShell, stubSprintsOff } from './shellStub';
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

// The same list and an open mock-up once a shipped Feature's demo is delivered, with sprints off (mock-up
// feature-demo.html, sections 5, 7).
const demoLink = { durationLabel: '4:12' };

const json = (body: unknown) => ({
  status: 200,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

const arrangeListWithDemo = async (page: Page) => {
  await arrange(page);
  await stubSprintsOff(page, { designEnabled: true });
  await page.route('**/api/projects/p1/design/mockups', (route) =>
    route.fulfill(
      json({
        ...mockupsList,
        features: mockupsList.features.map((feature) =>
          feature.key === 'SHIP-562' ? { ...feature, demo: demoLink } : feature,
        ),
      }),
    ),
  );
};

const arrangeViewerWithDemo = async (page: Page) => {
  await stubShell(page, designShell);
  await stubSprintsOff(page, { designEnabled: true });
  await page.route('**/api/projects/p1/design/mockups/SHIP-1132', (route) =>
    route.fulfill(json({ ...shippedViewerFeature, demo: demoLink })),
  );
  await page.route('**/api/projects/p1/design/mockups/SHIP-1132/frame', (route) =>
    route.fulfill(json({ baseUrl: mockupFrameBase })),
  );
  await page.route(`**${mockupFrameBase}**`, (route) =>
    route.fulfill({ status: 200, contentType: 'text/html', body: mockupPageHtml }),
  );
};

phonePageShots([
  {
    name: 'design-mockups-demo',
    route: '/p/SHIP/design/mockups?label=shipped',
    shell: true,
    arrange: arrangeListWithDemo,
    ready: async (page) => {
      await expect(page.getByTestId(ids.listRow)).toHaveCount(
        mockupFeatures.filter((feature) => feature.label === 'shipped').length,
      );
      await expect(page.getByTestId(ids.listRowDemo)).toBeVisible();
    },
  },
  {
    name: 'design-mockup-watch-demo',
    route: '/p/SHIP/design/mockups/SHIP-1132',
    shell: true,
    arrange: arrangeViewerWithDemo,
    ready: async (page) => {
      await expect(page.getByTestId(ids.mockupWatchDemo)).toBeVisible();
      await expect(
        page.getByTestId(ids.mockupFrame).contentFrame().getByTestId('mock-ready'),
      ).toBeVisible();
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
    },
  },
  {
    name: 'design',
    route: '/p/SHIP/design',
    shell: true,
    arrange: arrangeSystem(okShotSystem),
    ready: async (page) => {
      await expect(page.getByTestId(ids.overviewBody)).toBeVisible();
    },
  },
  {
    name: 'design-tokens',
    route: '/p/SHIP/design/tokens',
    shell: true,
    arrange: arrangeSystem(tokensShotSystem),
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
