import type { RitualSchedule } from '@shiplean/core/api/rituals';
import type { RitualStarterId } from '../ritualQueries';

/** What a starter of the empty Rituals page fills in. The time is in the person's zone, like every picker value. */
export interface RitualStarter {
  name: string;
  prompt: string;
  schedule: RitualSchedule;
}

const weekly = (time: string, day: number): RitualSchedule => ({
  kind: 'daysOfWeek',
  time,
  days: [day],
  dayOfMonth: null,
  everyHours: null,
  cron: null,
});

export const ritualStarters: Record<RitualStarterId, RitualStarter> = {
  dependencyCheck: {
    name: 'Dependency check',
    prompt: `Check this repository for outdated and vulnerable packages.

1. List every package that is behind, with its current and latest version.
2. For patch and minor updates, make one branch, update them, run the tests and open a pull request.
3. Don't update a major version. Create a story in ShipLean for it, with the breaking changes from its release notes.

Finish with one sentence that says how many packages are behind and what you opened.`,
    schedule: {
      kind: 'daysOfWeek',
      time: '02:00',
      days: [1, 2, 3, 4, 5],
      dayOfMonth: null,
      everyHours: null,
      cron: null,
    },
  },
  stalePullRequests: {
    name: 'Stale pull request sweep',
    prompt: `List the open pull requests in this repository that have waited more than 5 days for a review or for the author.

For each one, give its title, its link, how many days it has waited and who it waits for.

Finish with one sentence that says how many pull requests are stale. If none are, say so.`,
    schedule: weekly('09:00', 1),
  },
  backlogTidy: {
    name: 'Backlog tidy',
    prompt: `Look through the open stories in this project's backlog for duplicates and for stories that are out of date.

Comment on each one you find: say which story it duplicates, or why it looks out of date. Don't close or change any story.

Finish with one sentence that says how many stories you commented on.`,
    schedule: weekly('08:00', 1),
  },
};
