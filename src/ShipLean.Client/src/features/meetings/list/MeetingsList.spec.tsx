import { expect, test } from '@playwright/experimental-ct-react';
import listFixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-list.json' with { type: 'json' };
import { AppRoutes } from '../../../AppRoutes';
import { SHELL_MEMBERS, stubShell } from '../../../pages/screenshots/shellStub';
import { meetingsOnShell } from '../ct/meetingsShell';
import { shotList } from '../ct/shotMeetings';
import { componentTestIds } from '../../../components/testIds';
import { meetingsTestIds } from '../testIds';
import disabledFixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meetings-disabled-error.json' with { type: 'json' };
import { meetingsListTestIds as ids } from '../listTestIds';

const open = (query = '') => ({
  hooksConfig: { fullWindow: true, route: `/p/SHIP/meetings${query}` },
});

type Page = Parameters<Parameters<typeof test>[2]>[0]['page'];

type ListBody = { items?: { linkCount: number }[]; total?: number };

// Answers the list read and records what each one asked. The No links read (unlinked=true) gets only the rows with no
// links, as the server does, so the queue count on the No links button is the real one.
async function stubMeetings(page: Page, body: unknown = listFixture, status = 200) {
  const asked: URLSearchParams[] = [];
  await page.route(/\/api\/projects\/[^/]+\/meetings(\?.*)?$/, (route) => {
    const params = new URL(route.request().url()).searchParams;
    asked.push(params);
    const list = body as ListBody;
    const answer =
      params.get('unlinked') === 'true' && Array.isArray(list?.items)
        ? (() => {
            const items = list.items.filter((item) => item.linkCount === 0);
            return { ...list, items, total: items.length };
          })()
        : body;
    return route.fulfill({ status, contentType: 'application/json', body: JSON.stringify(answer) });
  });
  return asked;
}

test('MeetingsList_WhenLoaded_ShouldShowRowsInOrderWithAttendeesAndCounts', async ({
  mount,
  page,
}) => {
  await stubShell(page, meetingsOnShell);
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
  // The No links read answers only Vendor call, the one meeting with no links.
  await expect(page.getByTestId(ids.queueCount)).toHaveText('1');
  await expect(page.getByTestId(ids.count)).toHaveText('2 of 2 meetings');
  await expect(rows.nth(1)).toHaveAttribute('href', '/p/SHIP/meetings/SHIP-2400');
});

test('MeetingsList_WhenThereAreNone_ShouldSayHowToAddOne', async ({ mount, page }) => {
  await stubShell(page, meetingsOnShell);
  await stubMeetings(page, { items: [], total: 0, textAttendees: [] });
  await mount(<AppRoutes />, open());

  await expect(page.getByTestId(ids.empty)).toContainText('add_meeting');
});

test('MeetingsList_WhenThereAreNone_ShouldLinkToTheDocsPage', async ({ mount, page }) => {
  await stubShell(page, meetingsOnShell);
  await stubMeetings(page, { items: [], total: 0, textAttendees: [] });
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
  await stubShell(page, meetingsOnShell);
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
  await stubShell(page, meetingsOnShell);
  const item = { ...listFixture.items[0], title: '<b>x</b> Vault (v2) [draft]' };
  await stubMeetings(page, { items: [item], total: 1, textAttendees: [] });
  await mount(<AppRoutes />, open('?words=vault%20(v2'));

  const title = page.getByTestId(ids.rowTitle);
  await expect(title).toHaveText('<b>x</b> Vault (v2) [draft]');
  await expect(title.locator('b')).toHaveCount(0);
  await expect(title.getByTestId(ids.rowMark)).toHaveText(['Vault', '(v2']);
});

test('MeetingsList_WhenNotSearched_ShouldMarkNothing', async ({ mount, page }) => {
  await stubShell(page, meetingsOnShell);
  await stubMeetings(page);
  await mount(<AppRoutes />, open());

  await expect(page.getByTestId(ids.row)).toHaveCount(2);
  await expect(page.getByTestId(ids.rowMark)).toHaveCount(0);
});

