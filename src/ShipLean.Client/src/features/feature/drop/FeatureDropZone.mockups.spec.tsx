import { expect, test } from '@playwright/experimental-ct-react';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { attachment, stubSide } from '../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { stubDesignOn } from '../ct/stubDesign';
import { feature, stubFeature } from '../ct/stubFeature';
import { featureTestIds as ids } from '../testIds';
import { ChooseWithMockupHarness } from './ct/ChooseWithMockupHarness';
import { chooseWithMockupHarnessIds } from './ct/chooseWithMockupHarnessIds';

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
async function stubAll(page: StubbedPage, designOn: boolean) {
  await stubApi(page, feature);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page);
  await stubDesignOn(page, designOn);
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

test('DropZone_WhenChooserOpenedWithScreenMockup_ShouldUploadMarkablesWithTheMark', async ({
  mount,
  page,
}) => {
  const urls = await stubAll(page, true);
  const screen = await mount(<ChooseWithMockupHarness item={feature} />);

  const chooser = page.waitForEvent('filechooser');
  await screen.getByTestId(chooseWithMockupHarnessIds.choose).click();
  await (await chooser).setFiles([upload('a.png', 'image/png'), upload('notes.txt', 'text/plain')]);
  await page.getByTestId(ids.dropUpload).click();
  await expect(page.getByTestId(ids.dropOverlay)).toHaveCount(0);

  // The picture carries the tick; the text file goes up with no option.
  expect(urls.sort()).toEqual(['', '?screenMockup=true']);
});

test('DropZone_WhenChosenWithoutTheOption_ShouldUploadMarkablesUnmarked', async ({
  mount,
  page,
}) => {
  const urls = await stubAll(page, true);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.dropInput).setInputFiles([upload('a.png', 'image/png')]);
  await page.getByTestId(ids.dropUpload).click();
  await expect(page.getByTestId(ids.dropOverlay)).toHaveCount(0);

  expect(urls).toEqual(['?screenMockup=false']);
});

test('DropZone_WhenNoMarkableFile_ShouldNotOfferTheMark', async ({ mount, page }) => {
  const urls = await stubAll(page, true);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.dropInput).setInputFiles([upload('notes.txt', 'text/plain')]);
  await page.getByTestId(ids.dropUpload).click();
  await expect(page.getByTestId(ids.dropOverlay)).toHaveCount(0);

  expect(urls).toEqual(['']);
});

test('DropZone_WhenDesignOff_ShouldUploadWithoutTheParameter', async ({ mount, page }) => {
  const urls = await stubAll(page, false);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.dropInput).setInputFiles([upload('a.png', 'image/png')]);
  await page.getByTestId(ids.dropUpload).click();
  await expect(page.getByTestId(ids.dropOverlay)).toHaveCount(0);

  expect(urls).toEqual(['']);
});
