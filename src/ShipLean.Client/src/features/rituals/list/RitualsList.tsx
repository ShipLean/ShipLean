import type { MouseEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { RitualListDto, RitualListItemDto } from '@shiplean/core/api/rituals';
import { routePath } from '../../../routes';
import { RitualsHeader } from '../parts/RitualsHeader';
import { RitualSwitch } from '../parts/RitualSwitch';
import { RunStateChip } from '../parts/RunStateChip';
import { useRituals } from '../ritualQueries';
import { ritualsTestIds } from '../testIds';
import { RitualsBlocked } from './RitualsBlocked';
import { RitualsEmpty } from './RitualsEmpty';

const focusRing =
  'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-signal';

// The project's rituals (design/screens/rituals.light.png, rituals-phone.light.png, rituals-empty.light.png,
// rituals-blocked.light.png). Owns the whole area under the top bar: the header bar runs edge to edge (the page cancels its
// gutter around this) and the body brings its own padding. Every label is the server's.
// The list shows whatever was loaded last: a refetch that fails (`isError` is also true then) keeps the rows, and the error
// takes their place only when nothing was ever loaded. Rows keep their keys, so a refetch keeps focus and scroll position.
export function RitualsList({ project }: { project: ProjectDto }) {
  const query = useRituals(project.id);
  const list = query.data;

  if (list === undefined) {
    return (
      <div data-testid={ritualsTestIds.list} data-project-id={project.id}>
        <RitualsHeader title="Rituals" />
        <div className="p-4 touch:p-3">
          {query.isError ? (
            <div
              data-testid={ritualsTestIds.listError}
              role="alert"
              className="flex flex-wrap items-center gap-x-3 gap-y-2 text-ink"
            >
              <span>{query.error.message}</span>
              <button
                type="button"
                data-testid={ritualsTestIds.listRetry}
                className="btn touch:min-h-(--touch-target)"
                onClick={() => void query.refetch()}
              >
                Try again
              </button>
            </div>
          ) : (
            <p data-testid={ritualsTestIds.listLoading} className="m-0 text-ink-muted">
              Loading rituals…
            </p>
          )}
        </div>
      </div>
    );
  }

  const hasRituals = list.rituals.length > 0;
  const plain = hasRituals && !list.connectionMissing;
  return (
    <div data-testid={ritualsTestIds.list} data-project-id={project.id}>
      <RitualsHeader
        title="Rituals"
        subtitle={plain ? 'Prompts an agent runs on a schedule' : undefined}
        actions={
          hasRituals ? <HeaderActions project={project} canManage={list.canManage} /> : undefined
        }
      />
      {hasRituals ? (
        <div className="grid gap-3 p-4 touch:p-3">
          {list.connectionMissing ? (
            <RitualsBlocked project={project} canManage={list.canManage} />
          ) : null}
          <RitualsTable project={project} list={list} />
          <p
            data-testid={ritualsTestIds.zoneNote}
            className="m-0 text-[length:var(--text-sm)] text-ink-muted touch:text-[length:var(--text-md)]"
          >
            {`Times are in your time zone, ${list.zoneLabel}.`}
          </p>
        </div>
      ) : (
        // The empty page has its own New ritual button, so the header shows none.
        <RitualsEmpty project={project} canManage={list.canManage} />
      )}
    </div>
  );
}

function HeaderActions({ project, canManage }: { project: ProjectDto; canManage: boolean }) {
  if (!canManage) {
    return (
      <span className="text-[length:var(--text-sm)] text-ink-muted touch:hidden">
        Project admins can add and change rituals.
      </span>
    );
  }
  return (
    <Link
      data-testid={ritualsTestIds.newRitual}
      className="btn-signal touch:min-h-(--touch-target)"
      to={routePath('ritualNew', { key: project.key })}
    >
      New ritual
    </Link>
  );
}

function RitualsTable({ project, list }: { project: ProjectDto; list: RitualListDto }) {
  const head =
    'h-[30px] border-b border-edge px-2.5 text-left text-[length:var(--text-xs)] font-medium whitespace-nowrap text-ink-muted first:pl-3.5';
  return (
    <div className="overflow-hidden rounded-lg border border-edge bg-panel">
      <table className="w-full table-fixed border-collapse text-[length:var(--text-base)] touch:block touch:text-[length:var(--text-md)]">
        <thead className="touch:hidden">
          <tr>
            <th className={`${head} w-[27%]`}>Ritual</th>
            <th className={`${head} w-[17%]`}>Runs</th>
            <th className={`${head} w-[14%]`}>Next</th>
            <th className={head}>Last run</th>
            <th className={`${head} w-[52px]`}>On</th>
          </tr>
        </thead>
        <tbody className="touch:block">
          {list.rituals.map((ritual) => (
            <RitualRow
              key={ritual.id}
              project={project}
              ritual={ritual}
              canManage={list.canManage}
            />
          ))}
        </tbody>
      </table>
    </div>
  );
}

function RitualRow({
  project,
  ritual,
  canManage,
}: {
  project: ProjectDto;
  ritual: RitualListItemDto;
  canManage: boolean;
}) {
  const navigate = useNavigate();
  const ritualPath = routePath('ritual', { key: project.key, ritualId: ritual.id });
  // A click anywhere on the row opens the ritual, except on a link or control inside it, which do their own thing. The keyboard
  // uses the link on the name: the row has no key handler, so the switch's Space and Enter never reach it.
  const open = (event: MouseEvent<HTMLTableRowElement>) => {
    if ((event.target as Element).closest('a, button, input, label')) return;
    void navigate(ritualPath);
  };
  const cell =
    'border-b border-edge/60 px-2.5 py-[5px] align-middle first:pl-3.5 touch:border-0 touch:p-0 touch:first:pl-0';
  const lastRun = ritual.lastRun;
  return (
    <tr
      data-testid={ritualsTestIds.row}
      data-ritual-id={ritual.id}
      onClick={open}
      className={`cursor-pointer hover:bg-sunken last:[&>td]:border-b-0 touch:grid touch:grid-cols-[minmax(0,1fr)_auto] touch:gap-x-2.5 touch:gap-y-[3px] touch:border-b touch:border-edge touch:px-3 touch:py-2.5 touch:last:border-b-0 ${ritual.enabled ? 'text-ink' : 'text-ink-muted'}`}
    >
      <td className={`${cell} min-w-0 touch:col-start-1 touch:row-start-1`}>
        <Link
          data-testid={ritualsTestIds.rowName}
          className={`font-semibold [overflow-wrap:anywhere] hover:underline touch:inline-flex touch:min-h-(--touch-target) touch:items-center ${focusRing} ${ritual.enabled ? 'text-ink' : 'text-ink-muted'}`}
          to={ritualPath}
        >
          {ritual.name}
        </Link>
      </td>
      <td
        data-testid={ritualsTestIds.rowSchedule}
        className={`${cell} min-w-0 touch:col-start-1 touch:row-start-2 touch:text-[length:var(--text-sm)] touch:text-ink-muted`}
      >
        {ritual.scheduleText}
      </td>
      <td
        className={`${cell} min-w-0 touch:col-span-2 touch:row-start-3 touch:text-[length:var(--text-sm)]`}
      >
        <span className="hidden text-ink-muted touch:inline">Next: </span>
        <span data-testid={ritualsTestIds.rowNext} className="whitespace-nowrap">
          {ritual.nextDueLabel ?? 'Off'}
        </span>
        {ritual.nextDueUtcLabel === null ? null : (
          <>
            {' '}
            <span
              data-testid={ritualsTestIds.rowNextUtc}
              className="block text-[length:var(--text-xs)] leading-[1.4] text-ink-muted touch:inline"
            >
              {ritual.nextDueUtcLabel}
            </span>
          </>
        )}
      </td>
      <td
        data-testid={ritualsTestIds.rowLastRun}
        className={`${cell} min-w-0 touch:col-span-2 touch:row-start-4 touch:mt-1`}
      >
        {lastRun === null ? (
          <span className="text-ink-muted touch:text-[length:var(--text-sm)]">No runs yet</span>
        ) : (
          <div className="flex items-start gap-2">
            <Link
              to={routePath(
                'ritual',
                { key: project.key, ritualId: ritual.id },
                { run: lastRun.id },
              )}
              className={`flex-none rounded-full touch:inline-flex touch:min-h-(--touch-target) touch:items-center ${focusRing}`}
            >
              <RunStateChip state={lastRun.state} />
            </Link>
            <span
              data-testid={ritualsTestIds.rowLastRunLine}
              className="flex min-w-0 flex-1 flex-wrap items-baseline gap-x-1 pt-px text-[length:var(--text-sm)] leading-[1.4]"
            >
              <span
                data-testid={ritualsTestIds.rowLastRunText}
                className="line-clamp-2 max-w-full min-w-0 [overflow-wrap:anywhere]"
              >
                {lastRun.text}
              </span>
              <span
                data-testid={ritualsTestIds.rowLastRunTime}
                className="flex-none whitespace-nowrap text-ink-muted"
              >
                {lastRun.atLabel}
              </span>
            </span>
          </div>
        )}
      </td>
      <td
        className={`${cell} touch:col-start-2 touch:row-span-2 touch:row-start-1 touch:self-center`}
      >
        <RitualSwitch
          project={project}
          ritualId={ritual.id}
          name={ritual.name}
          enabled={ritual.enabled}
          canManage={canManage}
        />
      </td>
    </tr>
  );
}
