import { expect, test } from '@playwright/experimental-ct-react';
import type { LinkDto } from '@shiplean/core/api/workItems';
import { story } from '../ct/fixtures';
import { stubApi } from '../ct/stubApi';
import { WorkItemFormHarness } from '../ct/WorkItemFormHarness';
import { workItemTestIds as ids } from '../testIds';
import { MEETING_TYPE } from './linkTypes';

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-141' } };
const meeting = {
  ...story,
  id: 'm1',
  key: 'SHIP-2400',
  title: 'Card vault kickoff',
  type: { id: MEETING_TYPE as typeof MEETING_TYPE, name: 'Meeting' },
};
const saved: LinkDto = {
  id: 'l9',
  type: 'related',
  workItemId: 'm1',
  key: 'SHIP-2400',
  title: 'Card vault kickoff',
  url: null,
  card: null,
  autoLinked: null,
  meeting: {
    startedAt: '2026-10-19T09:10:00+00:00',
    startedAtLabel: 'Mon 19 Oct, 09:10',
    summary: 'Agreed the scope.',
  },
};

test('LinkRow_WhenLinkIsAMeeting_ShouldShowTitleDateAndGoToTheMeetingRoute', async ({
  mount,
  page,
}) => {
  await stubApi(page, { ...story, links: [saved] });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" realLinks />, route);

  const row = screen.getByTestId(ids.linkRow);
  await expect(row).toContainText('Card vault kickoff');
  await expect(screen.getByTestId(ids.linkMeetingsGroup)).toHaveText('Meetings');
  await expect(row.getByTestId(ids.linkMeeting)).toHaveAttribute('title', 'Agreed the scope.');
  await expect(row.getByTestId(ids.linkMeetingAt)).toHaveText('Mon 19 Oct, 09:10');
  await expect(row.getByTestId(ids.linkMeeting)).toHaveAttribute(
    'href',
    '/p/SHIP/meetings/SHIP-2400',
  );
});

test('LinkForm_WhenAMeetingKeyIsTyped_ShouldAcceptItAndShowItsDate', async ({ mount, page }) => {
  const api = await stubApi(page, story, undefined, { others: [meeting] });
  await page.route('**/api/meetings/SHIP-2400', (r) =>
    r.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        key: 'SHIP-2400',
        startedAt: '2026-10-19T09:10:00+00:00',
        startedAtLabel: 'Mon 19 Oct, 09:10',
        summary: null,
      }),
    }),
  );
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" realLinks />, route);

  await screen.getByTestId(ids.linkAdd).click();
  await screen.getByTestId(ids.linkKey).fill('ship-2400');
  await screen.getByTestId(ids.linkSubmit).click();

  await expect(screen.getByTestId(ids.linkRow)).toContainText('Card vault kickoff');
  await expect(screen.getByTestId(ids.linkMeetingAt)).toHaveText('Mon 19 Oct, 09:10');
  await screen.getByTestId(ids.save).click();
  await expect(screen.getByTestId(ids.saveState)).toHaveText('Saved · revision 8');
  expect(api.patches[0].changes.addLinks).toEqual([
    {
      type: 'related',
      workItemId: 'm1',
      key: 'SHIP-2400',
      title: 'Card vault kickoff',
      url: null,
    },
  ]);
});

test('LinksEditor_WhenMeetingsAreOffForTheProject_ShouldNotShowMeetingLinks', async ({
  mount,
  page,
}) => {
  await stubApi(page, { ...story, links: [saved] });
  await page.route('**/api/projects', (r) =>
    r.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify([
        {
          id: 'p1',
          key: 'SHIP',
          name: 'ShipLean',
          role: 'admin',
          memberCount: 1,
          isOnlyAdmin: true,
          meetingsEnabled: false,
        },
      ]),
    }),
  );
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" realLinks />, route);

  await expect(screen.getByTestId(ids.linkAdd)).toBeVisible();
  await expect(screen.getByTestId(ids.linkRow)).toHaveCount(0);
  await expect(screen.getByTestId(ids.linkMeetingsGroup)).toHaveCount(0);
});

test('LinkForm_WhenTheMeetingLookupIsNotFound_ShouldSayItIsNotAMeeting', async ({
  mount,
  page,
}) => {
  await stubApi(page, story, undefined, { others: [meeting] });
  await page.route('**/api/meetings/SHIP-2400', (r) =>
    r.fulfill({
      status: 404,
      contentType: 'application/json',
      body: JSON.stringify({ code: 'not_found', message: 'Not found.' }),
    }),
  );
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" realLinks />, route);

  await screen.getByTestId(ids.linkAdd).click();
  await screen.getByTestId(ids.linkKey).fill('ship-2400');
  await screen.getByTestId(ids.linkSubmit).click();

  await expect(screen.getByTestId(ids.linkError)).toHaveText(
    "SHIP-2400 isn't a meeting in this project.",
  );
});
