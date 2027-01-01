import type { AgentSessionDto } from '@shiplean/core/api/agentSessions';
import type { ProjectSummaryDto } from '@shiplean/core/api/projects';
import type {
  RitualDto,
  RitualListDto,
  RitualListItemDto,
  RitualRunDetailDto,
  RitualRunDto,
  RitualRunsDto,
} from '@shiplean/core/api/rituals';
import { ritualFixtures } from '../../../features/rituals/fixtures';

// The sample data of the Rituals mock-ups (design/screens/rituals*.png, ritual*.png): the rows, the run open under its row and
// the prompt each picture shows. The pinned wire fixtures give the shapes; the pictures need the mock-ups' own texts.

const [broken, nightly, stale] = ritualFixtures.list.rituals;

const long =
  'Check that every public docs page still matches the released API, and open a bug for each one that doesn’t';

const listItem = (
  base: RitualListItemDto,
  extra: Partial<RitualListItemDto> & Pick<RitualListItemDto, 'id' | 'name'>,
): RitualListItemDto => ({ ...base, ...extra });

const lastRun = (
  id: string,
  state: NonNullable<RitualListItemDto['lastRun']>['state'],
  text: string,
  atLabel: string,
): RitualListItemDto['lastRun'] => ({ id, state, text, atLabel });

const rows: RitualListItemDto[] = [
  { ...broken },
  listItem(nightly, {
    id: nightly.id,
    name: nightly.name,
    lastRun: lastRun(
      nightly.lastRun!.id,
      'completed',
      '3 packages behind. Opened pull request #482 with the two safe updates.',
      'Fri 02:00',
    ),
  }),
  listItem(nightly, {
    id: '0193e000-0000-7000-8000-000000000011',
    name: 'Monday backlog tidy',
    scheduleText: 'Mondays at 08:00',
    nextDueLabel: 'Mon 21 Dec 08:00',
    nextDueUtcLabel: '01:00 UTC',
    lastRun: lastRun(
      '0193e000-0000-7000-8000-000000000111',
      'failed',
      'The agent reported an error: the ShipLean MCP refused the token (401).',
      'Mon 14 Dec',
    ),
  }),
  listItem(stale, {
    id: stale.id,
    name: stale.name,
    enabled: true,
    nextDueAt: '2026-12-20T19:00:00+00:00',
    nextDueLabel: 'Mon 21 Dec 09:00',
    nextDueUtcLabel: '02:00 UTC',
    lastRun: lastRun(
      '0193e000-0000-7000-8000-000000000112',
      'completed',
      'Nothing has waited longer than 5 days.',
      'Mon 14 Dec',
    ),
  }),
  listItem(nightly, {
    id: '0193e000-0000-7000-8000-000000000012',
    name: long,
    scheduleText: 'Sundays at 06:00',
    nextDueLabel: 'Sun 27 Dec 06:00',
    nextDueUtcLabel: 'Sat 23:00 UTC',
    lastRun: lastRun(
      '0193e000-0000-7000-8000-000000000113',
      'needsInput',
      'Asks: “Is 3.2 released, or should I compare with 3.1?” New runs are skipped until it is answered.',
      'Today 06:00',
    ),
  }),
  listItem(stale, {
    id: '0193e000-0000-7000-8000-000000000013',
    name: 'Flaky test hunt',
    scheduleText: 'Every day at 04:00',
    enabled: false,
    nextDueAt: null,
    nextDueLabel: null,
    nextDueUtcLabel: null,
    lastRun: lastRun(
      '0193e000-0000-7000-8000-000000000114',
      'completed',
      'Two flaky tests fixed, one still open as SHIP-431.',
      '2 Dec',
    ),
  }),
];

/** rituals.light.png: six rituals, one on a long name, one off. */
export const ritualsList: RitualListDto = { ...ritualFixtures.list, rituals: rows };

/** The same list as a member sees it (SHIP-2807): no New ritual, no switches that change anything. */
export const ritualsListAsMember: RitualListDto = { ...ritualsList, canManage: false };

/** rituals-empty.light.png */
export const ritualsListEmpty: RitualListDto = { ...ritualFixtures.list, rituals: [] };

const blockedRun = (id: string, atLabel: string) =>
  lastRun(id, 'blocked', 'This project has no agent connection.', atLabel);

/** rituals-blocked.light.png: three rituals whose last run is blocked, and the banner. */
export const ritualsListBlocked: RitualListDto = {
  ...ritualFixtures.list,
  connectionMissing: true,
  rituals: [
    {
      ...rows[0],
      lastRun: blockedRun('0193e000-0000-7000-8000-000000000121', 'Today 10:00'),
    },
    { ...rows[1], lastRun: blockedRun('0193e000-0000-7000-8000-000000000122', 'Fri 02:00') },
    { ...rows[2], lastRun: blockedRun('0193e000-0000-7000-8000-000000000123', 'Mon 14 Dec') },
  ],
};

/** The project as the side menu lists it with Rituals on (and, for the settings picture, off). */
export const projectWithRituals = (ritualsEnabled: boolean, role: 'admin' | 'member' = 'admin') =>
  [
    {
      id: 'p1',
      key: 'SHIP',
      name: 'Storefront',
      role,
      memberCount: 5,
      isOnlyAdmin: false,
      meetingsEnabled: false,
      sprintsEnabled: true,
      designEnabled: false,
      designReviewEnabled: false,
      ritualsEnabled,
      findingsEnabled: false,
    },
  ] satisfies ProjectSummaryDto[];

// ritual.light.png: Nightly dependency check with Friday's run open.
const nightlyId = ritualFixtures.ritual.id;

