import { expect, test } from '@playwright/experimental-ct-react';
import type { MeetingDto } from '@shiplean/core/api/meetings';
import fixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-with-transcript.json' with { type: 'json' };
import withoutExtras from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-without-transcript.json' with { type: 'json' };
import { meetingsTestIds } from '../testIds';
import { meetingsViewTestIds as ids } from '../viewTestIds';
import { MeetingHeaderHarness } from '../ct/MeetingHeaderHarness';
import { CONFLICT_MESSAGE } from '../edit/MeetingTextEditor';

const meeting = fixture as MeetingDto;

async function serve(page: import('playwright').Page, dto: MeetingDto) {
  await page.route('**/api/meetings/SHIP-2400*', (route) => route.fulfill({ json: dto }));
}

test('MeetingHeader_WhenAnAgentAddedIt_ShouldReadLikeTheMockUp', async ({ mount, page }) => {
  await serve(page, meeting);
  await mount(<MeetingHeaderHarness />);

  await expect(page.getByTestId(ids.headerDate)).toHaveText('Mon 19 Oct 2026');
  await expect(page.getByTestId(ids.headerTime)).toHaveText(', 09:10–09:55');
  await expect(page.getByTestId(ids.headerDuration)).toHaveText('45 min');
  await expect(page.getByTestId(ids.headerSource)).toHaveText('Plaud');
  await expect(page.getByTestId(ids.headerAdded)).toHaveText(
    'Added by Claude Code (claude.ai) through add_meeting, Mon 19 Oct, 10:02',
  );
  await expect(page.getByTestId(ids.headerAddedVia)).toHaveText('add_meeting');
});

test('MeetingHeader_WhenItHasAnExternalId_ShouldShowItAfterTheSource', async ({ mount, page }) => {
  await serve(page, { ...meeting, externalId: 'rec-41b9e0' });
  await mount(<MeetingHeaderHarness />);

  await expect(page.getByTestId(ids.headerExternalId)).toHaveText('rec-41b9e0');
  await expect(page.getByTestId(ids.headerExternalId)).toHaveAttribute(
    'title',
    'External ID: rec-41b9e0',
  );
});

test('MeetingHeader_WhenThePlaudRecordingHasALink_ShouldOpenItInANewTab', async ({
  mount,
  page,
}) => {
  await serve(page, {
    ...meeting,
    externalId: 'f_01a2c4',
    externalUrl: 'https://web.plaud.ai/file/01a2c4',
  });
  await mount(<MeetingHeaderHarness />);

  const link = page.getByTestId(ids.headerExternalLink);
  await expect(link).toHaveText('Open in Plaud ↗');
  await expect(link).toHaveAttribute('href', 'https://web.plaud.ai/file/01a2c4');
  await expect(link).toHaveAttribute('target', '_blank');
  await expect(link).toHaveAttribute('rel', 'noopener noreferrer');
});

test('MeetingHeader_WhenTheScribeWorksRecordingHasALink_ShouldOpenItInANewTab', async ({
  mount,
  page,
}) => {
  await serve(page, {
    ...meeting,
    source: 'scribeworks',
    externalId: '20923e06-930b-4d5a-a734-02f59c1672d0',
    externalUrl: 'https://scribeworks.example.com/recordings/20923e06-930b-4d5a-a734-02f59c1672d0',
  });
  await mount(<MeetingHeaderHarness />);

  const link = page.getByTestId(ids.headerExternalLink);
  await expect(page.getByTestId(ids.headerSource)).toHaveText('ScribeWorks');
  await expect(link).toHaveText('Open in ScribeWorks ↗');
  await expect(link).toHaveAttribute(
    'href',
    'https://scribeworks.example.com/recordings/20923e06-930b-4d5a-a734-02f59c1672d0',
  );
  await expect(link).toHaveAttribute('target', '_blank');
});

