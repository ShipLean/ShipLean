import { expect, test } from '@playwright/experimental-ct-react';
import type { ProjectSummaryDto } from '@shiplean/core/api/projects';
import disabledFixture from '../../../../ShipLean.TestSupport/DtoFixtures/meetings/meetings-disabled-error.json' with { type: 'json' };
import { AppRoutes } from '../../AppRoutes';
import { stubShell } from '../../pages/screenshots/shellStub';
import { pagesTestIds } from '../pages/testIds';
import { ShellHarness } from '../shell/ct/ShellHarness';
import { bug, story } from '../workItem/ct/fixtures';
import { stubApi } from '../workItem/ct/stubApi';
import { attachment, stubSide } from '../workItem/ct/stubSide';
import { priya } from '../workItem/ct/fixtures';
import { shellTestIds } from '../shell/testIds';
import { inspectionMetricsTestIds } from '../inspectionMetrics/testIds';
import { workItemTestIds as itemIds } from '../workItem/testIds';
import { MEETINGS_DISABLED_MESSAGE } from './meetingsDisabledMessage';
import { MeetingReuseHarness } from './ct/MeetingReuseHarness';
import { meetingsTestIds as ids } from './testIds';
import { meetingsLinksTestIds } from './linksTestIds';

const summary = (meetingsEnabled: boolean): ProjectSummaryDto => ({
  id: 'p1',
  key: 'SHIP',
  name: 'Storefront',
  role: 'admin',
  memberCount: 5,
  isOnlyAdmin: false,
  meetingsEnabled,
  sprintsEnabled: true,
  designEnabled: false,
  designReviewEnabled: false,
  ritualsEnabled: false,
  findingsEnabled: false,
});

const listSlots = [ids.slotMeetingsFilters, ids.slotMeetingsList];
const meetingSlots = [
  ids.slotMeetingHeader,
  ids.slotMeetingSummary,
  ids.slotMeetingSummaryEditor,
  ids.slotMeetingAttendees,
  ids.slotMeetingLinksPanel,
  ids.slotMeetingAttachments,
  ids.slotMeetingTranscript,
  meetingsLinksTestIds.slotMeetingDiscussion,
  ids.slotMeetingHistory,
];

test('SideMenu_WhenProjectHasMeetingsOn_ShouldShowMeetingsAndLightItOnTheList', async ({
  mount,
  page,
}) => {
  await stubShell(page, { projects: [summary(true)] });
  await mount(<ShellHarness />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/meetings' } });

  const item = page.getByTestId(ids.menuItem);
  await expect(item).toHaveText('Meetings');
  // The speech bubble of the mock-up, an svg (not a text glyph like the other items).
  await expect(item.locator('svg')).toHaveCount(1);
  await expect(item).toHaveAttribute('href', '/p/SHIP/meetings');
  await expect(item).toHaveAttribute('aria-current', 'page');
});

test('SideMenu_WhenProjectHasMeetingsOn_ShouldPlaceMeetingsAfterRetrospectivesAndBeforeInspection', async ({
  mount,
  page,
}) => {
  await stubShell(page, { projects: [summary(true)] });
  await mount(<ShellHarness />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/backlogs/stories' },
  });

  const y = async (testId: string) => (await page.getByTestId(testId).boundingBox())!.y;
  const retros = await y(shellTestIds.navRetrospectives);
  const meetings = await y(ids.menuItem);
  const inspection = await y(inspectionMetricsTestIds.menuItem);
  expect(meetings).toBeGreaterThan(retros);
  expect(inspection).toBeGreaterThan(meetings);
});

test('SideMenu_WhenProjectHasMeetingsOff_ShouldNotShowMeetings', async ({ mount, page }) => {
  await stubShell(page, { projects: [summary(false)] });
  await mount(<ShellHarness />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/backlogs/stories' },
  });

  await expect(page.getByTestId('shell-nav-backlogs')).toBeVisible();
  await expect(page.getByTestId(ids.menuItem)).toHaveCount(0);
});

