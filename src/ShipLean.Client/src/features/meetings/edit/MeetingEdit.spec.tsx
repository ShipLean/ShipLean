import { expect, test } from '@playwright/experimental-ct-react';
import type { MeetingDto, UpdateMeetingRequest } from '@shiplean/core/api/meetings';
import fixture from '../../../../../ShipLean.TestSupport/DtoFixtures/meetings/meeting-with-transcript.json' with { type: 'json' };
import { meetingsEditTestIds as ids } from '../editTestIds';
import { MeetingEditHarness } from './ct/MeetingEditHarness';
import { OVERWRITE_WARNING, CONFLICT_MESSAGE } from './MeetingTextEditor';

const meeting = fixture as MeetingDto;
const route = '**/api/meetings/SHIP-2400**';

type Page = Parameters<Parameters<typeof test>[2]>[0]['page'];

// Answers the meeting read (the transcript only when asked for) and records each read and each PATCH body.
async function stubMeeting(page: Page, patch: { status: number; body: unknown } | null = null) {
  const reads: string[] = [];
  const patches: UpdateMeetingRequest[] = [];
  await page.route(route, async (r) => {
    const request = r.request();
    if (request.method() === 'PATCH') {
      patches.push(request.postDataJSON() as UpdateMeetingRequest);
      const answer = patch ?? { status: 200, body: meeting };
      await r.fulfill({ status: answer.status, json: answer.body });
      return;
    }
    const withTranscript = request.url().includes('includeTranscript=true');
    reads.push(request.url());
    await r.fulfill({
      json: { ...meeting, transcript: withTranscript ? meeting.transcript : null },
    });
  });
  return { reads, patches };
}

const transcriptReads = (reads: string[]) =>
  reads.filter((url) => url.includes('includeTranscript'));

test('Transcript_WhenNotExpanded_ShouldNotBeFetchedUntilExpanded', async ({ mount, page }) => {
  const calls = await stubMeeting(page);
  const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);

  await expect(screen.getByTestId(ids.transcriptToggle)).toHaveText('Show transcript');
  await expect(screen.getByTestId(ids.transcriptText)).toHaveCount(0);
  expect(transcriptReads(calls.reads)).toHaveLength(0);

  await screen.getByTestId(ids.transcriptToggle).click();

  await expect(screen.getByTestId(ids.transcriptText)).toContainText('Joel Dickson: Let');
  expect(transcriptReads(calls.reads)).toHaveLength(1);
  await expect(screen.getByTestId(ids.transcriptEditedLine)).toContainText(
    'Transcript edited by Joel Dickson',
  );
});

test('Edit_WhenSaveIsPressed_ShouldShowTheExactWarningAndSendNothing', async ({ mount, page }) => {
  const calls = await stubMeeting(page);
  const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);
  await screen.getByTestId(ids.transcriptToggle).click();
  await screen.getByTestId(ids.transcriptEdit).click();
  await screen.getByTestId(ids.transcriptInput).fill('Joel Dickson: [redacted]');

  await screen.getByTestId(ids.transcriptSave).click();

  await expect(page.getByTestId(ids.warningText)).toHaveText(OVERWRITE_WARNING);
  expect(OVERWRITE_WARNING).toBe("This can't be undone. The old text is gone for good.");
  expect(calls.patches).toHaveLength(0);
});

test('Edit_WhenTheWarningIsCancelledAndTheEditorToo_ShouldLeaveTheTextUnchanged', async ({
  mount,
  page,
}) => {
  const calls = await stubMeeting(page);
  const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);
  await screen.getByTestId(ids.transcriptToggle).click();
  await screen.getByTestId(ids.transcriptEdit).click();
  await screen.getByTestId(ids.transcriptInput).fill('gone');
  await screen.getByTestId(ids.transcriptSave).click();

  await page.getByTestId(ids.warningCancel).click();
  await expect(page.getByTestId(ids.warningDialog)).toHaveCount(0);
  await screen.getByTestId(ids.transcriptCancel).click();

  await expect(screen.getByTestId(ids.transcriptText)).toContainText('Joel Dickson: Let');
  expect(calls.patches).toHaveLength(0);
});

test('Edit_WhenConfirmed_ShouldSendTheTranscriptWithTheRevision', async ({ mount, page }) => {
  const calls = await stubMeeting(page);
  const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);
  await screen.getByTestId(ids.transcriptToggle).click();
  await screen.getByTestId(ids.transcriptEdit).click();
  await screen.getByTestId(ids.transcriptInput).fill('Joel Dickson: [redacted]');
  await screen.getByTestId(ids.transcriptSave).click();

  await page.getByTestId(ids.warningConfirm).click();

  await expect(page.getByTestId(ids.warningDialog)).toHaveCount(0);
  expect(calls.patches).toEqual([
    {
      revision: 3,
      title: null,
      startedAt: null,
      durationMinutes: null,
      source: null,
      attendees: null,
      summary: null,
      transcript: 'Joel Dickson: [redacted]',
    },
  ]);
});

test('SummaryEdit_WhenConfirmed_ShouldSendTheSummaryOnly', async ({ mount, page }) => {
  const calls = await stubMeeting(page);
  const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);
  await screen.getByTestId(ids.summaryEdit).click();
  await expect(screen.getByTestId(ids.summaryInput)).toHaveValue(/vault contract/);
  await screen.getByTestId(ids.summaryInput).fill('Redacted.');
  await screen.getByTestId(ids.summarySave).click();

  await expect(page.getByTestId(ids.warningText)).toHaveText(OVERWRITE_WARNING);
  await page.getByTestId(ids.warningConfirm).click();

  await expect(page.getByTestId(ids.warningDialog)).toHaveCount(0);
  expect(calls.patches).toHaveLength(1);
  expect(calls.patches[0]).toMatchObject({ summary: 'Redacted.', transcript: null, revision: 3 });
});

test('Edit_WhenTheRevisionIsStale_ShouldSayAndReload', async ({ mount, page }) => {
  const calls = await stubMeeting(page, {
    status: 409,
    body: { error: 'stale', code: 'conflict' },
  });
  const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);
  await screen.getByTestId(ids.transcriptToggle).click();
  await screen.getByTestId(ids.transcriptEdit).click();
  await screen.getByTestId(ids.transcriptInput).fill('mine');
  await screen.getByTestId(ids.transcriptSave).click();
  const readsBefore = transcriptReads(calls.reads).length;

  await page.getByTestId(ids.warningConfirm).click();

  await expect(screen.getByTestId(ids.conflictMessage)).toHaveText(CONFLICT_MESSAGE);
  await expect(screen.getByTestId(ids.transcriptText)).toContainText('Joel Dickson: Let');
  await expect.poll(() => transcriptReads(calls.reads).length).toBeGreaterThan(readsBefore);
});

for (const scheme of ['light', 'dark'] as const) {
  for (const width of [1280, 390]) {
    test(`Warning_In${scheme}At${width}_ShouldShowTheTextAndNotScrollSideways`, async ({
      mount,
      page,
    }) => {
      await page.emulateMedia({ colorScheme: scheme });
      await page.setViewportSize({ width, height: 844 });
      await stubMeeting(page);
      const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);
      await screen.getByTestId(ids.transcriptToggle).click();
      await screen.getByTestId(ids.transcriptEdit).click();
      await screen.getByTestId(ids.transcriptSave).click();

      await expect(page.getByTestId(ids.warningText)).toBeVisible();
      await expect(page.getByTestId(ids.warningConfirm)).toBeVisible();
      const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
      );
      expect(overflow).toBeLessThanOrEqual(0);
    });
  }
}