test('MeetingsList_WhenFilteredToNothing_ShouldSayNoneMatch', async ({ mount, page }) => {
  await stubShell(page, meetingsOnShell);
  await stubMeetings(page, { items: [], total: 0, textAttendees: [] });
  await mount(<AppRoutes />, open('?unlinked=true'));

  await expect(page.getByTestId(ids.noMatch)).toContainText('SHIP-2340');
  await expect(page.getByTestId(ids.unlinked)).toHaveAttribute('aria-pressed', 'true');
  await page.getByTestId(ids.clear).click();
  await expect(page.getByTestId(ids.unlinked)).toHaveAttribute('aria-pressed', 'false');
});

test('MeetingsList_WhenTheReadFails_ShouldShowTheErrorState', async ({ mount, page }) => {
  await stubShell(page, meetingsOnShell);
  await stubMeetings(page, { error: 'Boom', code: 'internal' }, 500);
  await mount(<AppRoutes />, open());

  await expect(page.getByTestId(ids.error)).toBeVisible();
  await expect(page.getByTestId(ids.row)).toHaveCount(0);
});

test('MeetingsFilters_WhenEachControlChanges_ShouldChangeTheRequest', async ({ mount, page }) => {
  await stubShell(page, meetingsOnShell);
  const asked = await stubMeetings(page);
  await mount(<AppRoutes />, open());
  await expect(page.getByTestId(ids.row)).toHaveCount(2);
  // The page and its filters read the list several ways (the queue size, the total), so look for a request that carries
  // the filters rather than at the last one.
  const saw = (expected: Record<string, string>) => () =>
    asked.some((params) =>
      Object.entries(expected).every(([name, value]) => params.get(name) === value),
    );

  // Wait for the page to show each change before making the next. A change starts from the address the page last
  // rendered, so one made before the page catches up drops the one before it. A request with unlinked=true proves
  // nothing here, because the No links count always asks for it.
  await page.getByTestId(ids.unlinked).click();
  await expect(page.getByTestId(ids.unlinked)).toHaveAttribute('aria-pressed', 'true');
  const member = SHELL_MEMBERS[1].user;
  await page.getByTestId(ids.attendee).selectOption(member.id);
  await expect.poll(saw({ attendee: member.id, unlinked: 'true' })).toBe(true);
  await page.getByTestId(ids.from).fill('2026-10-01');
  await expect(page.getByTestId(ids.to)).toHaveAttribute('min', '2026-10-01');
  await page.getByTestId(ids.to).fill('2026-10-31');
  await expect.poll(saw({ from: '2026-10-01T00:00:00Z', to: '2026-10-31T23:59:59Z' })).toBe(true);
  await page.getByTestId(ids.search).fill('checkout');
  await expect.poll(saw({ words: 'checkout' })).toBe(true);
});