test('MeetingsPage_WhenTheApiRefusesWithMeetingsDisabled_ShouldShowTheMessageAndEverySlot', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await page.route('**/api/projects/p1/meetings*', (route) =>
    route.fulfill({
      status: 403,
      contentType: 'application/json',
      body: JSON.stringify(disabledFixture),
    }),
  );
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/p/SHIP/meetings' } });

  await expect(page.getByTestId(ids.meetingsPage)).toBeVisible();
  await expect(page.getByTestId(ids.disabled)).toContainText(MEETINGS_DISABLED_MESSAGE);
  for (const slot of listSlots) await expect(page.getByTestId(slot)).toBeAttached();
});

test('MeetingPage_WhenTheApiRefusesWithMeetingsDisabled_ShouldShowTheMessageAndEverySlot', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  await page.route('**/api/meetings/SHIP-2400*', (route) =>
    route.fulfill({
      status: 403,
      contentType: 'application/json',
      body: JSON.stringify(disabledFixture),
    }),
  );
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/meetings/SHIP-2400' },
  });

  await expect(page.getByTestId(ids.disabled)).toContainText(MEETINGS_DISABLED_MESSAGE);
  for (const slot of meetingSlots) await expect(page.getByTestId(slot)).toBeAttached();
});

test('MeetingPage_WhenTheKeyIsUnknown_ShouldShowNotFoundAndEverySlot', async ({ mount, page }) => {
  await stubShell(page);
  await page.route('**/api/meetings/SHIP-9999*', (route) =>
    route.fulfill({
      status: 404,
      contentType: 'application/json',
      body: JSON.stringify({ error: 'Meeting not found.', code: 'not_found' }),
    }),
  );
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/meetings/SHIP-9999' },
  });

  await expect(page.getByTestId(pagesTestIds.notFound)).toBeVisible();
  await expect(page.getByTestId(ids.disabled)).toHaveCount(0);
  for (const slot of meetingSlots) await expect(page.getByTestId(slot)).toBeAttached();
});

test('WorkItemPage_WhenTheKeyIsAMeeting_ShouldRedirectToTheMeetingPageWithoutAForm', async ({
  mount,
  page,
}) => {
  await stubShell(page);
  const meeting = { ...bug, key: 'SHIP-2400', type: { id: 'meeting', name: 'Meeting' } } as const;
  await page.route('**/api/projects/p1/work-items/by-key/SHIP-2400', (route) =>
    route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(meeting) }),
  );
  await page.route('**/api/meetings/SHIP-2400*', (route) =>
    route.fulfill({
      status: 404,
      contentType: 'application/json',
      body: JSON.stringify({ error: 'Meeting not found.', code: 'not_found' }),
    }),
  );
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/p/SHIP/items/SHIP-2400' },
  });

  await expect(page.getByTestId(ids.meetingPage)).toBeVisible();
  await expect(page.getByTestId(pagesTestIds.workItemPage)).toHaveCount(0);
});

test('LinksAndAttachments_WhenMountedForAMeetingKey_ShouldListLinksAndAttachments', async ({
  mount,
  page,
}) => {
  const meeting = {
    ...story,
    key: 'SHIP-2400',
    title: 'Sprint 24 planning',
    type: { id: 'meeting', name: 'Meeting' },
  } as const;
  await stubApi(page, meeting as never);
  await stubSide(page, priya, [attachment('a1', 'recording-notes.pdf', priya)], []);
  await mount(
    <MeetingReuseHarness
      itemKey="SHIP-2400"
      initialLinks={[
        {
          uid: 'l1',
          id: 'l1',
          type: 'related',
          workItemId: 'w144',
          key: 'SHIP-144',
          title: 'Saved cards list',
          url: null,
          card: null,
          autoLinked: null,
        },
      ]}
    />,
    { hooksConfig: { fullWindow: true, route: '/p/SHIP/meetings/SHIP-2400' } },
  );

  await expect(page.getByTestId(itemIds.linksCount)).toHaveText('1');
  await expect(page.getByTestId(itemIds.linkRow)).toContainText('SHIP-144');
  await expect(page.getByTestId(itemIds.attachmentsCount)).toHaveText('1');
  await page.getByTestId(itemIds.linkAdd).click();
  await expect(page.getByTestId(itemIds.linkForm)).toBeVisible();
});
