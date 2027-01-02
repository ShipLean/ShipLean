import { expect, test } from '@playwright/experimental-ct-react';
import type { FeatureDemoDto } from '@shiplean/core/api/featureDemos';
import { componentTestIds } from '../../../components/testIds';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { realtimeTestIds } from '../../realtime/testIds';
import { stubHub } from '../../retros/ct/retroFixtures';
import { demosTestIds as demo } from '../../demos/testIds';
import { pagesTestIds } from '../../pages/testIds';
import { featureDemoTestIds as ids } from '../testIds';
import { FeatureDemoPageHarness } from './FeatureDemoPageHarness';
import { DEMO_READS, featureDemos } from './featureDemos';

const hooks = { hooksConfig: { route: '/p/SHIP/items/SHIP-99/demo', fullWindow: true } };

interface BandCase {
  state: string;
  dto: FeatureDemoDto;
  chip: string;
  headline: string;
  detail: string;
  // The button's words and whether it can be pressed; null when none is drawn.
  button: { label: string; enabled: boolean } | null;
  item: boolean;
  video: boolean;
}

const MAKING = 'An agent is making the demo.';
const NO_AGENT =
  "This project has no agent connection. Choose one in the project's General settings.";
const SAID = 'It said: “The local copy did not start: port 5432 is in use.”';
const NO_UPLOAD = 'The agent session ended without uploading a video.';
const BEFORE_REOPEN = 'This demo is from before the Feature was reopened.';

const cases: BandCase[] = [
  {
    state: 'A1NotFinished',
    dto: featureDemos.notFinished,
    chip: 'Not finished',
    headline: 'Finish this Feature to make its demo.',
    detail: 'A demo is a short video of what the Feature changed.',
    button: { label: 'Create demo', enabled: false },
    item: false,
    video: false,
  },
  {
    state: 'A2None',
    dto: featureDemos.none,
    chip: 'No demo yet',
    headline: 'Make a demo of Guest checkout.',
    detail:
      'An agent starts a copy of the project with sample data, films what this Feature changed and uploads the video here.',
    button: { label: 'Create demo', enabled: true },
    item: false,
    video: false,
  },
  {
    state: 'A3Waiting',
    dto: featureDemos.waiting,
    chip: 'Blocked',
    headline: "Waiting for this Feature's retro analysis.",
    detail: 'Ask an agent to run it. The demo starts by itself when the analysis is saved.',
    button: null,
    item: false,
    video: false,
  },
  {
    state: 'A4Working',
    dto: featureDemos.working,
    chip: 'Working',
    headline: MAKING,
    detail: 'Requested today at 09:52 by Priya Shah',
    button: null,
    item: true,
    video: false,
  },
  {
    state: 'A5Failed',
    dto: featureDemos.failed,
    chip: 'Failed',
    headline: NO_UPLOAD,
    detail: SAID,
    button: { label: 'Create demo again', enabled: true },
    item: true,
    video: false,
  },
  {
    state: 'A6Reopened',
    dto: featureDemos.beforeReopen,
    chip: 'Ready',
    headline: BEFORE_REOPEN,
    detail: 'Delivered 22 Oct. Finish the Feature again to remake it.',
    button: { label: 'Remake demo', enabled: false },
    item: true,
    video: true,
  },
  {
    state: 'A7NoConnection',
    dto: featureDemos.noConnection,
    chip: 'No demo yet',
    headline: 'Make a demo of Guest checkout.',
    detail: NO_AGENT,
    button: { label: 'Create demo', enabled: false },
    item: false,
    video: false,
  },
  {
    state: 'A8Remaking',
    dto: featureDemos.remaking,
    chip: 'Working',
    headline: MAKING,
    detail: 'Requested just now by Tom Okafor',
    button: null,
    item: true,
    video: true,
  },
  {
    state: 'Requested',
    dto: featureDemos.requested,
    chip: 'Requested',
    headline: 'The demo is requested.',
    detail: 'Requested today at 09:52 by Priya Shah',
    button: { label: 'Create demo', enabled: true },
    item: true,
    video: false,
  },
  {
    state: 'RemakeFailed',
    dto: featureDemos.remakeFailed,
    chip: 'Failed',
    headline: NO_UPLOAD,
    detail: SAID,
    button: { label: 'Create demo again', enabled: true },
    item: true,
    video: true,
  },
  {
    state: 'RequesterLeft',
    dto: featureDemos.requesterLeft,
    chip: 'Blocked',
    headline: 'The person who asked for this demo is no longer in the project.',
    detail: 'Press Create demo to ask again.',
    button: { label: 'Create demo', enabled: true },
    item: true,
    video: true,
  },
];

