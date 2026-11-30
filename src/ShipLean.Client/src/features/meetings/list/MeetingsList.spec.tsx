import { expect, test } from '@playwright/experimental-ct-react';
import listFixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-list.json' with { type: 'json' };
import { AppRoutes } from '../../../AppRoutes';
import { SHELL_MEMBERS, stubShell } from '../../../pages/screenshots/shellStub';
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
  await expect(rows.nth(1).getByTestId(ids.rowDate)).toContainText('Mon 19 Oct');
  const attendees = rows.nth(1).getByTestId(ids.rowAttendee);
  await expect(attendees).toHaveCount(2);
  await expect(attendees.nth(0)).toHaveAttribute('data-member', 'true');
  await expect(attendees.nth(1)).toContainText('Speaker 3');
  await expect(rows.nth(1).getByTestId(ids.rowLinks)).toHaveAttribute('aria-label', '2 links');
  await expect(rows.nth(1).getByTestId(ids.rowAttachments)).toHaveAttribute(
    'aria-label',
    '1 attachment',
  );
  await expect(rows.nth(0).getByTestId(ids.rowLinks)).toHaveAttribute('aria-label', '0 links');
  await expect(page.getByTestId(ids.week)).toHaveCount(1);
  await expect(page.getByTestId(ids.week)).toHaveText('This week · 19–25 Oct');
  await expect(rows.nth(1).getByTestId(ids.rowSummary)).toContainText('Committed 21 points');
  await expect(rows.nth(0).getByTestId(ids.rowSummary)).toHaveCount(0);
  await expect(rows.nth(1).getByTestId(ids.rowLength)).toHaveText('60 min · Plaud');
  await expect(rows.nth(0).getByTestId(ids.rowNoLinks)).toBeVisible();
  await expect(rows.nth(1).getByTestId(ids.rowNoLinks)).toHaveCount(0);
  await expect(page.getByTestId(ids.queueCount)).toHaveText('2');
  await expect(page.getByTestId(ids.count)).toHaveText('2 of 2 meetings');
  await expect(rows.nth(1)).toHaveAttribute('href', '/p/SHIP/meetings/SHIP-2400');
});

test('MeetingsList_WhenThereAreNone_ShouldSayHowToAddOne', async ({ mount, page }) => {
  await stubShell(page);
  await stubMeetings(page, { items: [], total: 0 });
  await mount(<AppRoutes />, open());

  await expect(page.getByTestId(ids.empty)).toContainText('add_meeting');
});

test('MeetingsList_WhenThereAreNone_ShouldLinkToTheDocsPage', async ({ mount, page }) => {
  await stubShell(page);
  await stubMeetings(page, { items: [], total: 0 });
  await mount(<AppRoutes />, open());

  const link = page.getByTestId(ids.docsLink);
  await expect(link).toHaveText('How meetings work');
  await expect(link).toHaveAttribute('href', 'https://docs.shiplean.app/ui/meetings/');
  await expect(link).toHaveAttribute('target', '_blank');
  await expect(page.getByTestId(ids.copyPrompt)).toBeVisible();
});

test('MeetingsList_WhenSearched_ShouldMarkTheWordsInTheTitleAndSummaryIgnoringCase', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await stubMeetings(page);
  await mount(<AppRoutes />, open('?words=PLANNING%20checkout'));

  const row = page.getByTestId(ids.row).nth(1);
  await expect(row.getByTestId(ids.rowTitle).getByTestId(ids.rowMark)).toHaveText('planning');
  await expect(row.getByTestId(ids.rowSummary).getByTestId(ids.rowMark)).toHaveText('Checkout');
  await expect(row.getByTestId(ids.rowTitle)).toHaveText('Sprint 24 planning');
});

test('MeetingsList_WhenATitleHoldsMarkupAndRegexCharacters_ShouldShowItAsTextAndMarkOnlyTheWord', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  const item = { ...listFixture.items[0], title: '<b>x</b> Vault (v2) [draft]' };
  await stubMeetings(page, { items: [item], total: 1 });
  await mount(<AppRoutes />, open('?words=vault%20(v2'));

  const title = page.getByTestId(ids.rowTitle);
  await expect(title).toHaveText('<b>x</b> Vault (v2) [draft]');
  await expect(title.locator('b')).toHaveCount(0);
  await expect(title.getByTestId(ids.rowMark)).toHaveText(['Vault', '(v2']);
});

