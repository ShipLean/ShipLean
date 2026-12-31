import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { FeatureMockupsDto, MockupFrameDto, MockupLabel } from '@shiplean/core/api/design';
import { AppRoutes } from '../../../AppRoutes';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { pagesTestIds } from '../../pages/testIds';
import { designOnShell } from '../ct/designShell';
import { designTestIds as ids } from '../testIds';

const states: Record<MockupLabel, { name: string; category: string }> = {
  proposed: { name: 'New', category: 'proposed' },
  inProgress: { name: 'Active', category: 'inProgress' },
  shipped: { name: 'Done', category: 'completed' },
  dropped: { name: 'Removed', category: 'removed' },
};
const shot = (name: string) => ({
  name,
  light: { id: `${name}-l`, name, url: '/x.png' },
  dark: null,
});

function feature(label: MockupLabel, extra: Partial<FeatureMockupsDto> = {}): FeatureMockupsDto {
  return {
    id: 'f1',
    key: 'SHIP-104',
    title: 'Dashboard widgets',
    state: { id: 's1', ...states[label] } as FeatureMockupsDto['state'],
    label,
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
    screens: [shot('home')],
    lastAddedLabel: '17 Dec',
    demo: null,
    ...extra,
  };
}
const frame: MockupFrameDto = { baseUrl: '/api/mockups/tok/' };
const json = (body: unknown, status = 200) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

type Mount = (
  component: React.JSX.Element,
  options: { hooksConfig: { fullWindow: true; route: string } },
) => Promise<unknown>;

async function open(
  page: Page,
  mount: Mount,
  dto: FeatureMockupsDto,
  route = '',
  frameStatus = 200,
) {
  await stubShell(page, designOnShell);
  await page.route('**/api/projects/p1/design/mockups/SHIP-104', (route) =>
    route.fulfill(json(dto)),
  );
  const calls = { frames: 0 };
  await page.route('**/api/projects/p1/design/mockups/SHIP-104/frame', (route) => {
    calls.frames += 1;
    return frameStatus === 200
      ? route.fulfill(json(frame))
      : route.fulfill(json({ error: 'boom', code: 'internal' }, frameStatus));
  });
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: `/p/SHIP/design/mockups/SHIP-104${route}` },
  });
  return calls;
}

test('Viewer_ShouldShowLabelKeyTitleAndTheProposedNote', async ({ mount, page }) => {
  await open(page, mount, feature('proposed'));
  await expect(page.getByTestId(ids.mockupLabel)).toContainText('Proposed');
  await expect(page.getByTestId(ids.mockupKey)).toHaveText('SHIP-104');
  await expect(page.getByTestId(ids.mockupTitle)).toHaveText('Dashboard widgets');
  await expect(page.getByTestId(ids.mockupNote)).toHaveText(
    'Not built yet. This is a proposal attached to SHIP-104, which is New.',
  );
});

const notes: [MockupLabel, string][] = [
  ['inProgress', 'Being built. SHIP-104 is Active, so the app may not match this yet.'],
  ['shipped', 'Shipped. This is what SHIP-104 proposed. The app may have changed since.'],
  ['dropped', 'Dropped. SHIP-104 was dropped, so this was never built.'],
];
for (const [label, text] of notes) {
  test(`Viewer_When${label}_ShouldShowTheLabelsNote`, async ({ mount, page }) => {
    await open(page, mount, feature(label));
    await expect(page.getByTestId(ids.mockupNote)).toHaveText(text);
  });
}

test('Viewer_WhenTwoPages_ShouldSwitchFramesByFileQuery', async ({ mount, page }) => {
  const dto = feature('proposed', {
    pages: [
      {
        id: 'a1',
        name: 'one.html',
        sizeBytes: 1,
        design: false,
        openComments: 0,
        screenMockup: true,
        version: null,
        toAnswer: 0,
      },
      {
        id: 'a2',
        name: 'two.html',
        sizeBytes: 1,
        design: false,
        openComments: 0,
        screenMockup: true,
        version: null,
        toAnswer: 0,
      },
    ],
  });
  const calls = await open(page, mount, dto);
  const iframe = page.getByTestId(ids.mockupFrame);
  await expect(iframe).toHaveAttribute('src', '/api/mockups/tok/one.html');
  await page.getByTestId(ids.mockupPageOption).nth(1).click();
  await expect(iframe).toHaveAttribute('src', '/api/mockups/tok/two.html');
  expect(calls.frames).toBe(1);
});

