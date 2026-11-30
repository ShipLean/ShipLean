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
async function stubMeeting(
  page: Page,
  patch: { status: number; body: unknown } | null = null,
  transcript: string | null = meeting.transcript,
) {
  let revision = meeting.revision;
  const reads: string[] = [];
  const patches: UpdateMeetingRequest[] = [];
  await page.route('**/api/me', (r) => r.fulfill({ json: { id: 'u1', name: 'Priya Shah' } }));
  await page.route(route, async (r) => {
    const request = r.request();
    if (request.method() === 'PATCH') {
      const sent = request.postDataJSON() as UpdateMeetingRequest;
      patches.push(sent);
      const answer = patch ?? { status: 200, body: meeting };
      if (answer.status === 200 && sent.transcript !== null) transcript = sent.transcript;
      await r.fulfill({
        status: answer.status,
        json: answer.status === 200 ? { ...meeting, revision, transcript } : answer.body,
      });
      return;
    }
    const withTranscript = request.url().includes('includeTranscript=true');
    reads.push(request.url());
    await r.fulfill({
      json: { ...meeting, revision, transcript: withTranscript ? transcript : null },
    });
  });
  const changeOnServer = (next: { transcript: string; revision: number }) => {
    transcript = next.transcript;
    revision = next.revision;
  };
  return { reads, patches, changeOnServer };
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
    'Transcript edited by Joel Dickson, Tue 20 Oct, 08:30',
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
  await expect.poll(() => transcriptReads(calls.reads).length).toBeGreaterThan(readsBefore);
});

test('Edit_AfterAConflict_ShouldShowTheLatestTextAndSaveItsRevision', async ({ mount, page }) => {
  const calls = await stubMeeting(page, {
    status: 409,
    body: { error: 'stale', code: 'conflict' },
  });
  const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);
  await screen.getByTestId(ids.transcriptToggle).click();
  await screen.getByTestId(ids.transcriptEdit).click();
  await screen.getByTestId(ids.transcriptInput).fill('my stale draft');
  await screen.getByTestId(ids.transcriptSave).click();
  calls.changeOnServer({ transcript: 'their newer text', revision: meeting.revision + 1 });

  await page.getByTestId(ids.warningConfirm).click();

  await expect(screen.getByTestId(ids.conflictMessage)).toHaveText(CONFLICT_MESSAGE);
  await expect(screen.getByTestId(ids.transcriptInput)).toHaveValue('their newer text');
  await screen.getByTestId(ids.transcriptSave).click();
  await page.getByTestId(ids.warningConfirm).click();

  await expect.poll(() => calls.patches).toHaveLength(2);
  expect(calls.patches[1]).toMatchObject({
    revision: meeting.revision + 1,
    transcript: 'their newer text',
  });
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

const timestamped =
  '[00:00:04] Joel Dickson: Okay, we are recording.\n[00:00:12] Speaker 3: Sure. Call me on 07700 900 412.\n[00:01:02] Priya Shah: Rows are easier.';

test('Transcript_WhenLinesStartWithATimeAndName_ShouldShowThreeColumnsWithNonMembersMuted', async ({
  mount,
  page,
}) => {
  await stubMeeting(page, null, timestamped);
  const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);

  await screen.getByTestId(ids.transcriptToggle).click();

  await expect(screen.getByTestId(ids.transcriptRow)).toHaveCount(3);
  const speakers = screen.getByTestId(ids.transcriptSpeaker);
  await expect(speakers.nth(0)).toHaveText('Joel Dickson');
  await expect(speakers.nth(0)).not.toHaveClass(/text-ink-muted/);
  await expect(speakers.nth(1)).toHaveText('Speaker 3');
  await expect(speakers.nth(1)).toHaveClass(/text-ink-muted/);
  await expect(screen.getByTestId(ids.transcriptRow).first()).toContainText('00:00:04');
});

test('Transcript_WhenLinesDoNotStartWithATime_ShouldShowPlainText', async ({ mount, page }) => {
  await stubMeeting(page);
  const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);

  await screen.getByTestId(ids.transcriptToggle).click();

  await expect(screen.getByTestId(ids.transcriptText)).toContainText('Speaker 3: What about');
  await expect(screen.getByTestId(ids.transcriptRow)).toHaveCount(0);
});

