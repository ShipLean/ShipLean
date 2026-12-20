import { useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { RitualDto } from '@shiplean/core/api/rituals';
import { Avatar } from '../../../components/Avatar';
import { routePath } from '../../../routes';
import { RitualsHeader } from '../parts/RitualsHeader';
import { RitualSwitch } from '../parts/RitualSwitch';
import { RitualRuns } from '../runs/RitualRuns';
import { useRitual, useRunRitualNow } from '../ritualQueries';
import { ritualsTestIds as ids } from '../testIds';

// One ritual (design/screens/ritual.light.png, ritual-phone.light.png): the bar with the switch, Run now and Edit, then the runs
// and the prompt beside a rail with the schedule, the next runs, who it runs as and the connection. RitualPage adds the turned-off
// message and not-found, so this shows only loading, a failed first read, or the ritual. A read that fails after the ritual
// loaded leaves the page as it is: `isError` is true then too, so the error shows only when there is nothing to show.
export function RitualPageBody({
  project,
  ritualId,
  runId,
  onRunChange,
}: {
  project: ProjectDto;
  ritualId: string;
  runId: string | undefined;
  onRunChange: (runId: string | undefined) => void;
}) {
  const query = useRitual(project.id, ritualId);
  if (query.data === undefined) {
    if (query.isError) {
      return (
        <div
          data-testid={ids.loadError}
          role="alert"
          className="grid justify-items-start gap-2 p-4 text-[length:var(--text-md)]"
        >
          <p className="m-0">The ritual could not be loaded.</p>
          <button
            type="button"
            data-testid={ids.loadRetry}
            className="btn"
            onClick={() => void query.refetch()}
          >
            Try again
          </button>
        </div>
      );
    }
    return (
      <p data-testid={ids.loading} className="m-0 p-4 text-[length:var(--text-sm)] text-ink-muted">
        Loading…
      </p>
    );
  }
  return <Loaded project={project} ritual={query.data} runId={runId} onRunChange={onRunChange} />;
}

function Loaded({
  project,
  ritual,
  runId,
  onRunChange,
}: {
  project: ProjectDto;
  ritual: RitualDto;
  runId: string | undefined;
  onRunChange: (runId: string | undefined) => void;
}) {
  return (
    // On a desktop the page is at least as tall as the window under the top bar, so the rail's border and background run to its
    // bottom as in the picture.
    <div
      data-testid={ids.pageBody}
      data-ritual-id={ritual.id}
      className="flex min-h-[calc(100dvh-var(--bar-height))] flex-col touch:block touch:min-h-0"
    >
      <RitualsHeader
        title={ritual.name}
        // An admin's switch has no word of its own; a member's does.
        subtitle={ritual.canManage ? (ritual.enabled ? 'On' : 'Off') : undefined}
        beside={
          <RitualSwitch
            project={project}
            ritualId={ritual.id}
            name={ritual.name}
            enabled={ritual.enabled}
            canManage={ritual.canManage}
          />
        }
        actions={
          ritual.canManage ? (
            <RunNowAndEdit project={project} ritualId={ritual.id} onRunChange={onRunChange} />
          ) : undefined
        }
      />
      <div className="grid flex-1 grid-cols-[minmax(0,1fr)_268px] touch:flex touch:flex-col">
        <div className="grid min-w-0 content-start gap-4 p-4 touch:p-3">
          <RitualRuns project={project} ritual={ritual} runId={runId} onRunChange={onRunChange} />
          <Prompt prompt={ritual.prompt} />
        </div>
        <Rail ritual={ritual} />
      </div>
    </div>
  );
}

// Run now. One request however fast the button is pressed: the ref is set before React shows the busy state. A refusal shows the
// server's message by the button and stays until a press works. The API names a run only when it started one.
function RunNowAndEdit({
  project,
  ritualId,
  onRunChange,
}: {
  project: ProjectDto;
  ritualId: string;
  onRunChange: (runId: string | undefined) => void;
}) {
  const runNow = useRunRitualNow(project.id, ritualId);
  const pressed = useRef(false);
  const [message, setMessage] = useState<string | null>(null);

  const press = () => {
    if (pressed.current) return;
    pressed.current = true;
    runNow.mutate(undefined, {
      onSuccess: (started) => {
        setMessage(null);
        onRunChange(started.runId);
      },
      onError: (failure) => setMessage(failure.message),
      onSettled: () => {
        pressed.current = false;
      },
    });
  };

  return (
    <div className="grid justify-items-end gap-1 touch:justify-items-start">
      <div className="flex items-center gap-2">
        <button
          type="button"
          data-testid={ids.runNow}
          className="btn"
          disabled={runNow.isPending}
          aria-busy={runNow.isPending}
          onClick={press}
        >
          Run now
        </button>
        <Link
          data-testid={ids.edit}
          className="btn"
          to={routePath('ritualEdit', { key: project.key, ritualId })}
        >
          Edit
        </Link>
      </div>
      {message === null ? null : (
        <p
          data-testid={ids.runNowError}
          role="alert"
          className="m-0 max-w-[320px] text-right text-[length:var(--text-sm)] text-alert touch:text-left"
        >
          {message}
        </p>
      )}
    </div>
  );
}

// Text from a person: plain text with its line breaks, all of it, wrapped inside the box.
function Prompt({ prompt }: { prompt: string }) {
  return (
    <section className="min-w-0 overflow-hidden rounded-[8px] border border-edge bg-panel">
      <header
        data-testid={ids.promptHead}
        className="flex min-h-9 items-center border-b border-edge px-[14px] py-1 touch:items-baseline"
      >
        <h2 className="m-0 text-[length:var(--text-md)] font-semibold text-ink touch:leading-9">
          Prompt
        </h2>
      </header>
      <pre
        data-testid={ids.prompt}
        className="m-0 p-[14px] font-mono touch:py-3 text-[length:var(--text-sm)] leading-[1.6] break-words whitespace-pre-wrap text-ink [overflow-wrap:anywhere]"
      >
        {prompt}
      </pre>
    </section>
  );
}

const overline =
  'm-0 mb-[5px] text-[length:var(--text-2xs)] font-semibold tracking-[0.05em] text-ink-muted uppercase';

function Rail({ ritual }: { ritual: RitualDto }) {
  const { runsAs, connection } = ritual;
  return (
    <aside
      data-testid={ids.rail}
      aria-label="Schedule, next runs, who it runs as and connection"
      className="grid min-w-0 content-start gap-[18px] border-l border-edge p-4 text-[length:var(--text-sm)] touch:border-t touch:border-l-0 touch:px-3"
    >
      <section data-testid={ids.railSchedule}>
        <h2 className={overline}>Schedule</h2>
        <p className="m-0 font-semibold text-ink">{ritual.scheduleText}</p>
        <p className="m-0 text-ink-muted">
          {`${ritual.zoneLabel}. Saved as `}
          <code className="font-mono text-[length:var(--text-sm)]">{ritual.cron}</code>
          {' UTC'}
        </p>
      </section>
      <section>
        <h2 className={overline}>Next runs</h2>
        {ritual.nextRuns.length === 0 ? (
          <p data-testid={ids.railNextRuns} className="m-0 text-ink-muted">
            No runs are scheduled while it is off.
          </p>
        ) : (
          <ul data-testid={ids.railNextRuns} className="m-0 list-none p-0">
            {ritual.nextRuns.map((next) => (
              <li key={next.at} className="border-b border-edge py-1 last:border-b-0">
                {next.label}
              </li>
            ))}
          </ul>
        )}
      </section>
      <section data-testid={ids.railRunsAs}>
        <h2 className={overline}>Runs as</h2>
        <p className="m-0 flex items-center gap-2 text-ink">
          <Avatar
            name={runsAs.name}
            initials={runsAs.initials}
            avatarColour={runsAs.avatarColour}
            photoUrl={runsAs.photoUrl}
            size="lg"
          />
          <span className="min-w-0 break-words">{runsAs.name}</span>
        </p>
        {runsAs.isMember ? null : (
          <p className="m-0 text-alert">
            {`${runsAs.name} is no longer a member of this project. Scheduled runs are blocked.`}
            {ritual.canManage ? ' Saving this ritual makes it run as you.' : ''}
          </p>
        )}
        <p className="m-0 text-ink-muted">{`Last to save it, ${runsAs.savedLabel}`}</p>
      </section>
      <section data-testid={ids.railConnection}>
        <h2 className={overline}>Connection</h2>
        <p className="m-0 text-ink">
          {connection.name}
          {connection.isDefault ? <span className="text-ink-muted"> (project default)</span> : null}
        </p>
      </section>
    </aside>
  );
}