for (const c of cases) {
  test(`FeatureDemoPage_WhenBandStateIs${c.state}_ShouldMatchTheMockUp`, async ({
    mount,
    page,
  }) => {
    await stubShell(page);
    await page.route(DEMO_READS, (route) => route.fulfill({ json: c.dto }));
    await mount(<FeatureDemoPageHarness />, hooks);

    const band = page.getByTestId(demo.demoStatusBand);
    await expect(band).toHaveAttribute('data-status', c.dto.status);
    await expect(band).toContainText(c.chip);
    await expect(band.getByTestId(demo.demoStatusMessage)).toHaveText(c.headline);
    await expect(band).toContainText(c.detail);
    const on = band.getByTestId(demo.demoCreate);
    const off = band.getByTestId(demo.demoCreateBlocked);
    await expect(on).toHaveCount(c.button?.enabled === true ? 1 : 0);
    await expect(off).toHaveCount(c.button?.enabled === false ? 1 : 0);
    if (c.button !== null) {
      await expect(c.button.enabled ? on : off).toHaveText(c.button.label);
    }
    await expect(band.getByTestId(demo.demoItemLink)).toHaveCount(c.item ? 1 : 0);
    await expect(page.getByTestId(demo.demoPlayer)).toHaveCount(c.video ? 1 : 0);
    await expect(page.getByTestId(ids.featureDemoCovered)).toHaveCount(c.video ? 1 : 0);
    await expect(band).toHaveScreenshot(`feature-demo-band-${c.state}.png`);
  });
}

test('FeatureDemoPage_WhenReopened_ShouldSayWhyRemakeIsOff', async ({ mount, page }) => {
  await stubShell(page);
  await page.route(DEMO_READS, (route) => route.fulfill({ json: featureDemos.beforeReopen }));
  await mount(<FeatureDemoPageHarness />, hooks);

  await expect(page.getByTestId(demo.demoCreateReason)).toHaveText(
    'Finish this Feature to make its demo.',
  );
  await expect(page.getByTestId(ids.featureDemoFacts)).toHaveText('5 of 6 stories and bugs closed');
});

test('FeatureDemoPage_WhenTheProjectHasNoAgent_ShouldMarkTheDetailAsTheReason', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await page.route(DEMO_READS, (route) => route.fulfill({ json: featureDemos.noConnection }));
  await mount(<FeatureDemoPageHarness />, hooks);

  await expect(page.getByTestId(demo.demoCreateReason)).toHaveText(NO_AGENT);
});

test('FeatureDemoPage_WhenReady_ShouldShowTheHeaderFactsAndTheVideoParts', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await page.route(DEMO_READS, (route) => route.fulfill({ json: featureDemos.ready }));
  await mount(<FeatureDemoPageHarness />, hooks);

  await expect(page.getByTestId(ids.featureDemoTitle)).toHaveText('Guest checkout');
  const facts = page.getByTestId(ids.featureDemoFacts);
  await expect(facts).toContainText('Finished 21 Oct');
  await expect(facts).toContainText('Built in 16 days');
  await expect(facts).toContainText('6 of 6 stories and bugs closed');
  await expect(page.getByTestId(demo.demoFacts)).toContainText('Length 4:12');
  await expect(page.getByTestId(demo.demoChapter)).toHaveCount(8);
  await expect(page.getByTestId(demo.demoScript)).toBeVisible();
  await expect(page.getByTestId(ids.featureDemoCoveredItem)).toHaveCount(6);
  await expect(page.getByTestId(ids.featureDemoCoveredGroup)).toHaveCount(0);
  // Only the key is drawn as the link, so its name carries the title too.
  const [first] = featureDemos.ready.covered;
  await expect(
    page.getByTestId(ids.featureDemoCoveredItem).first().getByRole('link'),
  ).toHaveAccessibleName(`${first.key} ${first.title}`);
});

