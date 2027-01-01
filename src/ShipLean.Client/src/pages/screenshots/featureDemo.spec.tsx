import { expect } from '@playwright/experimental-ct-react';
import type { FeatureDemoDto } from '@shiplean/core/api/featureDemos';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { demosTestIds as demo } from '../../features/demos/testIds';
import { featureTestIds } from '../../features/feature/testIds';
import { DEMO_READS, featureDemos } from '../../features/featureDemo/ct/featureDemos';
import { featureDemoTestIds as ids } from '../../features/featureDemo/testIds';
import { workItemTestIds } from '../../features/workItem/testIds';
import { stubRetros } from '../../features/retros/ct/retroFixtures';
import { videoSettled } from './fixtures/demos';
import { checkoutV2, stubFeaturePage } from './fixtures/feature';
import { SHELL_PROJECT, stubShell } from './shellStub';
import { pageShots, type Page } from './shoot';

// A finished Feature's demo, in a project with sprints off (mock-up feature-demo.html, sections 1 and 2): the Demo section
// on the Feature's page, and the Demo page. SHIP-99 Guest checkout, the Feature the demo fixtures answer for.

const project = { ...SHELL_PROJECT, sprintsEnabled: false };

const finished: WorkItemDto = {
  ...checkoutV2,
  key: 'SHIP-99',
  title: 'Guest checkout',
  state: { id: 's-done', name: 'Done', category: 'completed' },
  // The stories and bugs the Demo page covers, so both pages count the same.
  children: featureDemos.ready.covered.map((covered) => ({
    ...checkoutV2.children[0]!,
    id: `c-${covered.key}`,
    key: covered.key,
    type: { id: covered.type, name: covered.type === 'bug' ? 'Bug' : 'User Story' },
    title: covered.title,
    state: { id: 's-story-done', name: 'Done', category: 'completed' as const },
  })),
};

// Registered last, so they win over the shell's and the Feature page's own stubs.
async function sprintsOff(page: Page) {
  await page.route('**/api/projects', (route) =>
    route.fulfill({
      json: [
        {
          id: project.id,
          key: project.key,
          name: project.name,
          role: project.role,
          memberCount: project.memberCount,
          isOnlyAdmin: false,
          meetingsEnabled: false,
          sprintsEnabled: false,
          designEnabled: false,
          designReviewEnabled: false,
          ritualsEnabled: false,
        },
      ],
    }),
  );
  await page.route('**/api/projects/by-key/SHIP', (route) => route.fulfill({ json: project }));
}

// No video file is served: the player settles on its controls (fixtures/demos, videoSettled).
async function stubDemo(page: Page, dto: FeatureDemoDto) {
  await page.route(DEMO_READS, (route) => route.fulfill({ json: dto }));
  await page.route('**/api/attachments/00000005-*/content', (route) =>
    route.fulfill({ status: 404 }),
  );
}

const section = (name: string, dto: FeatureDemoDto, shown: string) => ({
  name,
  route: '/p/SHIP/items/SHIP-99',
  shell: true,
  arrange: async (page: Page) => {
    await stubFeaturePage(page, finished);
    await stubRetros(page);
    await sprintsOff(page);
    await stubDemo(page, dto);
  },
  ready: async (page: Page) => {
    await expect(page.getByTestId(workItemTestIds.history)).toBeVisible();
    await expect(page.getByTestId(featureTestIds.linkCard).first()).toBeVisible();
    await expect(page.getByTestId(featureTestIds.railItem)).toHaveCount(4);
    await expect(page.getByTestId(featureTestIds.logCount)).toHaveText('3');
    await expect(page.getByTestId(workItemTestIds.description).locator('img')).toHaveJSProperty(
      'complete',
      true,
    );
    await expect(page.getByTestId(shown)).toBeVisible();
    await page
      .getByTestId(ids.featureDemoSection)
      .evaluate((element) => element.scrollIntoView({ block: 'center' }));
  },
});

const demoPage = (name: string, dto: FeatureDemoDto, ready: (page: Page) => Promise<void>) => ({
  name,
  route: '/p/SHIP/items/SHIP-99/demo',
  shell: true,
  arrange: async (page: Page) => {
    await stubShell(page);
    await sprintsOff(page);
    await stubDemo(page, dto);
  },
  ready: async (page: Page) => {
    await expect(page.getByTestId(demo.demoStatusBand)).toHaveAttribute('data-status', dto.status);
    await ready(page);
  },
});

pageShots([
  section('feature-demo-section-create', featureDemos.none, ids.featureDemoSectionCreate),
  section('feature-demo-section-video', featureDemos.ready, ids.featureDemoSectionFacts),
  demoPage('feature-demo-waiting', featureDemos.waiting, async (page) => {
    await expect(page.getByTestId(ids.featureDemoTitle)).toBeVisible();
  }),
  demoPage('feature-demo-ready', featureDemos.ready, async (page) => {
    await expect(page.getByTestId(demo.demoChapter)).toHaveCount(
      featureDemos.ready.chapters.length,
    );
    await expect(page.getByTestId(demo.demoScript)).toBeVisible();
    await videoSettled(page);
  }),
]);
