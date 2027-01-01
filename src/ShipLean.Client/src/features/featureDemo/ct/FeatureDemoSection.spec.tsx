import { expect, test } from '@playwright/experimental-ct-react';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { stubSide } from '../../workItem/ct/stubSide';
import { feature, stubFeature } from '../../feature/ct/stubFeature';
import { featureTestIds } from '../../feature/testIds';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { shellProjects, stubSprintsOff } from '../../shell/shellFixtures';
import { realtimeTestIds } from '../../realtime/testIds';
import { stubHub } from '../../retros/ct/retroFixtures';
import { FeatureDemoSection } from '../FeatureDemoSection';
import { featureDemoTestIds as ids } from '../testIds';
import { DEMO_READS, featureDemos } from './featureDemos';
import { FeatureDemoSectionHarness } from './FeatureDemoSectionHarness';

// The Feature the fixtures answer for.
const item = { ...feature, key: featureDemos.ready.featureKey };
const section = <FeatureDemoSection item={item} projectKey="SHIP" />;
const demoUrl = `/p/SHIP/items/${item.key}/demo`;
const onItsPage = { hooksConfig: { route: `/p/SHIP/items/${item.key}` } };
const failedRead = { status: 500, json: { error: 'No.', code: 'internal_error' } };

test('FeatureDemoSection_WhenFinishedWithNoDemo_ShouldOfferCreate', async ({ mount, page }) => {
  let posts = 0;
  await page.route(DEMO_READS, (route) => {
    if (route.request().method() !== 'POST') return route.fulfill({ json: featureDemos.none });
    posts += 1;
    return route.fulfill({ json: featureDemos.working });
  });
  await mount(section);

  await expect(page.getByTestId(ids.featureDemoSectionNote)).toHaveText(
    'No demo yet. An agent can record a short video of what this Feature changed.',
  );
  await expect(page.getByTestId(ids.featureDemoSectionOpen)).toHaveCount(0);
  const create = page.getByTestId(ids.featureDemoSectionCreate);
  await expect(create).toHaveText('Create demo');

  await create.click();

  await expect(page.getByTestId(ids.featureDemoSectionNote)).toHaveText(
    'An agent is making the demo.',
  );
  await expect(create).toHaveCount(0);
  await expect(page.getByTestId(ids.featureDemoSectionOpen)).toHaveAttribute('href', demoUrl);
  expect(posts).toBe(1);
});

test('FeatureDemoSection_WhenNotFinished_ShouldSayFinishItFirst', async ({ mount, page }) => {
  await page.route(DEMO_READS, (route) => route.fulfill({ json: featureDemos.notFinished }));
  await mount(section);

  await expect(page.getByTestId(ids.featureDemoSectionNote)).toHaveText(
    'Finish this Feature to make its demo.',
  );
  await expect(page.getByTestId(ids.featureDemoSectionCreate)).toHaveCount(0);
  await expect(page.getByTestId(ids.featureDemoSectionOpen)).toHaveCount(0);
});

test('FeatureDemoSection_WhenShowIsFalse_ShouldDrawNothing', async ({ mount, page }) => {
  let show = true;
  await page.route(DEMO_READS, (route) => route.fulfill({ json: { ...featureDemos.ready, show } }));
  const component = await mount(section);
  await expect(page.getByTestId(ids.featureDemoSection)).toBeVisible();
  show = false;
  const answered = page.waitForResponse(DEMO_READS);

  // A new state on the live item reads the demo again, with the old answer on screen meanwhile.
  await component.update(
    <FeatureDemoSection
      item={{ ...item, state: { ...item.state, id: 'another-state' } }}
      projectKey="SHIP"
    />,
  );
  await answered;

  await expect(page.getByTestId(ids.featureDemoSection)).toHaveCount(0);
});

test('FeatureDemoSection_WhenTheFeatureIsFinished_ShouldReadAgain', async ({ mount, page }) => {
  let current = featureDemos.notFinished;
  await page.route(DEMO_READS, (route) => route.fulfill({ json: current }));
  const component = await mount(section);
  await expect(page.getByTestId(ids.featureDemoSectionNote)).toHaveText(
    'Finish this Feature to make its demo.',
  );
  current = featureDemos.none;

  await component.update(
    <FeatureDemoSection
      item={{ ...item, state: { ...item.state, id: 'another-state' } }}
      projectKey="SHIP"
    />,
  );

  await expect(page.getByTestId(ids.featureDemoSectionCreate)).toBeEnabled();
});