test('Viewer_WhenPicturesChosen_ShouldRenderMockupPictures', async ({ mount, page }) => {
  await open(page, mount, feature('proposed'));
  await expect(page.getByTestId(ids.mockupPicturesOption)).toContainText('Pictures 1');
  await page.getByTestId(ids.mockupPicturesOption).click();
  await expect(page.getByTestId(ids.pictures)).toBeVisible();
  await expect(page.getByTestId(ids.mockupFrame)).toHaveCount(0);
  await expect(page.getByTestId(ids.mockupOpenTab)).toHaveCount(0);
});

test('Viewer_WhenNoPages_ShouldOpenOnPictures', async ({ mount, page }) => {
  await open(page, mount, feature('proposed', { pages: [] }));
  await expect(page.getByTestId(ids.pictures)).toBeVisible();
  await expect(page.getByTestId(ids.mockupPageOption)).toHaveCount(0);
});

test('Viewer_WhenNoFiles_ShouldShowNoFilesWithALinkToTheFeature', async ({ mount, page }) => {
  await open(page, mount, feature('proposed', { pages: [], screens: [] }));
  await expect(page.getByTestId(ids.mockupNoFiles)).toHaveText(
    'This Feature has no screen mock-ups.',
  );
  await expect(page.getByTestId(ids.mockupOpenItem)).toHaveAttribute(
    'href',
    '/p/SHIP/items/SHIP-104',
  );
});

test('Viewer_WhenFrameCallFails_ShouldShowRetry', async ({ mount, page }) => {
  const calls = await open(page, mount, feature('proposed'), '', 500);
  await expect(page.getByTestId(ids.mockupFrameError)).toHaveText(
    "This page can't be shown right now.",
  );
  await expect(page.getByTestId(ids.mockupFrame)).toHaveCount(0);
  await page.getByTestId(ids.mockupFrameRetry).click();
  await expect.poll(() => calls.frames).toBe(2);
});

test('Viewer_OpenInATab_ShouldPointAtTheFramedFile', async ({ mount, page }) => {
  await open(page, mount, feature('proposed'));
  const link = page.getByTestId(ids.mockupOpenTab);
  await expect(link).toHaveAttribute('href', '/api/mockups/tok/dash%20board.html');
  await expect(link).toHaveAttribute('target', '_blank');
  await expect(link).toHaveAttribute('rel', 'noopener');
});

const demo = { pageUrl: '/p/SHIP/items/SHIP-104/demo', durationLabel: '4:12' };

test('MockupViewer_WhenFeatureHasADemo_ShouldOfferWatchDemo', async ({ mount, page }) => {
  await open(page, mount, feature('shipped', { demo }));
  const button = page.getByTestId(ids.mockupWatchDemo);
  await expect(button).toHaveText('Watch demo');
  await expect(button).toHaveAttribute('href', '/p/SHIP/items/SHIP-104/demo');
  await expect(button).toHaveAccessibleName('Watch demo, Dashboard widgets');

  const before = page.url();
  const tab = page.context().waitForEvent('page');
  await button.click({ button: 'middle' });
  await expect(await tab).toHaveURL(/\/p\/SHIP\/items\/SHIP-104\/demo$/);
  expect(page.url()).toBe(before);

  await button.click();
  await expect(page.getByTestId(pagesTestIds.featureDemoPage)).toBeVisible();
});

test('MockupViewer_WhenThereIsNoDemo_ShouldDrawNoButton', async ({ mount, page }) => {
  await open(page, mount, feature('shipped'));
  await expect(page.getByTestId(ids.mockupOpenItem)).toBeVisible();
  await expect(page.getByTestId(ids.mockupWatchDemo)).toHaveCount(0);
});

test('MockupViewer_WhenFeatureHasNoMockups_ShouldSayWhatItSaysToday', async ({ mount, page }) => {
  await open(page, mount, feature('shipped', { pages: [], screens: [], demo }));
  await expect(page.getByTestId(ids.mockupNoFiles)).toHaveText(
    'This Feature has no screen mock-ups.',
  );
  await expect(page.getByTestId(ids.mockupOpenItem)).toBeVisible();
  await expect(page.getByTestId(ids.mockupWatchDemo)).toHaveCount(0);
});

test.describe('phone', () => {
  test.use({ viewport: { width: 390, height: 844 } });
  test('Viewer_WhenPhone_ShouldUseASelectAndHideOpenInATab', async ({ mount, page }) => {
    await open(page, mount, feature('proposed'));
    await expect(page.getByTestId(ids.mockupPageSelect)).toBeVisible();
    await expect(page.getByTestId(ids.mockupPageOption)).toBeHidden();
    await expect(page.getByTestId(ids.mockupOpenTab)).toBeHidden();
    await page.getByTestId(ids.mockupPageSelect).selectOption('pictures');
    await expect(page.getByTestId(ids.pictures)).toBeVisible();
  });
});
