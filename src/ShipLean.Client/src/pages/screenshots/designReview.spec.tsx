import { expect, test } from '@playwright/experimental-ct-react';
import { designTestIds as designIds } from '../../features/design/testIds';
import { designReviewTestIds as ids } from '../../features/designReview/testIds';
import {
  REVIEW_DESIGN,
  reviewOnShell,
  reviewRoute,
  type ReviewStateName,
} from '../../features/designReview/ct/stubReview';
import { featureTestIds } from '../../features/feature/testIds';
import { stubDesignOn } from '../../features/feature/ct/stubDesign';
import { mockups } from '../../features/feature/mockups/ct/stubMockups';
import { realtimeTestIds } from '../../features/realtime/testIds';
import { stubHub } from '../../features/retros/ct/retroFixtures';
import { settingsTestIds } from '../../features/settings/testIds';
import { markedAttachments } from './fixtures/design';
import { checkoutV2, stubFeaturePage } from './fixtures/feature';
import { designPage, reviewMockupsList, stubReviewShot } from './fixtures/designReview';
import { projectSettings } from './fixtures/workItemSettings';
import { stubShell } from './shellStub';
import { pageShots, type Page } from './shoot';
import { liveDotMask } from './shootPhone';
import { AppRoutes } from '../../AppRoutes';

// Design review (design/screens/design-review*.png): the review page in each of its states, and the places a design is marked.
// Regenerate with scripts/update-page-shots.sh src/pages/screenshots/designReview.spec.tsx.

const json = (body: unknown, status = 200) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

const frameReady = async (page: Page) => {
  await expect(page.getByTestId(ids.page)).toBeVisible();
  await expect(page.getByTestId(ids.frame).contentFrame().locator('#title')).toBeVisible();
  await expect(page.getByTestId(ids.version)).toBeVisible();
};

const frameOf = (page: Page) => page.getByTestId(ids.frame).contentFrame();

/** Picks a part of the design the way a person does: a click on it, which opens the comment card. */
const pickPart = async (page: Page, selector: string) => {
  await frameOf(page).locator(selector).click();
  await expect(page.getByTestId(ids.cardInput)).toBeVisible();
};

const reviewShot = (
  name: string,
  state: ReviewStateName,
  act?: (page: Page) => Promise<void>,
  version: 3 | 4 = 3,
) => ({
  name,
  route: reviewRoute(),
  shell: true,
  arrange: async (page: Page) => {
    await stubReviewShot(page, state, designPage(version));
  },
  ready: frameReady,
  act,
});

const tab = (testId: string, body: string) => async (page: Page) => {
  await page.getByTestId(testId).click();
  await expect(page.getByTestId(body)).toBeVisible();
};

const settledAgent = (state: string) => async (page: Page) => {
  await tab(ids.tabAgent, ids.bodyAgent)(page);
  await expect(page.getByTestId(state)).toBeVisible();
};

