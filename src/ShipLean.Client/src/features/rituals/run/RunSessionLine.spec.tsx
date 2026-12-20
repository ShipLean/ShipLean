import { expect, test } from '@playwright/experimental-ct-react';
import type { RitualRunDetailDto } from '@shiplean/core/api/rituals';
import { ritualsTestIds as ids } from '../testIds';
import { RitualRunHarness } from './ct/RitualRunHarness';
import {
  QUESTION,
  answerPrompt,
  elicitation,
  runDetails,
  waitingWith,
  withSession,
} from './ct/runFixtures';
import { stubRun } from './ct/stubRun';

// The line beside the run's state chip (design/screens/ritual.light.png, ritual-run-question.light.png), word for word. A run that
// waits says since when it waits, and an answer doesn't change that: the server doesn't move the last activity when it takes one.
// A run that works says when it last did something, and one that ended says when, and as whom it ran.
const route = { hooksConfig: { route: '/p/SHIP/rituals/r?run=1' } };

const labels = { startedLabel: 'Sun 06:00', lastActivityLabel: '06:09' };

const cases: Array<{ name: string; detail: RitualRunDetailDto; line: string }> = [
  {
    name: 'WhenTheRunWaitsForAnAnswer',
    detail: withSession(runDetails.needsInput, labels),
    line: 'Started Sun 06:00 · waiting since 06:09',
  },
  {
    name: 'WhenTheAnswerWasSentAndNotPickedUp',
    detail: withSession(
      waitingWith([elicitation(1, QUESTION), answerPrompt(2, 'Use 3.1.')]),
      labels,
    ),
    line: 'Started Sun 06:00 · waiting since 06:09',
  },
  {
    name: 'WhenTheRunWorks',
    detail: withSession(runDetails.working, labels),
    line: 'Started Sun 06:00 · last activity 06:09 · as Priya Shah',
  },
  {
    name: 'WhenTheRunEnded',
    detail: withSession(runDetails.completed, { ...labels, endedLabel: '06:14' }),
    line: 'Started Sun 06:00 · ended 06:14 · as Priya Shah',
  },
];

for (const { name, detail, line } of cases) {
  test(`RitualRunPanel_${name}_ShouldSayTheLineBesideTheChip`, async ({ mount, page }) => {
    await page.setViewportSize({ width: 1280, height: 720 });
    await stubRun(page, detail);
    await mount(<RitualRunHarness canManage />, route);

    await expect(page.getByTestId(ids.runSession)).toHaveText(line);
  });
}
