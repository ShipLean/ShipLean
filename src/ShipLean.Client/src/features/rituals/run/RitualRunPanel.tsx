import { ApiRequestError } from '@shiplean/core/api/client';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { isRitualNotFound } from '../ritualsErrors';
import { useRitualRun } from '../ritualQueries';
import { ritualsTestIds } from '../testIds';
import { RunBody } from './RunBody';

// One run of a ritual (design/screens/ritual.light.png, ritual-run-question.light.png, ritual-phone.light.png). It sits in a
// row of the runs table or in a card, so it has no header and no page margin. A run that is Starting, Working or Needs input
// changes while open: the run is read again on each ritualChanged event, and the body is never unmounted by a read, so a
// reply being typed, its focus and the scroll position stay.
export function RitualRunPanel({
  project,
  ritualId,
  runId,
  canManage,
}: {
  project: ProjectDto;
  ritualId: string;
  runId: string;
  canManage: boolean;
}) {
  const query = useRitualRun(project.id, ritualId, runId);
  const detail = query.data;
  if (detail !== undefined) {
    return (
      <RunBody
        key={runId}
        project={project}
        ritualId={ritualId}
        runId={runId}
        detail={detail}
        canManage={canManage}
      />
    );
  }
  if (query.isError) {
    // A run opened by a link may not exist: say so, there is nothing to retry. A failed read of one that does is retried.
    if (isRitualNotFound(query.error)) {
      return (
        <p
          data-testid={ritualsTestIds.runError}
          className="m-0 min-w-0 text-[length:var(--text-sm)] text-ink-muted"
        >
          This run doesn&apos;t exist.
        </p>
      );
    }
    return (
      <div
        data-testid={ritualsTestIds.runError}
        role="alert"
        className="flex min-w-0 flex-wrap items-center gap-2 text-[length:var(--text-sm)] text-alert"
      >
        <span className="min-w-0 break-words">
          {query.error instanceof ApiRequestError ? query.error.message : "Couldn't load this run."}
        </span>
        <button
          type="button"
          data-testid={ritualsTestIds.runRetry}
          className="btn"
          onClick={() => void query.refetch()}
        >
          Try again
        </button>
      </div>
    );
  }
  return (
    <p
      data-testid={ritualsTestIds.runLoading}
      className="m-0 text-[length:var(--text-sm)] text-ink-muted"
    >
      Loading the run…
    </p>
  );
}
