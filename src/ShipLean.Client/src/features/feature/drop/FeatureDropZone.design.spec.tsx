import { expect, test } from '@playwright/experimental-ct-react';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { attachment, stubSide } from '../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { designReviewTestIds as dr } from '../../designReview/testIds';
import { stubDesignOn } from '../ct/stubDesign';
import { feature, stubFeature, type FeatureStubOptions } from '../ct/stubFeature';
import { featureTestIds as ids } from '../testIds';

interface UploadRoute {
  fulfill(response: { status: number; contentType?: string; body?: string }): Promise<void>;
  request(): { method(): string; url(): string; postData(): string | null };
}
interface UrlRoutePage {
  route(
    match: (url: URL) => boolean,
    handler: (route: UploadRoute) => Promise<void>,
  ): Promise<unknown>;
}

type StubbedPage = UrlRoutePage &
  Parameters<typeof stubApi>[0] &
  Parameters<typeof stubSide>[0] &
  Parameters<typeof stubComments>[0] &
  Parameters<typeof stubFeature>[0] &
  Parameters<typeof stubDesignOn>[0];

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-100' } };

const upload = (name: string, mimeType: string) => ({
  name,
  mimeType,
  buffer: Buffer.alloc(5, 'x'),
});

// Records every upload's URL. Registered after stubSide, so it answers first; the glob there ignores a query string.
async function stubAll(
  page: StubbedPage,
  reviewOn: boolean,
  outcomes?: FeatureStubOptions['outcomes'],
) {
  await stubApi(page, feature);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page, { outcomes });
  await stubDesignOn(page, true, reviewOn);
  const urls: string[] = [];
  await page.route(
    (url) => /^\/api\/work-items\/[^/]+\/attachments$/.test(url.pathname),
    (route) => {
      if (route.request().method() === 'GET') {
        return route.fulfill({ status: 200, contentType: 'application/json', body: '[]' });
      }
      urls.push(new URL(route.request().url()).search);
      const name = /filename="([^"]+)"/.exec(route.request().postData() ?? '')?.[1] ?? 'x';
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify(attachment('n1', name, priya)),
      });
    },
  );
  return urls;
}

test('DropZone_WhenDesignTickChosen_ShouldUploadWithDesignTrue', async ({ mount, page }) => {
  const urls = await stubAll(page, true);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.dropInput).setInputFiles([upload('new.html', 'text/html')]);
  await page.getByTestId(dr.attachDesignTick).check();
  await page.getByTestId(ids.dropUpload).click();
  await expect(page.getByTestId(ids.dropOverlay)).toHaveCount(0);

  expect(urls.map((u) => new URLSearchParams(u).get('design'))).toEqual(['true']);
});

test('DropZone_WhenDesignReviewOff_ShouldShowNoTickAndSendNoDesign', async ({ mount, page }) => {
  const urls = await stubAll(page, false);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.dropInput).setInputFiles([upload('new.html', 'text/html')]);
  await expect(page.getByTestId(ids.dropOverlay)).toBeVisible();
  await expect(page.getByTestId(dr.attachDesignTick)).toHaveCount(0);
  await page.getByTestId(ids.dropUpload).click();
  await expect(page.getByTestId(ids.dropOverlay)).toHaveCount(0);

  expect(urls.map((u) => new URLSearchParams(u).has('design'))).toEqual([false]);
});

test('DropZone_WhenReplacingADesign_ShouldStartTheTickOnAndNameTheNextVersion', async ({
  mount,
  page,
}) => {
  const urls = await stubAll(page, true, {
    'setup-choices.html': { outcome: 'replace', message: '', design: true, nextVersion: 4 },
  });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen
    .getByTestId(ids.dropInput)
    .setInputFiles([upload('setup-choices.html', 'text/html')]);

  await expect(page.getByTestId(dr.attachDesignTick)).toBeChecked();
  await expect(page.getByTestId(dr.attachDesignVersion)).toHaveText(
    'Page. Replaces the one on SHIP-100 and becomes v4. Its comments stay.',
  );
  await page.getByTestId(ids.dropUpload).click();
  await expect(page.getByTestId(ids.dropOverlay)).toHaveCount(0);
  expect(urls.map((u) => new URLSearchParams(u).get('design'))).toEqual(['true']);
});

test('DropZone_WhenReplacingAPageThatIsNotADesign_ShouldLeaveTheTickOff', async ({
  mount,
  page,
}) => {
  await stubAll(page, true, { 'plain.html': { outcome: 'replace', message: '' } });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.dropInput).setInputFiles([upload('plain.html', 'text/html')]);

  await expect(page.getByTestId(dr.attachDesignTick)).not.toBeChecked();
  await expect(page.getByTestId(dr.attachDesignVersion)).toHaveCount(0);
});

test('DropZone_WhenTwoDesignsAreReplaced_ShouldSayEachFilesOwnVersionUnderItsRow', async ({
  mount,
  page,
}) => {
  await stubAll(page, true, {
    'one.html': { outcome: 'replace', message: '', design: true, nextVersion: 4 },
    'two.html': { outcome: 'replace', message: '', design: true, nextVersion: 2 },
  });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen
    .getByTestId(ids.dropInput)
    .setInputFiles([upload('one.html', 'text/html'), upload('two.html', 'text/html')]);

  const rows = page.getByTestId(ids.dropOutcome);
  await expect(rows).toHaveCount(2);
  await expect(rows.nth(0).getByTestId(dr.attachDesignVersion)).toHaveText(
    'Page. Replaces the one on SHIP-100 and becomes v4. Its comments stay.',
  );
  await expect(rows.nth(1).getByTestId(dr.attachDesignVersion)).toHaveText(
    'Page. Replaces the one on SHIP-100 and becomes v2. Its comments stay.',
  );
});
