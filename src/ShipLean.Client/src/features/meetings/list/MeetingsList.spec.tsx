import { expect, test } from '@playwright/experimental-ct-react';
import listFixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-list.json' with { type: 'json' };
import { AppRoutes } from '../../../AppRoutes';
import { stubShell } from '../../../pages/screenshots/shellStub';
import { meetingsListTestIds as ids } from '../listTestIds';

const open = (query = '') => ({ hooksConfig: { route: `/p/SHIP/meetings${query}` } });

type Page = Parameters<Parameters<typeof test>[2]>[0]['page'];

// Answers the list read and records what each one asked.
async function stubMeetings(page: Page, body: unknown = listFixture, status = 200) {
  const asked: URLSearchParams[] = [];
  await page.route(/\/api\/projects\/[^/]+\/meetings(\?.*)?$/, (route) => {
    asked.push(new URL(route.request().url()).searchParams);
    return route.fulfill({ status, contentType: 'application/json', body: JSON.stringify(body) });
  });
  return asked;
}

test('MeetingsList_WhenLoaded_ShouldShowRowsInOrderWithAttendeesAndCounts', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await stubMeetings(page);
  await mount(<AppRoutes />, open());

  const rows = page.getByTestId(ids.row);
  await expect(rows).toHaveCount(2);
  await expect(rows.nth(0).getByTestId(ids.rowTitle)).toHaveText('Vendor call');
  await expect(rows.nth(1).getByTestId(ids.rowTitle)).toHaveText('Sprint 24 planning');
  await expect(rows.nth(1).getByTestId(ids.rowDate)).toHaveText('Mon 19 Oct, 09:10');
  const attendees = rows.nth(1).getByTestId(ids.rowAttendee);
  await expect(attendees).toHaveCount(2);
  await expect(attendees.nth(0)).toHaveAttribute('data-member', 'true');
  await expect(attendees.nth(1)).toHaveText('Speaker 3');
  await expect(rows.nth(1).getByTestId(ids.rowLinks)).toHaveText('2 links');
  await expect(rows.nth(1).getByTestId(ids.rowAttachments)).toHaveText('1 attachment');
  await expect(rows.nth(0).getByTestId(ids.rowLinks)).toHaveText('0 links');
  await expect(rows.nth(1)).toHaveAttribute('href', '/p/SHIP/meetings/SHIP-2400');
});

test('MeetingsList_WhenThereAreNone_ShouldSayHowToAddOne', async ({ mount, page }) => {
  await stubShell(page);
  await stubMeetings(page, { items: [], total: 0 });
  await mount(<AppRoutes />, open());

  await expect(page.getByTestId(ids.empty)).toContainText('add_meeting');
});

test('MeetingsList_WhenFilteredToNothing_ShouldSayNoneMatch', async ({ mount, page }) => {
  await stubShell(page);
  await stubMeetings(page, { items: [], total: 0 });
  await mount(<AppRoutes />, open('?unlinked=true'));

  await expect(page.getByTestId(ids.empty)).toHaveText('No meetings match these filters.');
});

test('MeetingsList_WhenTheReadFails_ShouldShowTheErrorState', async ({ mount, page }) => {
  await stubShell(page);
  await stubMeetings(page, { error: 'Boom', code: 'internal' }, 500);
  await mount(<AppRoutes />, open());

  await expect(page.getByTestId(ids.error)).toBeVisible();
  await expect(page.getByTestId(ids.row)).toHaveCount(0);
});

test('MeetingsFilters_WhenEachControlChanges_ShouldChangeTheRequest', async ({ mount, page }) => {
  await stubShell(page);
  const asked = await stubMeetings(page);
  await mount(<AppRoutes />, open());
  await expect(page.getByTestId(ids.row)).toHaveCount(2);
  const last = () => Object.fromEntries(asked.at(-1) ?? []);

  await page.getByTestId(ids.unlinked).click();
  await expect.poll(last).toMatchObject({ unlinked: 'true' });
  await page.getByTestId(ids.attendee).fill('Joel');
  await expect.poll(last).toMatchObject({ attendee: 'Joel', unlinked: 'true' });
  await page.getByTestId(ids.from).fill('2026-10-01');
  await page.getByTestId(ids.to).fill('2026-10-31');
  await expect
    .poll(last)
    .toMatchObject({ from: '2026-10-01T00:00:00Z', to: '2026-10-31T23:59:59Z' });
  await page.getByTestId(ids.search).fill('checkout');
  await expect.poll(last).toMatchObject({ words: 'checkout' });
  await page.getByTestId(ids.clear).click();
  await expect.poll(() => Object.keys(last()).length).toBe(0);
});