test('FeatureDemoPage_WhenTheDemoHasNotices_ShouldShowThemInTheBand', async ({ mount, page }) => {
  const notices = [
    {
      text: 'This demo leaves out the screens of 1 Feature:',
      lines: ["Guest checkout: The phone app can't run here."],
    },
    { text: 'This demo came without a thumbnail.', lines: [] },
  ];
  await stubShell(page);
  await page.route(DEMO_READS, (route) =>
    route.fulfill({ json: { ...featureDemos.ready, notices } }),
  );
  await mount(<FeatureDemoPageHarness />, hooks);
  const band = page.getByTestId(demo.demoStatusBand);

  await expect(band.getByTestId(demo.demoNotice)).toHaveCount(2);
  await expect(band.getByTestId(demo.demoNoticeLine)).toHaveText(notices[0]!.lines);
});

test('FeatureDemoPage_WhenFeaturesAreUnderIt_ShouldGroupWhatIsCovered', async ({ mount, page }) => {
  await stubShell(page);
  await page.route(DEMO_READS, (route) => route.fulfill({ json: featureDemos.nested }));
  await mount(<FeatureDemoPageHarness />, hooks);

  const row = new RegExp(`^(${ids.featureDemoCoveredItem}|${ids.featureDemoCoveredGroup})$`);
  const rows = page.getByTestId(ids.featureDemoCovered).getByTestId(row);
  const nested = featureDemos.nested.covered;
  await expect(rows).toHaveText(nested.map((item) => new RegExp(`${item.title}.*${item.key}`)));
  await expect(page.getByTestId(ids.featureDemoCoveredGroup)).toHaveCount(
    nested.filter((item) => item.type === 'feature').length,
  );
  await expect(page.getByTestId(ids.featureDemoCoveredGroup).first()).toContainText('CSV export');
});

test('FeatureDemoPage_WhenTheReadFails_ShouldOfferRetry', async ({ mount, page }) => {
  await stubShell(page);
  let reads = 0;
  await page.route(DEMO_READS, (route) => {
    reads += 1;
    return reads === 1
      ? route.fulfill({
          status: 500,
          json: { error: 'The demo could not be read.', code: 'internal_error' },
        })
      : route.fulfill({ json: featureDemos.none });
  });
  await mount(<FeatureDemoPageHarness />, hooks);

  await expect(page.getByTestId(pagesTestIds.featureDemoPage)).toContainText(
    'The demo could not be read.',
  );
  await expect(page.getByTestId(demo.demoStatusBand)).toHaveCount(0);

  await page.getByTestId(ids.featureDemoLoadRetry).click();

  await expect(page.getByTestId(demo.demoCreate)).toBeEnabled();
  expect(reads).toBe(2);
});

test('FeatureDemoPage_WhenTheDemoChangedEventArrives_ShouldRefetch', async ({ mount, page }) => {
  await stubShell(page);
  let current = featureDemos.working;
  let reads = 0;
  await page.route(DEMO_READS, (route) => {
    reads += 1;
    return route.fulfill({ json: current });
  });
  const hub = await stubHub(page);
  await mount(<FeatureDemoPageHarness />, hooks);
  await expect(page.getByTestId(demo.demoStatusMessage)).toHaveText(MAKING);
  await expect(page.getByTestId(realtimeTestIds.liveDot)).toHaveAttribute('data-state', 'live');
  const before = reads;
  current = featureDemos.ready;

  await hub.push({
    type: 'featureDemoChanged',
    projectId: 'p1',
    clientId: null,
    featureId: 'f-99',
  });

  await expect(page.getByTestId(demo.demoStatusMessage)).toHaveText(
    'The demo for Guest checkout is ready.',
  );
  expect(reads).toBe(before + 1);
});

test('FeatureDemoPage_WhenRemaking_ShouldKeepPlayingTheOldVideo', async ({ mount, page }) => {
  await stubShell(page);
  await page.route(DEMO_READS, (route) =>
    route.fulfill({
      json: route.request().method() === 'POST' ? featureDemos.remaking : featureDemos.ready,
    }),
  );
  await mount(<FeatureDemoPageHarness />, hooks);
  const video = page.getByTestId(demo.demoVideo);
  const old = featureDemos.ready.video!.contentUrl;
  await expect(video).toHaveAttribute('src', old);
  // Marked by hand: a player mounted anew would be another element, without the mark.
  await video.evaluate((element) => element.setAttribute('data-kept', 'yes'));

  await page.getByTestId(demo.demoCreate).click();

  await expect(page.getByTestId(demo.demoStatusMessage)).toHaveText(MAKING);
  await expect(video).toHaveAttribute('src', old);
  await expect(video).toHaveAttribute('data-kept', 'yes');
  await expect(page.getByTestId(demo.demoCreate)).toHaveCount(0);
  await expect(page.getByTestId(demo.demoCreateBlocked)).toHaveCount(0);
});