test('MeetingHeader_WhenTheSourceHasNoLink_ShouldShowTheIdWithoutOne', async ({ mount, page }) => {
  await serve(page, { ...meeting, source: 'other', externalId: 'rec-41b9e0', externalUrl: null });
  await mount(<MeetingHeaderHarness />);

  await expect(page.getByTestId(ids.headerSource)).toHaveText('Other');
  await expect(page.getByTestId(ids.headerExternalId)).toHaveText('rec-41b9e0');
  await expect(page.getByTestId(ids.headerExternalLink)).toHaveCount(0);
});

test('MeetingHeader_WhenTheSourceIsCleared_ShouldSendAnEmptySource', async ({ mount, page }) => {
  const calls = await serveEditable(page);
  await mount(<MeetingHeaderHarness />);

  await page.getByTestId(ids.headerEdit).click();
  await page.getByTestId(ids.detailsSource).selectOption('');
  await page.getByTestId(ids.detailsSave).click();

  await expect(page.getByTestId(ids.detailsDialog)).toHaveCount(0);
  expect(calls.patches).toEqual([
    expect.objectContaining({ source: '', externalId: null, title: null }),
  ]);
});

test('MeetingHeader_WhenItHasNoExternalId_ShouldShowNone', async ({ mount, page }) => {
  await serve(page, meeting);
  await mount(<MeetingHeaderHarness />);

  await expect(page.getByTestId(ids.headerSource)).toHaveText('Plaud');
  await expect(page.getByTestId(ids.headerExternalId)).toHaveCount(0);
});

test('MeetingHeader_WhenAPersonAddedIt_ShouldOmitTheTool', async ({ mount, page }) => {
  await serve(page, { ...(withoutExtras as MeetingDto), key: 'SHIP-2400' });
  await mount(<MeetingHeaderHarness />);

  await expect(page.getByTestId(ids.headerTime)).toHaveText(', 14:00');
  await expect(page.getByTestId(ids.headerAdded)).toHaveText(
    'Added by Joel Dickson, Wed 21 Oct, 14:30',
  );
  await expect(page.getByTestId(ids.headerAddedVia)).toHaveCount(0);
  await expect(page.getByTestId(ids.headerDuration)).toHaveCount(0);
});

// Serves GET and records each PATCH body; `patch` answers it (a saved meeting by default).
async function serveEditable(
  page: import('playwright').Page,
  patch: { status: number; json: unknown } = { status: 200, json: meeting },
) {
  const patches: Record<string, unknown>[] = [];
  let reads = 0;
  await page.route('**/api/meetings/SHIP-2400*', (route) => {
    if (route.request().method() === 'PATCH') {
      patches.push(route.request().postDataJSON() as Record<string, unknown>);
      return route.fulfill(patch);
    }
    reads += 1;
    return route.fulfill({ json: meeting });
  });
  return { patches, reads: () => reads };
}

test('MeetingHeader_WhenLoaded_ShouldLinkBackToTheMeetingsAndShowTheTypeBadge', async ({
  mount,
  page,
}) => {
  await serve(page, meeting);
  await mount(<MeetingHeaderHarness />);

  await expect(page.getByTestId(ids.headerBack)).toHaveText('← Meetings');
  await expect(page.getByTestId(ids.headerBack)).toHaveAttribute('href', '/p/SHIP/meetings');
  const badge = page.getByTestId(meetingsTestIds.slotMeetingHeader).getByTestId('type-icon');
  await expect(badge).toHaveText('M');
  await expect(badge).toHaveAttribute('data-type', 'meeting');
  await expect(page.getByTestId(ids.headerEdit)).toHaveText('Edit details');
  await expect(page.getByTestId(ids.headerCopy)).toHaveText('Copy link');
});

