import type { ProjectDto } from '@shiplean/core/api/projects';
import { useStopRun } from '../ritualQueries';
import { ritualsTestIds as ids } from '../testIds';
import { RunReply, type RunReplyState } from './RunReply';
import { RunStop } from './RunStop';

// What an admin can do to a live run: answer it while it waits, and stop it. Stop is asked once and then shows as stopping
// until the server says the run is over; `stopRequested` comes from the session, so it shows after a reload too.
export function RunActions({
  project,
  ritualId,
  runId,
  waiting,
  replying,
  stopRequested,
}: {
  project: ProjectDto;
  ritualId: string;
  runId: string;
  waiting: boolean;
  replying: RunReplyState;
  stopRequested: boolean;
}) {
  const stop = useStopRun(project.id, ritualId, runId);
  const stopping = stopRequested || stop.isPending || stop.isSuccess;
  const stopControl = <RunStop stopping={stopping} onStop={() => stop.mutate()} />;
  return (
    <div className="grid min-w-0 gap-2">
      {waiting ? (
        <RunReply replying={replying} stopping={stopping} stopControl={stopControl} />
      ) : (
        <div className="flex">{stopControl}</div>
      )}
      {stop.isError ? (
        <p data-testid={ids.runActionError} role="alert" className="m-0 text-alert">
          {stop.error.message}
        </p>
      ) : null}
    </div>
  );
}