test('FeatureDemoPage_WhenCreateIsPressedTwice_ShouldSendOnce', async ({ mount, page }) => {
  await stubShell(page);
  let posts = 0;
  let answer: () => void = () => {};
  const held = new Promise<void>((resolve) => (answer = resolve));
  await page.route(DEMO_READS, async (route) => {
    if (route.request().method() !== 'POST') return route.fulfill({ json: featureDemos.none });
    posts += 1;
    await held;
    return route.fulfill({ json: featureDemos.working });
  });
  await mount(<FeatureDemoPageHarness />, hooks);
  const create = page.getByTestId(demo.demoCreate);

  await create.click();
  await expect(create).toBeDisabled();
  await expect(create).toHaveAttribute('aria-busy', 'true');
  await create.click({ force: true });
  answer();

  await expect(page.getByTestId(demo.demoStatusMessage)).toHaveText(MAKING);
  expect(posts).toBe(1);
});

test('FeatureDemoPage_WhenCreateIsRefused_ShouldShowTheReason', async ({ mount, page }) => {
  await stubShell(page);
  await page.route(DEMO_READS, (route) =>
    route.request().method() === 'POST'
      ? route.fulfill({ status: 409, json: { error: NO_AGENT, code: 'conflict' } })
      : route.fulfill({ json: featureDemos.none }),
  );
  await mount(<FeatureDemoPageHarness />, hooks);

  await page.getByTestId(demo.demoCreate).click();

  await expect(page.getByTestId(componentTestIds.toast)).toContainText(NO_AGENT);
  await expect(page.getByTestId(demo.demoCreate)).toBeEnabled();
});

const youTubeFailed: FeatureDemoDto = {
  ...featureDemos.ready,
  youTube: { ...featureDemos.ready.youTube, state: 'failed', failureMessage: 'Quota used up.' },
  actions: { ...featureDemos.ready.actions, canRetryYouTube: true },
};

test('FeatureDemoPage_WhenYouTubeRetryIsPressed_ShouldSendItToTheFeature', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await page.route(DEMO_READS, (route) => route.fulfill({ json: youTubeFailed }));
  const retried: string[] = [];
  await page.route(`${DEMO_READS}/youtube/retry`, (route) => {
    retried.push(new URL(route.request().url()).pathname);
    return route.fulfill({
      json: { ...youTubeFailed, youTube: { ...youTubeFailed.youTube, state: 'pending' } },
    });
  });
  await mount(<FeatureDemoPageHarness />, hooks);

  await page.getByTestId(demo.demoYoutubeRetry).click();

  await expect(page.getByTestId(demo.demoYoutubeNotice)).toContainText('Sending to YouTube');
  expect(retried).toHaveLength(1);
  expect(retried[0]).toMatch(/\/work-items\/by-key\/SHIP-99\/demo\/youtube\/retry$/);
});

for (const scheme of ['light', 'dark'] as const) {
  for (const [name, dto] of [
    ['ready', featureDemos.ready],
    ['nested', featureDemos.nested],
  ] as const) {
    test(`FeatureDemoPage_WhenRendered_ShouldMatchItsScreenshot_${name}_${scheme}`, async ({
      mount,
      page,
    }) => {
      await stubShell(page);
      await page.route(DEMO_READS, (route) => route.fulfill({ json: dto }));
      await page.emulateMedia({ colorScheme: scheme });
      await page.setViewportSize({ width: 1280, height: 900 });
      await mount(<FeatureDemoPageHarness />, hooks);
      await expect(page.getByTestId(demo.demoChapter)).toHaveCount(dto.chapters.length);
      // The file itself isn't served here, so the frame's insides are covered.
      await expect(page.getByTestId(pagesTestIds.featureDemoPage)).toHaveScreenshot(
        `feature-demo-page-${name}-${scheme}.png`,
        { mask: [page.getByTestId(demo.demoVideo)], maskColor: '#0d1420' },
      );
    });
  }
}