test('MeetingHeader_WhenCopyLinkIsPressed_ShouldCopyTheMeetingAddressAndSayWhenDone', async ({
  mount,
  page,
  context,
}) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  await serve(page, meeting);
  await mount(<MeetingHeaderHarness />);

  await page.getByTestId(ids.headerCopy).click();

  await expect(page.getByText('Copied a link to SHIP-2400')).toBeVisible();
  const copied = await page.evaluate(() => navigator.clipboard.readText());
  expect(copied).toBe(new URL('/p/SHIP/meetings/SHIP-2400', page.url()).href);
});

test('MeetingHeader_WhenTheClipboardRefuses_ShouldSayTheLinkCouldNotBeCopied', async ({
  mount,
  page,
}) => {
  await serve(page, meeting);
  await mount(<MeetingHeaderHarness />);
  await page.evaluate(() => {
    Object.defineProperty(navigator, 'clipboard', {
      configurable: true,
      value: { writeText: () => Promise.reject(new Error('denied')) },
    });
  });

  await page.getByTestId(ids.headerCopy).click();

  await expect(page.getByText('Could not copy the link')).toBeVisible();
  await expect(page.getByText('Copied a link to SHIP-2400')).toHaveCount(0);
});

test('MeetingHeader_WhenEditDetailsIsSaved_ShouldSendTheRevisionAndTheLocalStartAndClose', async ({
  mount,
  page,
}) => {
  const calls = await serveEditable(page);
  await mount(<MeetingHeaderHarness />);

  await page.getByTestId(ids.headerEdit).click();
  await expect(page.getByTestId(ids.detailsTitle)).toHaveValue('Sprint 24 planning');
  await expect(page.getByTestId(ids.detailsDate)).toHaveValue('2026-10-19');
  await expect(page.getByTestId(ids.detailsTime)).toHaveValue('09:10');
  await expect(page.getByTestId(ids.detailsDuration)).toHaveValue('45');
  await expect(page.getByTestId(ids.detailsSource)).toHaveValue('plaud');
  await page.getByTestId(ids.detailsTitle).fill('Sprint 24 kickoff');
  await page.getByTestId(ids.detailsDate).fill('2026-10-20');
  await page.getByTestId(ids.detailsTime).fill('10:30');
  await page.getByTestId(ids.detailsDuration).fill('60');
  await page.getByTestId(ids.detailsSource).selectOption('other');
  await page.getByTestId(ids.detailsSave).click();

  await expect(page.getByTestId(ids.detailsDialog)).toHaveCount(0);
  expect(calls.patches).toEqual([
    {
      revision: 3,
      title: 'Sprint 24 kickoff',
      startedAt: null,
      startedLocalDate: '2026-10-20',
      startedLocalTime: '10:30',
      durationMinutes: 60,
      source: 'other',
      externalId: null,
      summary: null,
      transcript: null,
      attendees: null,
    },
  ]);
});

test('MeetingHeader_WhenTheRevisionIsStale_ShouldSayAndReloadAndKeepTheDialogOpen', async ({
  mount,
  page,
}) => {
  const calls = await serveEditable(page, {
    status: 409,
    json: { error: 'stale', code: 'conflict' },
  });
  await mount(<MeetingHeaderHarness />);
  await page.getByTestId(ids.headerEdit).click();
  await page.getByTestId(ids.detailsTitle).fill('Mine');
  const readsBefore = calls.reads();

  await page.getByTestId(ids.detailsSave).click();

  await expect(page.getByTestId(ids.detailsConflict)).toHaveText(CONFLICT_MESSAGE);
  await expect(page.getByTestId(ids.detailsDialog)).toBeVisible();
  await expect.poll(() => calls.reads()).toBeGreaterThan(readsBefore);
});

