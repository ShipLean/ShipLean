import { Link } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { routePath } from '../../../routes';
import type { RitualStarterId } from '../ritualQueries';
import { ritualsTestIds } from '../testIds';

// What a card says about its starter. The form fills in the name, prompt and schedule itself (form/ritualStarters.ts).
const starters: Array<{ id: RitualStarterId; name: string; text: string }> = [
  {
    id: 'dependencyCheck',
    name: 'Dependency check',
    text: 'Weekdays at 02:00. Finds outdated packages and opens a pull request for the safe updates.',
  },
  {
    id: 'stalePullRequests',
    name: 'Stale pull request sweep',
    text: 'Mondays at 09:00. Lists pull requests that have waited too long and says who they wait for.',
  },
  {
    id: 'backlogTidy',
    name: 'Backlog tidy',
    text: 'Mondays at 08:00. Finds duplicate and outdated stories and comments on them.',
  },
];

// The page for a project with no rituals (design/screens/rituals-empty.light.png). An admin gets the starters and New ritual; a
// member is told there are none. RitualsList owns the area under the top bar; the padding here is the picture's own.
export function RitualsEmpty({ project, canManage }: { project: ProjectDto; canManage: boolean }) {
  return (
    <div
      data-testid={ritualsTestIds.empty}
      className="grid justify-items-start gap-3.5 px-5 py-[26px] touch:px-4"
    >
      <h2 className="m-0 text-lg font-semibold text-ink">No rituals yet</h2>
      {canManage ? (
        <>
          <p className="m-0 max-w-[56ch] text-ink-muted">
            Write a prompt once and choose when an agent should run it. Start from one of these, or
            from an empty page.
          </p>
          <div className="grid w-full gap-2">
            {starters.map((starter) => (
              <Link
                key={starter.id}
                data-testid={ritualsTestIds.starter}
                data-starter={starter.id}
                className="grid gap-px rounded-lg border border-edge bg-panel px-3 py-[9px] text-left text-ink hover:border-signal focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-signal touch:min-h-(--touch-target)"
                to={routePath('ritualNew', { key: project.key }, { starter: starter.id })}
              >
                <b className="font-semibold">{starter.name}</b>
                <span className="text-[length:var(--text-sm)] text-ink-muted touch:text-[length:var(--text-xs)]">
                  {starter.text}
                </span>
              </Link>
            ))}
          </div>
          <Link
            data-testid={ritualsTestIds.newRitual}
            className="btn-signal touch:min-h-(--touch-target)"
            to={routePath('ritualNew', { key: project.key })}
          >
            New ritual
          </Link>
        </>
      ) : (
        <p className="m-0 max-w-[56ch] text-ink-muted">
          A project admin can add rituals. They show here, with their runs, once there is one.
        </p>
      )}
    </div>
  );
}