test('MeetingsList_WhenNotSearched_ShouldMarkNothing', async ({ mount, page }) => {
  await stubShell(page);
  await stubMeetings(page);
  await mount(<AppRoutes />, open());

  await expect(page.getByTestId(ids.row)).toHaveCount(2);
  await expect(page.getByTestId(ids.rowMark)).toHaveCount(0);
});

test('MeetingsList_WhenFilteredToNothing_ShouldSayNoneMatch', async ({ mount, page }) => {
  await stubShell(page);
  await stubMeetings(page, { items: [], total: 0 });
  await mount(<AppRoutes />, open('?unlinked=true'));

  await expect(page.getByTestId(ids.noMatch)).toContainText('SHIP-2340');
  await expect(page.getByTestId(ids.unlinked)).toHaveAttribute('aria-pressed', 'true');
  await page.getByTestId(ids.clear).click();
  await expect(page.getByTestId(ids.unlinked)).toHaveAttribute('aria-pressed', 'false');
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
  // The page and its filters read the list several ways (the queue size, the total), so look for a request that carries
  // the filters rather than at the last one.
  const saw = (expected: Record<string, string>) => () =>
    asked.some((params) =>
      Object.entries(expected).every(([name, value]) => params.get(name) === value),
    );

  await page.getByTestId(ids.unlinked).click();
  await expect.poll(saw({ unlinked: 'true' })).toBe(true);
  const member = SHELL_MEMBERS[1].user;
  await page.getByTestId(ids.attendee).selectOption(member.id);
  await expect.poll(saw({ attendee: member.id, unlinked: 'true' })).toBe(true);
  await page.getByTestId(ids.from).fill('2026-10-01');
  await page.getByTestId(ids.to).fill('2026-10-31');
  await expect.poll(saw({ from: '2026-10-01T00:00:00Z', to: '2026-10-31T23:59:59Z' })).toBe(true);
  await page.getByTestId(ids.search).fill('checkout');
  await expect.poll(saw({ words: 'checkout' })).toBe(true);
});

test('MeetingsFilters_WhenTheAddressHoldsFilters_ShouldFillTheControlsAndKeepThemWhenOneChanges', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  const asked = await stubMeetings(page);
  const member = SHELL_MEMBERS[1].user;
  await mount(
    <AppRoutes />,
    open(`?words=vault&from=2026-10-01&to=2026-10-31&attendee=${member.id}&unlinked=true`),
  );

  await expect(page.getByTestId(ids.search)).toHaveValue('vault');
  await expect(page.getByTestId(ids.from)).toHaveValue('2026-10-01');
  await expect(page.getByTestId(ids.to)).toHaveValue('2026-10-31');
  await expect(page.getByTestId(ids.attendee)).toHaveValue(member.id);
  await expect(page.getByTestId(ids.unlinked)).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByTestId(ids.all)).toHaveAttribute('aria-pressed', 'false');
  await expect
    .poll(() =>
      asked.some(
        (params) =>
          params.get('words') === 'vault' &&
          params.get('attendee') === member.id &&
          params.get('unlinked') === 'true',
      ),
    )
    .toBe(true);
  await page.getByTestId(ids.all).click();
  // Changing one filter keeps the others (the router's address is in memory in CT, so read it back from the controls
  // and the next request).
  await expect(page.getByTestId(ids.unlinked)).toHaveAttribute('aria-pressed', 'false');
  await expect(page.getByTestId(ids.search)).toHaveValue('vault');
  await expect(page.getByTestId(ids.attendee)).toHaveValue(member.id);
  await expect
    .poll(() =>
      asked.some(
        (params) =>
          params.get('words') === 'vault' &&
          params.get('attendee') === member.id &&
          !params.has('unlinked'),
      ),
    )
    .toBe(true);
});

for (const colour of ['light', 'dark'] as const) {
  test(`screenshot: MeetingsList_${colour}_searched`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubShell(page);
    await stubMeetings(page);
    await mount(<AppRoutes />, open('?words=planning%20checkout'));
    await expect(page.getByTestId(ids.rowMark)).toHaveCount(2);
    await expect(page).toHaveScreenshot(`meetings-searched-${colour}.png`, {
      animations: 'disabled',
    });
  });

  test(`screenshot: MeetingsList_${colour}_empty`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubShell(page);
    await stubMeetings(page, { items: [], total: 0 });
    await mount(<AppRoutes />, open());
    await expect(page.getByTestId(ids.docsLink)).toBeVisible();
    await expect(page).toHaveScreenshot(`meetings-empty-${colour}.png`, { animations: 'disabled' });
  });
}
