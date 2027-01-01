import { expect, test } from '@playwright/experimental-ct-react';
import type { FeatureMockupsDto, MockupFrameDto } from '@shiplean/core/api/design';
import { AppRoutes } from '../../AppRoutes';
import { stubShell } from '../../pages/screenshots/shellStub';
import { designOnShell } from './ct/designShell';
import { designTestIds as ids } from './testIds';

const feature: FeatureMockupsDto = {
  id: 'f1',
  key: 'SHIP-104',
  title: 'Dashboard widgets',
  state: { id: 's1', name: 'New', category: 'proposed' },
  label: 'proposed',
  pages: [
    {
      id: 'a1',
      name: 'dash board.html',
      sizeBytes: 120,
      design: false,
      openComments: 0,
      screenMockup: true,
      version: null,
      toAnswer: 0,
    },
  ],
  screens: [],
  lastAddedLabel: '17 Dec',
  demo: null,
};
const frame: MockupFrameDto = { baseUrl: '/api/mockups/tok/' };

const json = (body: unknown, status = 200) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

test('MockupViewer_WhenFeatureHasAPage_ShouldFrameItSandboxed', async ({ mount, page }) => {
  await stubShell(page, designOnShell);
  await page.route('**/api/projects/p1/design/mockups/SHIP-104', (route) =>
    route.fulfill(json(feature)),
  );
  let frames = 0;
  await page.route('**/api/projects/p1/design/mockups/SHIP-104/frame', (route) => {
    frames += 1;
    return route.fulfill(json(frame));
  });
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/design/mockups/SHIP-104' },
  });

  await expect(page.getByTestId(ids.mockupHeader)).toContainText('SHIP-104');
  const iframe = page.getByTestId(ids.mockupFrame);
  await expect(iframe).toHaveAttribute('sandbox', 'allow-scripts');
  await expect(iframe).toHaveAttribute('src', '/api/mockups/tok/dash%20board.html');
  expect(frames).toBe(1);
});

test('DesignPages_WhenDesignDisabled_ShouldShowDesignOff', async ({ mount, page }) => {
  await stubShell(page);
  const off = json(
    { error: 'Design is turned off for this project.', code: 'design_disabled' },
    403,
  );
  await page.route('**/api/projects/p1/design/mockups**', (route) => route.fulfill(off));
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/design/mockups' },
  });
  await expect(page.getByTestId(ids.designOff)).toBeVisible();
});

test('DesignPages_WhenDesignDisabledOnAMockup_ShouldShowDesignOff', async ({ mount, page }) => {
  await stubShell(page);
  const off = json(
    { error: 'Design is turned off for this project.', code: 'design_disabled' },
    403,
  );
  await page.route('**/api/projects/p1/design/mockups**', (route) => route.fulfill(off));
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/design/mockups/SHIP-104' },
  });
  await expect(page.getByTestId(ids.designOff)).toBeVisible();
});
