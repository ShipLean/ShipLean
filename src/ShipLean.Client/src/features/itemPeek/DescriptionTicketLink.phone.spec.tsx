import { expect, test } from '@playwright/experimental-ct-react';
import { stubProjectApi } from '../../pages/pagesFixtures';
import { bug, members, sprints, states, story } from '../workItem/ct/fixtures';
import { workItemTestIds } from '../workItem/testIds';
import { ItemPeekHarness } from './ct/ItemPeekHarness';
import { itemPeekTestIds as ids } from './testIds';

// A description ticket link on the CT phone project (390×844). A tap opens that item in the overlay.

interface StubRoute {
  fulfill(response: { status: number; contentType: string; body: string }): Promise<void>;
  request(): { url(): string };
}

async function stub(page: {
  route(url: string, handler: (route: StubRoute) => Promise<void>): Promise<unknown>;
}) {
  await stubProjectApi(page);
  const json = (body: unknown, status = 200) => ({
    status,
    contentType: 'application/json',
    body: JSON.stringify(body),
  });
  const items = [story, bug].map((item) => ({
    ...item,
    projectId: 'id-SHIP',
    ...(item.key === story.key ? { descriptionHtml: '<p>Follow SHIP-153.</p>' } : {}),
  }));
  await page.route('**/api/projects/id-SHIP/work-items/by-key/*', (route) => {
    const key = decodeURIComponent(route.request().url().split('/').pop() ?? '');
    const found = items.find((item) => item.key === key);
    return route.fulfill(
      found ? json(found) : json({ error: 'Work item not found.', code: 'not_found' }, 404),
    );
  });
  await page.route('**/api/projects/id-SHIP/states', (route) => route.fulfill(json(states)));
  await page.route('**/api/projects/id-SHIP/members', (route) => route.fulfill(json(members)));
  await page.route('**/api/projects/id-SHIP/sprints', (route) => route.fulfill(json(sprints)));
  await page.route('**/api/projects/id-SHIP/work-items?*', (route) => route.fulfill(json([])));
  await page.route('**/api/work-items/*/comments', (route) => route.fulfill(json([])));
  await page.route('**/api/markdown/render', (route) =>
    route.fulfill(json({ markdown: '', html: '', images: [] })),
  );
  await page.route('**/api/projects/id-SHIP/usage/description-ticket-opened', (route) =>
    route.fulfill({ status: 204, contentType: 'text/plain', body: '' }),
  );
}

test('DescriptionTicket_WhenTappedOnPhone_ShouldOpenThatItem', async ({ mount, page }) => {
  expect(page.viewportSize()).toEqual({ width: 390, height: 844 });
  await stub(page);
  await mount(<ItemPeekHarness itemKey="SHIP-141" />, {
    hooksConfig: { route: '/p/SHIP/boards/stories?item=SHIP-141' },
  });
  const dialog = page.getByTestId(ids.dialog);

  await dialog.locator('a[data-item-key="SHIP-153"]').tap();

  await expect(dialog.getByTestId(workItemTestIds.title)).toHaveValue(
    'Crash when biometric prompt is cancelled',
  );
  await expect(page.getByTestId(ids.address)).toHaveText('/p/SHIP/boards/stories?item=SHIP-153');
});