test('MeetingHeader_WhenTheExternalIdIsEdited_ShouldSendOnlyIt', async ({ mount, page }) => {
  const calls = await serveEditable(page);
  await mount(<MeetingHeaderHarness />);
  await page.getByTestId(ids.headerEdit).click();
  await expect(page.getByTestId(ids.detailsExternalId)).toHaveValue('');

  await page.getByTestId(ids.detailsExternalId).fill('  rec-41b9e0 ');
  await page.getByTestId(ids.detailsSave).click();

  await expect(page.getByTestId(ids.detailsDialog)).toHaveCount(0);
  expect(calls.patches).toEqual([
    {
      revision: 3,
      title: null,
      startedAt: null,
      startedLocalDate: null,
      startedLocalTime: null,
      durationMinutes: null,
      source: null,
      externalId: 'rec-41b9e0',
      summary: null,
      transcript: null,
      attendees: null,
    },
  ]);
});

test('MeetingHeader_WhenTheExternalIdIsTaken_ShouldShowTheRefusalAndKeepTheDialogOpen', async ({
  mount,
  page,
}) => {
  await serveEditable(page, {
    status: 409,
    json: {
      error: 'SHIP-2398 already has the external ID rec-41b9e0.',
      code: 'external_id_taken',
      field: 'externalId',
    },
  });
  await mount(<MeetingHeaderHarness />);
  await page.getByTestId(ids.headerEdit).click();
  await page.getByTestId(ids.detailsExternalId).fill('rec-41b9e0');

  await page.getByTestId(ids.detailsSave).click();

  await expect(page.getByTestId(ids.detailsError)).toHaveText(
    'SHIP-2398 already has the external ID rec-41b9e0.',
  );
  await expect(page.getByTestId(ids.detailsConflict)).toHaveCount(0);
  await expect(page.getByTestId(ids.detailsDialog)).toBeVisible();
});

test('MeetingHeader_WhenOnlyTheTitleChanged_ShouldSendNoStartFields', async ({ mount, page }) => {
  const calls = await serveEditable(page);
  await mount(<MeetingHeaderHarness />);
  await page.getByTestId(ids.headerEdit).click();
  await page.getByTestId(ids.detailsTitle).fill('Sprint 24 kickoff');

  await page.getByTestId(ids.detailsSave).click();

  await expect(page.getByTestId(ids.detailsDialog)).toHaveCount(0);
  expect(calls.patches).toEqual([
    {
      revision: 3,
      title: 'Sprint 24 kickoff',
      startedAt: null,
      startedLocalDate: null,
      startedLocalTime: null,
      durationMinutes: null,
      source: null,
      externalId: null,
      summary: null,
      transcript: null,
      attendees: null,
    },
  ]);
});

test('MeetingHeader_WhenNothingChanged_ShouldCloseWithoutARequest', async ({ mount, page }) => {
  const calls = await serveEditable(page);
  await mount(<MeetingHeaderHarness />);
  await page.getByTestId(ids.headerEdit).click();

  await page.getByTestId(ids.detailsSave).click();

  await expect(page.getByTestId(ids.detailsDialog)).toHaveCount(0);
  expect(calls.patches).toHaveLength(0);
});

test('MeetingHeader_WhenTheMeetingIsRefetchedUnderTheDialog_ShouldSaveAtTheOpenedRevisionAndGetAConflict', async ({
  mount,
  page,
}) => {
  let served: MeetingDto = meeting;
  const patches: Record<string, unknown>[] = [];
  await page.route('**/api/meetings/SHIP-2400*', (route) => {
    if (route.request().method() === 'PATCH') {
      const body = route.request().postDataJSON() as { revision: number };
      patches.push(body);
      return body.revision === served.revision
        ? route.fulfill({ json: served })
        : route.fulfill({ status: 409, json: { error: 'stale', code: 'conflict' } });
    }
    return route.fulfill({ json: served });
  });
  await mount(<MeetingHeaderHarness />);
  await page.getByTestId(ids.headerEdit).click();
  await page.getByTestId(ids.detailsTitle).fill('Mine');

  served = { ...meeting, title: 'Theirs', revision: meeting.revision + 1 };
  await page.evaluate(() => window.dispatchEvent(new Event('visibilitychange')));
  await expect(page.getByTestId(ids.headerTitle)).toHaveText('Theirs');
  await page.getByTestId(ids.detailsSave).click();

  expect(patches).toHaveLength(1);
  expect(patches[0]?.revision).toBe(meeting.revision);
  await expect(page.getByTestId(ids.detailsConflict)).toHaveText(CONFLICT_MESSAGE);
  await expect(page.getByTestId(ids.detailsTitle)).toHaveValue('Theirs');
});