test('RedactSelection_WhenTextIsSelected_ShouldReplaceItWithRedactedAndKeepFreeEditing', async ({
  mount,
  page,
}) => {
  await stubMeeting(page, null, timestamped);
  const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);
  await screen.getByTestId(ids.transcriptEdit).click();
  const input = screen.getByTestId(ids.transcriptInput);
  await input.evaluate((box: HTMLTextAreaElement) => {
    const from = box.value.indexOf('07700 900 412');
    box.focus();
    box.setSelectionRange(from, from + '07700 900 412'.length);
    document.dispatchEvent(new Event('selectionchange'));
  });
  await expect(screen.getByTestId(ids.selectionInfo)).toHaveText('Selected: “07700 900 412”');

  await screen.getByTestId(ids.redactSelection).click();

  await expect(input).toHaveValue(/Call me on \[redacted\]\./);
  await input.fill((await input.inputValue()) + '\n[00:02:00] Joel Dickson: Typed freely.');
  await screen.getByTestId(ids.transcriptSave).click();
  await expect(page.getByTestId(ids.warningDiff)).toContainText('07700 900 412');
});

test('Dialog_ForATranscriptChange_ShouldShowTheChangeWhatHistoryKeepsAndBackups', async ({
  mount,
  page,
}) => {
  await stubMeeting(page, null, timestamped);
  const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);
  await screen.getByTestId(ids.transcriptEdit).click();
  const input = screen.getByTestId(ids.transcriptInput);
  await input.fill((await input.inputValue()).replace('07700 900 412', '[redacted]'));
  await screen.getByTestId(ids.transcriptSave).click();

  const dialog = page.getByTestId(ids.warningDialog);
  await expect(dialog).toContainText('Overwrite the transcript?');
  await expect(page.getByTestId(ids.warningDiff).locator('del')).toHaveText('07700 900 412');
  await expect(page.getByTestId(ids.warningDiff).locator('ins')).toHaveText('[redacted]');
  await expect(page.getByTestId(ids.warningCount)).toContainText(
    '1 change in 1 line. Nobody can see or restore the text you removed: not you, not an admin, not an agent.',
  );
  await expect(dialog).toContainText(
    'Priya Shah edited the transcript and when, not what changed.',
  );
  await expect(dialog).toContainText('Older ShipLean backups keep it until they age out');
  await expect(page.getByTestId(ids.warningConfirm)).toHaveText('Overwrite transcript');
});

test('Dialog_ForASummaryChange_ShouldOfferOverwriteSummary', async ({ mount, page }) => {
  await stubMeeting(page);
  const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);
  await screen.getByTestId(ids.summaryEdit).click();
  await screen.getByTestId(ids.summaryInput).fill('Redacted.');
  await screen.getByTestId(ids.summarySave).click();

  await expect(page.getByTestId(ids.warningDialog)).toContainText('Overwrite the summary?');
  await expect(page.getByTestId(ids.warningText)).toHaveText(OVERWRITE_WARNING);
  await expect(page.getByTestId(ids.warningDiff).locator('ins')).toContainText('Redacted');
  await expect(page.getByTestId(ids.warningDialog)).toContainText(
    'Priya Shah edited the summary and when, not what changed.',
  );
  await expect(page.getByTestId(ids.warningDialog)).toContainText(
    'Older ShipLean backups keep it until they age out',
  );
  await expect(page.getByTestId(ids.warningConfirm)).toHaveText('Overwrite summary');
});

test('Save_WhenTheTranscriptWasRedacted_ShouldShowTheRedactedViewAndEditedLine', async ({
  mount,
  page,
}) => {
  await stubMeeting(page, null, timestamped);
  const screen = await mount(<MeetingEditHarness meetingKey="SHIP-2400" />);
  await screen.getByTestId(ids.transcriptToggle).click();
  await screen.getByTestId(ids.transcriptEdit).click();
  const input = screen.getByTestId(ids.transcriptInput);
  await input.fill((await input.inputValue()).replace('07700 900 412', '[redacted]'));
  await screen.getByTestId(ids.transcriptSave).click();

  await page.getByTestId(ids.warningConfirm).click();

  await expect(screen.getByTestId(ids.transcriptInput)).toHaveCount(0);
  await expect(screen.getByTestId(ids.redactedMark)).toHaveText('[redacted]');
  await expect(screen.getByTestId(ids.transcriptEditedLine)).toContainText(
    "Transcript edited by Joel Dickson, Tue 20 Oct, 08:30. The text before the edit can't be shown: it no longer exists.",
  );
});
