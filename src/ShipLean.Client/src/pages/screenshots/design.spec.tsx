import { expect } from '@playwright/experimental-ct-react';
import { designOnShell as designShell } from '../../features/design/ct/designShell';
import { designTestIds as ids } from '../../features/design/testIds';
import { settingsTestIds } from '../../features/settings/testIds';
import {
  mockupFeatures,
  mockupFrameBase,
  mockupPageHtml,
  mockupsList,
  mockupViewerFeature,
  shippedViewerFeature,
} from './fixtures/design';
import { designSystemNoManifest } from '../../features/design/ct/designSystemFixture';
import { okShotSystem, staleShotSystem, tokensShotSystem } from './fixtures/designSystem';
import { projectSettings } from './fixtures/workItemSettings';
import { stubShell, stubSprintsOff } from './shellStub';
import { pageShots, type Page } from './shoot';

// Design › Mock-ups and the Design switch in Settings (design/screens/design-mockups, design-mockup, design-settings).
// Regenerate with scripts/update-page-shots.sh src/pages/screenshots/design.spec.tsx.

const json = (body: unknown, status = 200) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

const stubList = async (page: Page) => {
  await stubShell(page, designShell);
  await page.route('**/api/projects/p1/design/mockups', (route) =>
    route.fulfill(json(mockupsList)),
  );
};

const stubViewer = async (page: Page) => {
  await stubShell(page, designShell);
  await page.route('**/api/projects/p1/design/mockups/SHIP-1132', (route) =>
    route.fulfill(json(mockupViewerFeature)),
  );
  await page.route('**/api/projects/p1/design/mockups/SHIP-1132/frame', (route) =>
    route.fulfill(json({ baseUrl: mockupFrameBase })),
  );
  await page.route(`**${mockupFrameBase}**`, (route) =>
    route.fulfill({ status: 200, contentType: 'text/html', body: mockupPageHtml }),
  );
};

const stubSystem = (system: unknown) => async (page: Page) => {
  await stubShell(page, designShell);
  await page.route('**/api/projects/p1/design/system', (route) => route.fulfill(json(system)));
};

// The same list and viewer once a shipped Feature's demo is delivered, with sprints off (mock-up feature-demo.html,
// section 5).
const demoLink = { durationLabel: '4:12' };

const stubListWithDemo = async (page: Page) => {
  await stubList(page);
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

const stubViewerWithDemo = async (page: Page) => {
  await stubViewer(page);
  await stubSprintsOff(page, { designEnabled: true });
  await page.route('**/api/projects/p1/design/mockups/SHIP-1132', (route) =>
    route.fulfill(json({ ...shippedViewerFeature, demo: demoLink })),
  );
};

pageShots([
  {
    name: 'design-mockups-demo',
    route: '/p/SHIP/design/mockups',
    shell: true,
    arrange: stubListWithDemo,
    ready: async (page) => {
      await expect(page.getByTestId(ids.listRow)).toHaveCount(mockupFeatures.length);
      await expect(page.getByTestId(ids.listRowFilm).first()).toBeVisible();
      await expect(page.getByTestId(ids.listRowDemo)).toBeVisible();
    },
  },
  {
    name: 'design-mockup-watch-demo',
    route: '/p/SHIP/design/mockups/SHIP-1132',
    shell: true,
    arrange: stubViewerWithDemo,
    ready: async (page) => {
      await expect(page.getByTestId(ids.mockupWatchDemo)).toBeVisible();
      await expect(
        page.getByTestId(ids.mockupFrame).contentFrame().getByTestId('mock-ready'),
      ).toBeVisible();
    },
  },
  {
    name: 'design',
    route: '/p/SHIP/design',
    shell: true,
    arrange: stubSystem(okShotSystem),
    ready: async (page) => {
      await expect(page.getByTestId(ids.overviewBody)).toBeVisible();
    },
  },
  {
    name: 'design-stale',
    route: '/p/SHIP/design',
    shell: true,
    arrange: stubSystem(staleShotSystem),
    ready: async (page) => {
      await expect(page.getByTestId(ids.staleNote)).toBeVisible();
    },
  },
  {
    name: 'design-none',
    route: '/p/SHIP/design',
    shell: true,
    arrange: stubSystem(designSystemNoManifest),
    ready: async (page) => {
      await expect(page.getByTestId(ids.stateCard)).toBeVisible();
    },
  },
  {
    name: 'design-tokens',
    route: '/p/SHIP/design/tokens',
    shell: true,
    arrange: stubSystem(tokensShotSystem),
    ready: async (page) => {
      await expect(page.getByTestId(ids.tokensBody)).toBeVisible();
    },
  },
  {
    name: 'design-mockups',
    route: '/p/SHIP/design/mockups',
    shell: true,
    arrange: stubList,
    ready: async (page) => {
      await expect(page.getByTestId(ids.listRow)).toHaveCount(mockupFeatures.length);
      await expect(page.getByTestId(ids.listRowFilm).first()).toBeVisible();
    },
  },
  {
    name: 'design-mockup',
    route: '/p/SHIP/design/mockups/SHIP-1132',
    shell: true,
    arrange: stubViewer,
    ready: async (page) => {
      await expect(page.getByTestId(ids.mockupTitle)).toBeVisible();
      await expect(
        page.getByTestId(ids.mockupFrame).contentFrame().getByTestId('mock-ready'),
      ).toBeVisible();
    },
  },
  {
    name: 'design-mockup-pictures',
    route: '/p/SHIP/design/mockups/SHIP-1132?view=pictures',
    shell: true,
    arrange: stubViewer,
    ready: async (page) => {
      await expect(page.getByTestId(ids.picture)).toHaveCount(mockupViewerFeature.screens.length);
    },
  },
  {
    name: 'design-off',
    route: '/p/SHIP/design/mockups',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await page.route('**/api/projects/p1/design/mockups**', (route) =>
        route.fulfill(
          json({ error: 'Design is turned off for this project.', code: 'design_disabled' }, 403),
        ),
      );
    },
    ready: async (page) => {
      await expect(page.getByTestId(ids.designOff)).toBeVisible();
    },
  },
  {
    name: 'design-settings',
    route: '/p/SHIP/settings/general',
    shell: true,
    arrange: async (page) => {
      await stubShell(page, designShell);
      await page.route('**/api/holidays/countries', (route) =>
        route.fulfill({ json: [{ code: 'AU', name: 'Australia' }] }),
      );
      await page.route('**/api/projects/p1/settings', (route) =>
        route.fulfill({
          json: {
            ...projectSettings,
            general: { ...projectSettings.general, designEnabled: true },
          },
        }),
      );
    },
    ready: async (page) => {
      await expect(page.getByTestId(settingsTestIds.designPanel)).toBeVisible();
      await expect(page.getByTestId(settingsTestIds.designEnabled)).toBeChecked();
      await page.getByTestId(settingsTestIds.designPanel).scrollIntoViewIfNeeded();
    },
  },
]);
