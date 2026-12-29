import { activity, endedSession } from '../../../../../agentPanel/ct/fixtures';
import type { AgentRunDto, AgentRunsDto } from '@shiplean/core/api/agentRuns';

const run = (id: string, extra: Partial<AgentRunDto>): AgentRunDto => ({
  id,
  mode: 'implement',
  state: 'completed',
  connectionName: 'Home relay',
  projectKey: 'SHIP',
  subject: {
    title: 'Save a payment method',
    itemKey: 'SHIP-171',
    designName: null,
    ritualId: null,
    ritualRunId: null,
  },
  startedByName: 'Priya Shah',
  startedLabel: 'Sun 20 Dec 09:12',
  tookLabel: '14 min',
  text: 'The agent finished.',
  ...extra,
});

/** One run of each kind, and one of a project the admin is not in. */
export const agentRunsPage: AgentRunsDto = {
  runs: [
    run('r-live', {
      state: 'working',
      startedLabel: 'Sun 20 Dec 09:58',
      tookLabel: null,
      text: 'Last activity 2 minutes ago',
    }),
    run('r-demo', {
      mode: 'demo',
      state: 'failed',
      subject: {
        title: 'Sprint 23 demo',
        itemKey: 'SHIP-180',
        designName: null,
        ritualId: null,
        ritualRunId: null,
      },
      startedLabel: 'Sun 20 Dec 08:40',
      tookLabel: '2 min',
      text: 'The agent reported an error: ffmpeg is not installed.',
    }),
    run('r-design', {
      mode: 'design',
      subject: {
        title: 'Checkout on a phone',
        itemKey: 'SHIP-152',
        designName: 'checkout.html',
        ritualId: null,
        ritualRunId: null,
      },
      startedLabel: 'Sat 19 Dec 16:05',
    }),
    run('r-ritual', {
      mode: 'ritual',
      state: 'stale',
      subject: {
        title: 'Weekly dependency check',
        itemKey: null,
        designName: null,
        ritualId: 'rt-1',
        ritualRunId: 'rr-1',
      },
      startedLabel: 'Sat 19 Dec 02:00',
      tookLabel: null,
      text: 'The agent stopped reporting.',
    }),
    run('r-hidden', {
      projectKey: 'OPS',
      subject: null,
      text: null,
      startedByName: 'Tom Okafor',
      startedLabel: 'Fri 18 Dec 11:31',
    }),
  ],
  total: 5,
  nextBefore: null,
};

/** The run behind `r-demo`. */
export const failedDemoRun = endedSession('r-demo', {
  connectionName: 'Home relay',
  state: 'failed',
  activities: [
    activity('a1', 'thought', 'Reading the sprint and its demo prompt.'),
    activity('a2', 'error', 'ffmpeg is not installed.'),
  ],
  endReason: 'agentError',
  endText: 'The agent reported an error: ffmpeg is not installed.',
});