test('FeatureDemoSection_WhenCreateIsRefusedForTheProject_ShouldDrawItOffWithTheReason', async ({
  mount,
  page,
}) => {
  await page.route(DEMO_READS, (route) => route.fulfill({ json: featureDemos.noConnection }));
  await mount(section);

  await expect(page.getByTestId(ids.featureDemoSectionCreate)).toBeDisabled();
  await expect(page.getByTestId(ids.featureDemoSectionReason)).toHaveText(
    featureDemos.noConnection.actions.createBlockedMessage!,
  );
  await expect(page.getByTestId(ids.featureDemoSectionCreate)).toHaveAccessibleDescription(
    featureDemos.noConnection.actions.createBlockedMessage!,
  );
});

for (const [name, dto] of [
  ['Waiting', featureDemos.waiting],
  ['BeingMade', featureDemos.working],
  ['Requested', featureDemos.requested],
  ['Failed', featureDemos.failed],
] as const) {
  test(`FeatureDemoSection_When${name}_ShouldSaySoInOneLineAndLink`, async ({ mount, page }) => {
    await page.route(DEMO_READS, (route) => route.fulfill({ json: dto }));
    await mount(section);

    await expect(page.getByTestId(ids.featureDemoSectionNote)).toHaveText(dto.band.headline);
    await expect(page.getByTestId(ids.featureDemoSectionOpen)).toHaveAttribute('href', demoUrl);
    await expect(page.getByTestId(ids.featureDemoSectionCreate)).toHaveCount(0);
    await expect(page.getByTestId(ids.featureDemoSectionFacts)).toHaveCount(0);
  });
}

test('FeatureDemoSection_WhenThereIsAVideo_ShouldShowItsFacts', async ({ mount, page }) => {
  await page.route(DEMO_READS, (route) => route.fulfill({ json: featureDemos.ready }));
  await mount(section);

  const facts = page.getByTestId(ids.featureDemoSectionFacts);
  await expect(facts).toContainText('Ready');
  await expect(facts).toContainText('4:12 · 8 chapters');
  await expect(facts).toContainText('Delivered today at 10:40');
  await expect(facts).not.toContainText(featureDemos.ready.band.headline);
  await expect(page.getByTestId(ids.featureDemoSectionOpen)).toHaveAttribute('href', demoUrl);
});

for (const [name, dto] of [
  ['Remaking', featureDemos.remaking],
  ['FromBeforeReopen', featureDemos.beforeReopen],
] as const) {
  test(`FeatureDemoSection_When${name}_ShouldKeepTheFactsAndSayWhy`, async ({ mount, page }) => {
    await page.route(DEMO_READS, (route) => route.fulfill({ json: dto }));
    await mount(section);

    const facts = page.getByTestId(ids.featureDemoSectionFacts);
    await expect(facts).toContainText('chapters');
    await expect(facts).toContainText(dto.band.headline);
  });
}

test('FeatureDemoSection_WhenTheReadFailsWithSprintsOff_ShouldSaySoInOneLine', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await stubSprintsOff(page);
  await page.route(DEMO_READS, (route) => route.fulfill(failedRead));
  await mount(<FeatureDemoSectionHarness item={item} projectKey="SHIP" />, onItsPage);

  await expect(page.getByTestId(ids.featureDemoSectionFailed)).toContainText(
    'The demo could not be loaded.',
  );
});

test('FeatureDemoSection_WhenRetryIsPressed_ShouldReadAgain', async ({ mount, page }) => {
  await stubShell(page);
  await stubSprintsOff(page);
  let failing = true;
  await page.route(DEMO_READS, (route) =>
    route.fulfill(failing ? failedRead : { json: featureDemos.ready }),
  );
  await mount(<FeatureDemoSectionHarness item={item} projectKey="SHIP" />, onItsPage);
  await expect(page.getByTestId(ids.featureDemoSectionFailed)).toBeVisible();
  failing = false;

  await page.getByTestId(ids.featureDemoSectionRetry).click();

  await expect(page.getByTestId(ids.featureDemoSectionFacts)).toBeVisible();
});

