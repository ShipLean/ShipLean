import type { AgentActivityDto, AgentSessionDto } from '@shiplean/core/api/agentSessions';
import type {
  RitualRunDetailDto,
  RitualRunReason,
  RitualRunState,
} from '@shiplean/core/api/rituals';
import { ritualFixtures } from '../../fixtures';

export const RITUAL_ID = ritualFixtures.ritual.id;
export const RUN_ID = ritualFixtures.run.run.id;

const waiting = ritualFixtures.run;
if (waiting.session === null) throw new Error('ritual-run.json holds a session');
const waitingSession: AgentSessionDto = waiting.session;

export const activity = (
  id: number,
  body: string,
  extra: Partial<AgentActivityDto> = {},
): AgentActivityDto => ({
  id: `0000000f-0000-4000-8001-${String(id).padStart(12, '0')}`,
  type: 'response',
  body,
  action: null,
  parameter: null,
  result: null,
  ephemeral: false,
  signal: null,
  createdAt: '2026-12-19T23:06:00+00:00',
  createdLabel: '02:02',
  ...extra,
});

const session = (extra: Partial<AgentSessionDto>): AgentSessionDto => ({
  ...waitingSession,
  state: 'working',
  live: true,
  stopRequested: false,
  endedLabel: null,
  activities: [],
  endReason: null,
  endText: null,
  endDetail: null,
  ...extra,
});

/** The question the waiting run asks, as its elicitation activity says it. */
export const QUESTION = waiting.question ?? '';

const withState = (
  state: RitualRunState,
  text: string,
  extra: Partial<RitualRunDetailDto>,
  reason: RitualRunReason | null = null,
): RitualRunDetailDto => ({
  ...waiting,
  question: null,
  closingMessage: null,
  nextDueLabel: null,
  ...extra,
  run: { ...waiting.run, state, reason, text, tookLabel: null },
});

export const runDetails: Record<RitualRunState, RitualRunDetailDto> = {
  starting: withState('starting', 'Waiting for agent-relay', {
    session: session({ state: 'submitted', endedLabel: null }),
  }),
  working: withState('working', 'Checking 412 links', {
    session: session({
      activities: [activity(1, 'Listed 214 packages, 3 are behind')],
    }),
  }),
  needsInput: waiting,
  completed: withState('completed', 'Nothing is behind.', {
    closingMessage: 'Nothing is behind.',
    session: session({
      state: 'completed',
      live: false,
      endedLabel: 'Sun 06:14',
      endReason: 'completed',
      endText: 'The agent finished.',
      activities: [activity(1, 'Listed 214 packages, 3 are behind')],
    }),
  }),
  failed: withState('failed', 'The agent reported an error.', {
    session: session({
      state: 'failed',
      live: false,
      endedLabel: 'Sun 06:03',
      endReason: 'agentError',
      endText: 'The agent reported an error.',
    }),
  }),
  stale: withState('stale', 'The agent went quiet for 30 minutes.', {
    session: session({
      state: 'stale',
      live: false,
      endedLabel: 'Sun 06:30',
      endReason: 'stale',
      endText: 'The agent went quiet for 30 minutes.',
    }),
  }),
  canceled: withState('canceled', 'Stopped by Priya Shah', {
    session: session({
      state: 'canceled',
      live: false,
      endedLabel: 'Sun 06:10',
      endReason: 'canceled',
      endText: 'Stopped by Priya Shah',
    }),
  }),
  skipped: withState(
    'skipped',
    'The last run was waiting for an answer.',
    { session: null },
    'waitingForAnswer',
  ),
  blocked: withState(
    'blocked',
    'This project has no agent connection.',
    { session: null },
    'noConnection',
  ),
};

/** The waiting run with the question's elicitation among many earlier activities. */
export const withActivities = (
  detail: RitualRunDetailDto,
  activities: AgentActivityDto[],
): RitualRunDetailDto => ({
  ...detail,
  session: detail.session === null ? null : { ...detail.session, activities },
});

export const withSession = (
  detail: RitualRunDetailDto,
  extra: Partial<AgentSessionDto>,
): RitualRunDetailDto => ({
  ...detail,
  session: detail.session === null ? null : { ...detail.session, ...extra },
});

/** An elicitation activity: the agent's question. */
export const elicitation = (id: number, body: string): AgentActivityDto =>
  activity(id, body, { type: 'elicitation' });

/** The activity the server adds when it takes an answer; a stop sends the same type with the signal `stop`. */
export const answerPrompt = (
  id: number,
  body: string,
  signal: string | null = null,
): AgentActivityDto => activity(id, body, { type: 'prompt', signal });

/** The waiting run with this activity log; its question is the one the server sends. */
export const waitingWith = (
  activities: AgentActivityDto[],
  question: string = QUESTION,
): RitualRunDetailDto => ({
  ...withActivities(runDetails.needsInput, activities),
  question,
});