pageShots([
  reviewShot('design-review', 'rest', async (page) => {
    await expect(page.getByTestId(ids.bodyAnswers)).toBeVisible();
  }),
  reviewShot('design-review-choice', 'choice', async (page) => {
    await frameOf(page).locator('input[value="recommended"]').first().check();
    await frameOf(page).locator('#skipped button[type=submit]').click();
    await expect(page.getByTestId(ids.answerPending)).toBeVisible();
    // The pointer was left over the frame's Use this answer row, which draws a hover outline there.
    await page.getByTestId(ids.bodyAnswers).hover();
  }),
  reviewShot('design-review-pick', 'pick', async (page) => {
    await tab(ids.tabComments, ids.bodyComments)(page);
    await pickPart(page, '#cost-card');
    await page
      .getByTestId(ids.cardInput)
      .fill('Does it come back after you close it and then skip another step?');
  }),
  reviewShot('design-review-threads', 'threads', async (page) => {
    await tab(ids.tabComments, ids.bodyComments)(page);
    await page.getByTestId(ids.pinRow).first().click();
    await expect(page.getByTestId(ids.card)).toBeVisible();
  }),
  reviewShot('design-review-send', 'send', async (page) => {
    await settledAgent(ids.agentNextBatch)(page);
    await page
      .getByTestId(ids.agentMessage)
      .fill('Keep the pictures at this size. They’re easy to compare.');
  }),
  reviewShot('design-review-working', 'working', settledAgent(ids.agentStateWorking)),
  reviewShot('design-review-refused', 'refused', async (page) => {
    await settledAgent(ids.agentStateRefused)(page);
    await expect(page.getByTestId(ids.agentStateRefused)).toContainText('RELAY_ALLOWED_USERS');
  }),
  {
    // v3 with a comment half written when v4 arrives: the swap waits behind a button (D18).
    name: 'design-review-ready',
    route: reviewRoute(),
    shell: false,
    arrange: async (page: Page) => {
      await stubReviewShot(page, 'ready', designPage(3));
      const hub = await stubHub(page);
      await page.exposeFunction('pushVersion', () =>
        hub.push({
          type: 'designReviewChanged',
          projectId: 'p1',
          clientId: null,
          workItemId: 'f1',
          designName: REVIEW_DESIGN,
          change: 'version',
          version: 4,
        }),
      );
    },
    ready: async (page: Page) => {
      await frameReady(page);
      await expect(page.getByTestId(realtimeTestIds.liveDot)).toHaveAttribute('data-state', 'live');
    },
    act: async (page: Page) => {
      await tab(ids.tabComments, ids.bodyComments)(page);
      await pickPart(page, '#cost-card');
      await page
        .getByTestId(ids.cardInput)
        .fill('Does it come back after you close it and then skip another step?');
      await page.evaluate(() => (window as unknown as { pushVersion: () => void }).pushVersion());
      await expect(page.getByTestId(ids.versionBanner)).toBeVisible();
    },
  },
  reviewShot('design-review-none', 'none', async (page) => {
    await expect(page.getByTestId(ids.tabAgent)).toHaveCount(0);
  }),
  {
    name: 'design-review-list',
    route: '/p/SHIP/design/mockups',
    shell: true,
    arrange: async (page: Page) => {
      await stubShell(page, reviewOnShell);
      await page.route('**/api/projects/p1/design/mockups', (route) =>
        route.fulfill(json(reviewMockupsList)),
      );
    },
    ready: async (page: Page) => {
      await expect(page.getByTestId(designIds.listRow)).toHaveCount(
        reviewMockupsList.features.length,
      );
      await expect(page.getByTestId(ids.listDesignChip).first()).toBeVisible();
    },
  },
  {
    name: 'design-review-feature',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: async (page: Page) => {
      await arrangeFeature(page);
    },
    ready: async (page: Page) => {
      await expect(page.getByTestId(ids.featureDesignStrip)).toBeVisible();
      await expect(page.getByTestId(ids.railDesignMark).first()).toBeVisible();
      await page.getByTestId(ids.featureDesignStrip).scrollIntoViewIfNeeded();
    },
  },
  {
    name: 'design-review-attach',
    route: '/p/SHIP/items/SHIP-100',
    shell: true,
    arrange: async (page: Page) => {
      await arrangeFeature(page);
      await page.route('**/api/work-items/*/attachments/check', (route) =>
        route.fulfill(
          json({
            files: [
              {
                name: REVIEW_DESIGN,
                outcome: 'replace',
                message: '',
                design: true,
                nextVersion: 4,
              },
            ],
          }),
        ),
      );
    },
    ready: async (page: Page) => {
      await expect(page.getByTestId(ids.featureDesignStrip)).toBeVisible();
    },
    act: async (page: Page) => {
      await page.getByTestId(featureTestIds.dropInput).setInputFiles([
        {
          name: REVIEW_DESIGN,
          mimeType: 'text/html',
          buffer: Buffer.alloc(5, 'x'),
        },
      ]);
      await page.getByTestId(ids.attachDesignTick).check();
      await expect(page.getByTestId(ids.attachDesignVersion)).toBeVisible();
    },
  },
  {
    name: 'design-review-settings',
    route: '/p/SHIP/settings/general',
    shell: true,
    arrange: async (page: Page) => {
      await stubShell(page, reviewOnShell);
      await page.route('**/api/holidays/countries', (route) =>
        route.fulfill({ json: [{ code: 'AU', name: 'Australia' }] }),
      );
      await page.route('**/api/projects/p1/settings', (route) =>
        route.fulfill({
          json: {
            ...projectSettings,
            general: {
              ...projectSettings.general,
              designEnabled: true,
              designReviewEnabled: true,
              agentConnectionId: 'c1',
              agentConnections: [{ id: 'c1', name: 'agent-relay', archived: false }],
            },
          },
        }),
      );
    },
    ready: async (page: Page) => {
      await expect(page.getByTestId(settingsTestIds.designPanel)).toBeVisible();
      await expect(page.getByTestId(ids.settingsSwitch)).toBeChecked();
      await expect(page.getByTestId(ids.settingsAgentLine)).toHaveText(
        'Agent: agent-relay, connected.',
      );
      await page.getByTestId(settingsTestIds.designPanel).scrollIntoViewIfNeeded();
    },
  },
]);