for (const sprints of ['off', 'on'] as const) {
  test(`FeatureDemoSection_WhileLoadingWithSprints${sprints === 'off' ? 'Off_ShouldHoldItsPlace' : 'On_ShouldDrawNothing'}`, async ({
    mount,
    page,
  }) => {
    await stubShell(page);
    if (sprints === 'off') await stubSprintsOff(page);
    let release: () => void = () => {};
    const held = new Promise<void>((resolve) => (release = resolve));
    await page.route(DEMO_READS, async (route) => {
      await held;
      await route.fulfill({ json: featureDemos.ready });
    });
    const asked = page.waitForRequest(DEMO_READS);
    await mount(<FeatureDemoSectionHarness item={item} projectKey="SHIP" />, onItsPage);
    await asked;
    await expect(page.getByTestId(realtimeTestIds.liveDot)).toBeVisible();

    await expect(page.getByTestId(ids.featureDemoSectionLoading)).toHaveCount(
      sprints === 'off' ? 1 : 0,
    );
    await expect(page.getByTestId(ids.featureDemoSection)).toHaveCount(sprints === 'off' ? 1 : 0);
    release();
    await expect(page.getByTestId(ids.featureDemoSectionFacts)).toBeVisible();
    await expect(page.getByTestId(ids.featureDemoSectionLoading)).toHaveCount(0);
  });
}

test('FeatureDemoSection_WhenTheReadFailsWithSprintsOn_ShouldDrawNothing', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  // The browser remembers sprints off and the list, held back, then says on: the failure is there to be taken away.
  await page.evaluate(() => localStorage.setItem('shiplean.sprints.SHIP', 'off'));
  let release: () => void = () => {};
  const held = new Promise<void>((resolve) => (release = resolve));
  await page.route('**/api/projects', async (route) => {
    await held;
    await route.fulfill({ json: [{ ...shellProjects[0], sprintsEnabled: true }] });
  });
  await page.route(DEMO_READS, (route) => route.fulfill(failedRead));
  await mount(<FeatureDemoSectionHarness item={item} projectKey="SHIP" />, onItsPage);
  await expect(page.getByTestId(ids.featureDemoSectionFailed)).toBeVisible();

  release();

  await expect(page.getByTestId(ids.featureDemoSection)).toHaveCount(0);
});

test('FeatureDemoSection_WhenItsFeatureHasADemoEvent_ShouldReadAgain', async ({ mount, page }) => {
  await stubShell(page);
  let current = featureDemos.working;
  let reads = 0;
  await page.route(DEMO_READS, (route) => {
    reads += 1;
    return route.fulfill({ json: current });
  });
  const hub = await stubHub(page);
  await mount(<FeatureDemoSectionHarness item={item} projectKey="SHIP" />, onItsPage);
  const note = page.getByTestId(ids.featureDemoSectionNote);
  await expect(note).toHaveText(featureDemos.working.band.headline);
  await expect(page.getByTestId(realtimeTestIds.liveDot)).toHaveAttribute('data-state', 'live');
  const before = reads;
  current = featureDemos.ready;
  const push = (event: object) => hub.push({ projectId: 'p1', clientId: null, ...event });

  await push({ type: 'workItemUpdated', workItemId: item.id });
  await push({ type: 'featureDemoChanged', featureId: 'another-feature' });
  await push({ type: 'featureDemoChanged', featureId: item.id });

  await expect(note).toHaveText('A short video of what this Feature changed.');
  expect(reads).toBe(before + 1);
});

test('FeatureForm_WhenDrawn_ShouldHaveTheDemoSectionUnderTimeline', async ({ mount, page }) => {
  await stubApi(page, feature);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page);
  await page.route(DEMO_READS, (route) => route.fulfill({ json: featureDemos.none }));
  await mount(<WorkItemFormHarness itemKey="SHIP-100" />, {
    hooksConfig: { route: '/p/SHIP/items/SHIP-100' },
  });
  const demoSection = page.getByTestId(ids.featureDemoSection);
  await expect(demoSection).toBeVisible();

  const timeline = await page.getByTestId(featureTestIds.featureTimelineSection).boundingBox();
  const demo = await demoSection.boundingBox();
  expect(demo!.y).toBeGreaterThan(timeline!.y + timeline!.height);
});

for (const scheme of ['light', 'dark'] as const) {
  for (const [name, dto] of [
    ['ready', featureDemos.ready],
    ['none', featureDemos.none],
    ['not-finished', featureDemos.notFinished],
    ['remaking', featureDemos.remaking],
  ] as const) {
    test(`FeatureDemoSection_WhenRendered_ShouldMatchItsScreenshot_${name}_${scheme}`, async ({
      mount,
      page,
    }) => {
      await page.route(DEMO_READS, (route) => route.fulfill({ json: dto }));
      await page.emulateMedia({ colorScheme: scheme });
      await page.setViewportSize({ width: 1280, height: 800 });
      const component = await mount(section);
      await expect(page.getByTestId(ids.featureDemoSection)).toBeVisible();
      await expect(component).toHaveScreenshot(`feature-demo-section-${name}-${scheme}.png`);
    });
  }
}