test('MeetingHeader_WhenEditDetailsIsCancelled_ShouldCloseWithoutSaving', async ({
  mount,
  page,
}) => {
  const calls = await serveEditable(page);
  await mount(<MeetingHeaderHarness />);
  await page.getByTestId(ids.headerEdit).click();
  await page.getByTestId(ids.detailsTitle).fill('Never saved');

  await page.getByTestId(ids.detailsCancel).click();

  await expect(page.getByTestId(ids.detailsDialog)).toHaveCount(0);
  await expect(page.getByTestId(ids.headerTitle)).toHaveText('Sprint 24 planning');
  expect(calls.patches).toHaveLength(0);
});

test('MeetingHeader_WhenTheTitleIsEmptied_ShouldNotAllowSaving', async ({ mount, page }) => {
  await serveEditable(page);
  await mount(<MeetingHeaderHarness />);
  await page.getByTestId(ids.headerEdit).click();

  await page.getByTestId(ids.detailsTitle).fill('  ');

  await expect(page.getByTestId(ids.detailsSave)).toBeDisabled();
});

for (const theme of ['light', 'dark'] as const) {
  test(`screenshot: MeetingHeader_${theme}_desktop`, async ({ mount, page }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await serve(page, meeting);
    await mount(<MeetingHeaderHarness />);
    await expect(page.getByTestId(ids.headerAdded)).toBeVisible();
    await expect(page).toHaveScreenshot(`meeting-header-${theme}-desktop.png`);
  });
}

for (const theme of ['light', 'dark'] as const) {
  test.describe(`at 390 wide, ${theme}`, () => {
    test.use({ viewport: { width: 390, height: 844 } });

    test(`MeetingHeader_At390Wide_ShouldNotScrollSideways_${theme}`, async ({ mount, page }) => {
      await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
      await serve(page, meeting);
      await mount(<MeetingHeaderHarness />);
      await expect(page.getByTestId(ids.headerAdded)).toBeVisible();

      const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - window.innerWidth,
      );
      expect(overflow).toBeLessThanOrEqual(0);
    });

    test(`MeetingHeader_At390Wide_ShouldKeepActionsReachableAtATouchTargetAndHideTheBackLink_${theme}`, async ({
      mount,
      page,
    }) => {
      await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
      await serveEditable(page);
      await mount(<MeetingHeaderHarness />);

      await expect(page.getByTestId(ids.headerBack)).toBeHidden();
      for (const id of [ids.headerEdit, ids.headerCopy]) {
        const box = await page.getByTestId(id).boundingBox();
        expect(box?.height).toBeGreaterThanOrEqual(32);
        expect((box?.x ?? 0) + (box?.width ?? 0)).toBeLessThanOrEqual(390);
      }
      await page.getByTestId(ids.headerEdit).click();
      await expect(page.getByTestId(ids.detailsDialog)).toBeVisible();
      const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - window.innerWidth,
      );
      expect(overflow).toBeLessThanOrEqual(0);
    });

    test(`screenshot: MeetingHeader_${theme}_390`, async ({ mount, page }) => {
      await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
      await serve(page, meeting);
      await mount(<MeetingHeaderHarness />);
      await expect(page.getByTestId(ids.headerAdded)).toBeVisible();
      await expect(page).toHaveScreenshot(`meeting-header-${theme}-390.png`);
    });
  });
}