async function arrangeFeature(page: Page) {
  await stubFeaturePage(page, checkoutV2);
  await stubDesignOn(page, true, true);
  const base = mockups(9, 1);
  const design = {
    id: 'att-3',
    name: REVIEW_DESIGN,
    sizeBytes: 1200,
    design: true,
    openComments: 3,
    screenMockup: false,
    version: {
      name: REVIEW_DESIGN,
      attachmentId: 'att-3',
      version: 3,
      versions: 3,
      uploadedBy: 'Claude Code',
      uploadedLabel: '09:30',
    },
    toAnswer: 2,
  };
  await page.route('**/api/projects/p1/design/mockups/SHIP-100', (route) =>
    route.fulfill(json({ ...base, pages: [...base.pages, design] })),
  );
  await page.route('**/api/work-items/*/attachments', (route) =>
    route.fulfill({
      json: [
        ...markedAttachments,
        {
          ...markedAttachments.at(-1)!,
          id: 'att-3',
          name: REVIEW_DESIGN,
          screenMockup: false,
          design: true,
        },
      ],
    }),
  );
}

// After v4 (design-review-v4): the page is open on v3 with the comments tab showing when v4 arrives, so the banner says
// "v4 is here". The hub is stubbed Live to raise that event, so this is its own test: pageShots asserts the Live dot is
// offline. The dot is masked. The frame serves v4's page, which lacks the part comment 4 points at.
for (const theme of ['light', 'dark'] as const) {
  test(`Page_WhenV4ArrivesWithTheCommentsOpen_ShouldMatchItsScreenshot_design-review-v4_${theme}`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubReviewShot(page, 'ready', designPage(4));
    const hub = await stubHub(page);
    await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: reviewRoute() } });
    await frameReady(page);
    await expect(page.getByTestId(realtimeTestIds.liveDot)).toHaveAttribute('data-state', 'live');
    await tab(ids.tabComments, ids.bodyComments)(page);
    await hub.push({
      type: 'designReviewChanged',
      projectId: 'p1',
      clientId: null,
      workItemId: 'f1',
      designName: REVIEW_DESIGN,
      change: 'version',
      version: 4,
    });
    await expect(page.getByTestId(ids.versionBanner)).toContainText('v4 is here');
    await expect(page.getByTestId(ids.versionBanner)).toContainText(
      'Mei’s newer comment is about text that’s gone',
    );
    await page
      .getByTestId(ids.pinRow)
      .filter({ hasText: 'Cost: most people' })
      .getByTestId(ids.pinAnchor)
      .click();
    await expect(page.getByTestId(ids.card)).toBeVisible();
    await expect(page).toHaveScreenshot(`design-review-v4.${theme}.png`, {
      animations: 'disabled',
      mask: await liveDotMask(page),
    });
  });
}
