import type { Page } from 'playwright';
import type {
  DesignMockupFeatureDto,
  DesignMockupsDto,
  FeatureMockupsDto,
  MockupFrameDto,
} from '@shiplean/core/api/design';
import list from '../../../../../ShipLean.TestSupport/DtoFixtures/design/design-mockups.json' with { type: 'json' };
import viewer from '../../../../../ShipLean.TestSupport/DtoFixtures/design/feature-mockups.json' with { type: 'json' };
import { stubShell } from '../../../pages/screenshots/shellStub';
import { designOnShell } from './designShell';

// Design › Mock-ups and one open mock-up, over the contract's fixtures: a Feature with a demo and one without.
const png = `data:image/svg+xml,${encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="120" height="84"><rect width="120" height="84" fill="#cdd9ea"/></svg>')}`;

const withPictures = (feature: DesignMockupFeatureDto): DesignMockupFeatureDto => ({
  ...feature,
  screens: feature.screens.map((screen) => ({
    ...screen,
    light: { ...screen.light, url: png },
    dark: screen.dark ? { ...screen.dark, url: png } : null,
  })),
});

const listDto = list as DesignMockupsDto;
// The fixture's finished Feature has no pictures; the row is shot with the first row's, as the mock-up draws it.
const pictures = listDto.features[0]!.screens;

export const mockupsRoute = {
  hooksConfig: { fullWindow: true, route: '/p/SHIP/design/mockups' },
};

export async function stubDemoList(page: Page) {
  await stubShell(page, designOnShell);
  await page.route('**/api/projects/p1/design/mockups', (route) =>
    route.fulfill({
      json: {
        ...listDto,
        features: listDto.features.map((feature) =>
          withPictures({ ...feature, screens: pictures, screenCount: pictures.length }),
        ),
      },
    }),
  );
}

const replies = viewer as unknown as Record<'populated' | 'shipped', FeatureMockupsDto>;

/** An open mock-up: the fixture's Feature with pages, with the demo the fixture's finished one has. */
export const viewerWithDemo: FeatureMockupsDto = {
  ...replies.populated,
  demo: replies.shipped.demo,
};

export const viewerRoute = {
  hooksConfig: {
    fullWindow: true,
    route: `/p/SHIP/design/mockups/${viewerWithDemo.key}`,
  },
};

export async function stubDemoViewer(page: Page) {
  await stubShell(page, designOnShell);
  const base = `**/api/projects/p1/design/mockups/${viewerWithDemo.key}`;
  await page.route(base, (route) => route.fulfill({ json: viewerWithDemo }));
  const frame: MockupFrameDto = { baseUrl: '/api/mockups/tok/' };
  await page.route(`${base}/frame`, (route) => route.fulfill({ json: frame }));
}