export const ritualPrompt = `Check this repository for outdated and vulnerable packages.

1. List every package that is behind, with its current and latest version.
2. For patch and minor updates, make one branch, update them, run the tests and open a pull request.
3. Don't update a major version. Create a story in ShipLean for it, with the breaking changes from its release notes.

Finish with one sentence that says how many packages are behind and what you opened.`;

export const nightlyRitual: RitualDto = { ...ritualFixtures.ritual, prompt: ritualPrompt };

const run = (
  n: number,
  state: RitualRunDto['state'],
  dueLabel: string,
  text: string,
  startedByLabel: string,
  tookLabel: string | null,
  extra: Partial<RitualRunDto> = {},
): RitualRunDto => ({
  id: `0193e000-0000-7000-8000-00000000020${n}`,
  state,
  reason: null,
  dueLabel,
  text,
  trigger: 'schedule',
  startedByLabel,
  tookLabel,
  unseen: false,
  ...extra,
});

const closing =
  '3 packages are behind. I opened pull request #482 with the two safe updates, and SHIP-432 covers the React Router 8 upgrade.';

export const fridayRun = run(1, 'completed', 'Fri 18 Dec 02:00', closing, 'Schedule', '14 min');

export const nightlyRuns: RitualRunsDto = {
  runs: [
    fridayRun,
    run(2, 'completed', 'Thu 17 Dec 15:20', 'Nothing is behind.', 'Priya, Run now', '6 min', {
      trigger: 'manual',
    }),
    run(
      3,
      'skipped',
      'Thu 17 Dec 02:00',
      'ShipLean was down until 09:10, past the 6-hour limit for a late start.',
      'Schedule',
      null,
      { reason: 'missed' },
    ),
    run(
      4,
      'completed',
      'Wed 16 Dec 02:00',
      '1 package is behind, a major version. SHIP-419 covers it.',
      'Schedule',
      '9 min',
    ),
    run(
      5,
      'failed',
      'Tue 15 Dec 02:00',
      'The agent connection didn’t take the job: 503 Service Unavailable.',
      'Schedule',
      null,
    ),
    run(
      6,
      'completed',
      'Mon 14 Dec 02:00',
      'ShipLean was down at 02:00, so this run started late. Nothing is behind.',
      'Schedule, at 05:40',
      '7 min',
    ),
  ],
  nextBefore: null,
};

const activity = (n: number, body: string, createdLabel: string) => ({
  id: `0000000f-0000-4000-8001-00000000030${n}`,
  type: 'response' as const,
  body,
  action: null,
  parameter: null,
  result: null,
  ephemeral: false,
  signal: null,
  createdAt: '2026-12-17T19:02:00+00:00',
  createdLabel,
});

const baseSession = ritualFixtures.run.session!;

const fridaySession: AgentSessionDto = {
  ...baseSession,
  id: '1e3f5a7c-9d02-4b46-8e68-0a2c4e6f8b20',
  state: 'completed',
  live: false,
  startedLabel: 'Fri 02:00',
  lastActivityLabel: '02:13',
  endedLabel: '02:14',
  urls: [
    { label: 'Pull request #482', url: 'https://example.com/pull/482' },
    { label: 'Agent’s page', url: 'https://example.com/agent/1' },
  ],
  activities: [
    activity(1, 'Listed 214 packages, 3 are behind', '02:02'),
    activity(2, 'Updated Npgsql and Markdig, ran the tests', '02:11'),
    activity(3, 'Created story SHIP-432 for React Router 8', '02:13'),
  ],
  endReason: 'completed',
  endText: 'The agent finished.',
};

export const fridayDetail: RitualRunDetailDto = {
  run: fridayRun,
  question: null,
  closingMessage: closing,
  nextDueLabel: null,
  actsAsName: 'Priya Shah',
  session: fridaySession,
};

export const nightlyRitualId = nightlyId;

// ritual-run-question.light.png: the docs ritual with its run waiting for an answer.
const QUESTION = 'Is 3.2 released, or should I compare the docs with 3.1?';
export const docsRitualId = rows[4].id;

export const docsRitual: RitualDto = {
  ...ritualFixtures.ritual,
  id: docsRitualId,
  name: long,
  scheduleText: 'Sundays at 06:00',
  cron: '0 23 * * 6',
  nextRuns: [
    { at: '2026-12-26T23:00:00+00:00', label: 'Sun 27 Dec 06:00', utcLabel: '26 Dec 23:00 UTC' },
  ],
  runCount: 1,
  firstRunLabel: '20 Dec',
};

const waitingRun: RitualRunDto = run(
  7,
  'needsInput',
  'Sun 20 Dec 06:00',
  QUESTION,
  'Schedule',
  null,
);

export const docsRuns: RitualRunsDto = { runs: [waitingRun], nextBefore: null };

export const waitingDetail: RitualRunDetailDto = {
  run: waitingRun,
  question: QUESTION,
  closingMessage: null,
  nextDueLabel: 'Sun 27 Dec 06:00',
  actsAsName: 'Priya Shah',
  session: {
    ...baseSession,
    id: '1e3f5a7c-9d02-4b46-8e68-0a2c4e6f8b21',
    state: 'inputRequired',
    live: true,
    startedLabel: 'today 06:00',
    lastActivityLabel: '06:09',
    endedLabel: null,
    activities: [
      {
        ...activity(4, QUESTION, '06:09'),
        type: 'elicitation',
      },
    ],
  },
};

// A ritual nobody has run yet (SHIP-2807).
export const noRunsRitual: RitualDto = {
  ...nightlyRitual,
  runCount: 0,
  firstRunLabel: null,
};
export const noRuns: RitualRunsDto = { runs: [], nextBefore: null };