test('MeetingsFilters_WhenTheAddressHoldsFilters_ShouldFillTheControlsAndKeepThemWhenOneChanges', async ({
  mount,
  page,
}) => {
  await stubShell(page, meetingsOnShell);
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

test('MeetingsFilters_WhenTheListCarriesTextAttendees_ShouldOfferThemAfterTheMembersAndSendTheName', async ({
  mount,
  page,
}) => {
  await stubShell(page, meetingsOnShell);
  const asked = await stubMeetings(page);
  await mount(<AppRoutes />, open());
  await expect(page.getByTestId(ids.row)).toHaveCount(2);

  const group = page.getByTestId(ids.attendeeText);
  await expect(group).toHaveAttribute('label', 'Kept as text');
  await expect(group.locator('option')).toHaveText(['Matt (Contoso)', 'Speaker 3']);
  await page.getByTestId(ids.attendee).selectOption('Matt (Contoso)');

  await expect(page.getByTestId(ids.attendee)).toHaveValue('Matt (Contoso)');
  await expect
    .poll(() => asked.some((params) => params.get('attendee') === 'Matt (Contoso)'))
    .toBe(true);
});

test('MeetingsFilters_WhenTheAddressHoldsATextAttendee_ShouldKeepItSelected', async ({
  mount,
  page,
}) => {
  await stubShell(page, meetingsOnShell);
  await stubMeetings(page);
  await mount(<AppRoutes />, open('?attendee=Speaker%203'));

  await expect(page.getByTestId(ids.attendee)).toHaveValue('Speaker 3');
});

test('MeetingsFilters_WhenTheAddressHoldsAnIdThatIsNoMember_ShouldKeepItSelected', async ({
  mount,
  page,
}) => {
  await stubShell(page, meetingsOnShell);
  const asked = await stubMeetings(page);
  const gone = '0b6f1c3e-9d2a-4c55-8e1f-3a7b9c2d4e60';
  await mount(<AppRoutes />, open(`?attendee=${gone}`));

  await expect(page.getByTestId(ids.attendee)).toHaveValue(gone);
  await expect(page.getByTestId(ids.attendeeStray)).toHaveText('Not in this project');
  await expect.poll(() => asked.some((params) => params.get('attendee') === gone)).toBe(true);
});

test('MeetingsFilters_WhenTheAddressHoldsANameMissingFromTheList_ShouldKeepItSelected', async ({
  mount,
  page,
}) => {
  await stubShell(page, meetingsOnShell);
  await stubMeetings(page);
  await mount(<AppRoutes />, open('?attendee=Guest%20past%20the%20cap'));

  await expect(page.getByTestId(ids.attendee)).toHaveValue('Guest past the cap');
});

test('MeetingsFilters_WhenTheListHasNoTextAttendees_ShouldOfferOnlyMembers', async ({
  mount,
  page,
}) => {
  await stubShell(page, meetingsOnShell);
  await stubMeetings(page, { ...listFixture, textAttendees: [] });
  await mount(<AppRoutes />, open());
  await expect(page.getByTestId(ids.row)).toHaveCount(2);

  await expect(page.getByTestId(ids.attendeeText)).toHaveCount(0);
});

test('SideMenu_OnTheMeetingsList_ShouldShowMeetingsAsTheActiveItem', async ({ mount, page }) => {
  await stubShell(page, meetingsOnShell);
  await stubMeetings(page);
  await mount(<AppRoutes />, open());

  await expect(page.getByTestId(meetingsTestIds.menuItem)).toHaveAttribute('aria-current', 'page');
});

test('MeetingsList_WhenLoaded_ShouldHeadTheColumnsAndKeepTheCountOnTheFilterBar', async ({
  mount,
  page,
}) => {
  await stubShell(page, meetingsOnShell);
  await stubMeetings(page, shotList);
  await mount(<AppRoutes />, open());

  // Visual headings only: each row is one link that reads its own columns.
  await expect(page.getByTestId(ids.head)).toHaveAttribute('aria-hidden', 'true');
  await expect(page.getByTestId(ids.head).locator('span')).toHaveText([
    'Date',
    'Meeting',
    'Attendees',
    'Links',
    'Files',
    'Length',
  ]);
  const count = (await page.getByTestId(ids.count).boundingBox())!;
  const search = (await page.getByTestId(ids.search).boundingBox())!;
  const unlinked = (await page.getByTestId(ids.unlinked).boundingBox())!;
  expect(Math.abs(count.y - search.y)).toBeLessThan(search.height);
  expect(count.x).toBeGreaterThan(unlinked.x + unlinked.width);
  await expect(page.getByTestId(ids.count)).toHaveText('6 of 6 meetings');
  const first = (await page.getByTestId(ids.row).first().boundingBox())!;
  const head = (await page.getByTestId(ids.head).boundingBox())!;
  expect(first.y).toBeGreaterThanOrEqual(head.y + head.height);
  await expect(page.getByTestId(ids.week)).toHaveCount(3);
});

test('MeetingsList_WhenAMemberIsAnAttendee_ShouldDrawTheirColourAndOverflowAndTextNames', async ({
  mount,
  page,
}) => {
  await stubShell(page, meetingsOnShell);
  await stubMeetings(page, shotList);
  await mount(<AppRoutes />, open());

  const first = page.locator(`[data-key="SHIP-168"]`).getByTestId(ids.rowAttendee);
  await expect(first).toHaveCount(4);
  const colour = await first
    .first()
    .getByTestId(componentTestIds.avatar)
    .evaluate((el) => getComputedStyle(el).backgroundColor);
  expect(colour).toBe('rgb(47, 127, 216)');
  await expect(page.locator(`[data-key="SHIP-168"]`)).toContainText('+1');
  const withText = page.locator(`[data-key="SHIP-181"]`);
  await expect(withText.getByTestId(ids.rowAttendee).last()).toContainText('Jordan (UX research)');
  await expect(withText.getByTestId(ids.rowAttendee).last()).toHaveAttribute(
    'data-member',
    'false',
  );
});

test('MeetingsList_OnAWideScreen_ShouldLetTheSummaryRunToTheAttendeesColumn', async ({
  mount,
  page,
}) => {
  await stubShell(page, meetingsOnShell);
  await stubMeetings(page, shotList);
  await mount(<AppRoutes />, open());

  const row = page.locator(`[data-key="SHIP-183"]`);
  const summary = (await row.getByTestId(ids.rowSummary).boundingBox())!;
  const attendees = (await row.getByTestId(ids.rowAttendee).first().boundingBox())!;
  expect(summary.width).toBeGreaterThan(350);
  expect(summary.x + summary.width).toBeLessThanOrEqual(attendees.x);
  expect(attendees.x - (summary.x + summary.width)).toBeLessThan(40);
});

for (const colour of ['light', 'dark'] as const) {
  test(`screenshot: MeetingsList_${colour}_all`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubShell(page, meetingsOnShell);
    await stubMeetings(page, shotList);
    await mount(<AppRoutes />, open());
    await expect(page.getByTestId(ids.row)).toHaveCount(6);
    await expect(page).toHaveScreenshot(`meetings-${colour}.png`, { animations: 'disabled' });
  });

  test(`screenshot: MeetingsList_${colour}_unlinked`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubShell(page, meetingsOnShell);
    const queue = {
      items: shotList.items.filter((i) => i.linkCount === 0),
      total: 2,
      textAttendees: [],
    };
    await page.route(/\/api\/projects\/[^/]+\/meetings\?.*unlinked=true/, (route) =>
      route.fulfill({ json: queue }),
    );
    await page.route(/\/api\/projects\/[^/]+\/meetings$/, (route) =>
      route.fulfill({ json: shotList }),
    );
    await mount(<AppRoutes />, open('?unlinked=true'));
    await expect(page.getByTestId(ids.row)).toHaveCount(2);
    await expect(page).toHaveScreenshot(`meetings-unlinked-${colour}.png`, {
      animations: 'disabled',
    });
  });

  test(`screenshot: MeetingsList_${colour}_nomatch`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubShell(page, meetingsOnShell);
    // The search finds nothing, while the project still has its six meetings (two of them unlinked).
    await page.route(/\/api\/projects\/[^/]+\/meetings(\?.*)?$/, (route) => {
      const asked = new URL(route.request().url()).searchParams;
      return route.fulfill({
        json: asked.has('words')
          ? { items: [], total: 0, textAttendees: [] }
          : asked.has('unlinked')
            ? { items: [], total: 2, textAttendees: [] }
            : shotList,
      });
    });
    await mount(<AppRoutes />, open('?words=refund'));
    await expect(page.getByTestId(ids.noMatch)).toBeVisible();
    await expect(page).toHaveScreenshot(`meetings-nomatch-${colour}.png`, {
      animations: 'disabled',
    });
  });

  test(`screenshot: MeetingsList_${colour}_off`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubShell(page);
    await page.route('**/api/projects/p1/meetings*', (route) =>
      route.fulfill({ status: 403, json: disabledFixture }),
    );
    await mount(<AppRoutes />, open());
    await expect(page.getByTestId(meetingsTestIds.disabled)).toBeVisible();
    await expect(page.getByTestId(meetingsTestIds.slotMeetingsFilters)).toBeHidden();
    await expect(page).toHaveScreenshot(`meetings-off-${colour}.png`, { animations: 'disabled' });
  });

  test(`screenshot: MeetingsList_${colour}_searched`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubShell(page, meetingsOnShell);
    await stubMeetings(page);
    await mount(<AppRoutes />, open('?words=planning%20checkout'));
    await expect(page.getByTestId(ids.rowMark)).toHaveCount(2);
    await expect(page).toHaveScreenshot(`meetings-searched-${colour}.png`, {
      animations: 'disabled',
    });
  });

  test(`screenshot: MeetingsList_${colour}_empty`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: colour, reducedMotion: 'reduce' });
    await stubShell(page, meetingsOnShell);
    await stubMeetings(page, { items: [], total: 0, textAttendees: [] });
    await mount(<AppRoutes />, open());
    await expect(page.getByTestId(ids.docsLink)).toBeVisible();
    await expect(page).toHaveScreenshot(`meetings-empty-${colour}.png`, { animations: 'disabled' });
  });
}
