import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import type { ProjectDto, SprintToCloseDto } from '@shiplean/core/api/projects';
import { registerInvalidation } from '../../../realtime';
import { CloseSprint } from '../../sprints/end/CloseSprint';
import { fetchSprintsToClose, sprintsToCloseKey } from '../settingsApi';
import { settingsTestIds } from '../testIds';
import { Panel } from './Panel';

/**
 * Shown once the sprints box is unticked: the oldest sprint that has to be closed first, with the Close sprint dialog.
 * The server refuses the save until none is left.
 */
export function SprintStop({
  project,
  unticked,
  onCancel,
}: {
  project: ProjectDto;
  unticked: boolean;
  onCancel(): void;
}) {
  const queryClient = useQueryClient();
  const query = useQuery({
    queryKey: sprintsToCloseKey(project.id),
    queryFn: () => fetchSprintsToClose(project.id),
    enabled: unticked,
  });
  // Kept apart from the list: the dialog stays open, and says so, when a teammate closes the sprint under it.
  const [closing, setClosing] = useState<SprintToCloseDto>();
  const reread = () =>
    void queryClient.invalidateQueries({ queryKey: sprintsToCloseKey(project.id) });

  useEffect(
    () =>
      registerInvalidation('sprintChanged', () => {
        void queryClient.invalidateQueries({ queryKey: sprintsToCloseKey(project.id) });
      }),
    [queryClient, project.id],
  );

  const oldest = unticked ? query.data?.[0] : undefined;
  return (
    <>
      {oldest === undefined ? null : (
        <Panel
          title={`${oldest.name} ${oldest.status === 'current' ? 'is still running' : 'still has unfinished work'}`}
          testId={settingsTestIds.sprintStop}
        >
          <p className="m-0 text-[length:var(--text-sm)] text-ink">
            Close it, then turn sprints off.
          </p>
          <div className="flex flex-wrap gap-2">
            <button
              type="button"
              data-testid={settingsTestIds.sprintStopCancel}
              className="btn-ghost touch:min-h-[var(--touch-target)]"
              onClick={onCancel}
            >
              Cancel
            </button>
            <button
              type="button"
              data-testid={settingsTestIds.sprintStopClose}
              className="btn-signal touch:min-h-[var(--touch-target)]"
              onClick={() => setClosing(oldest)}
            >
              Close {oldest.name}…
            </button>
          </div>
        </Panel>
      )}
      {closing === undefined ? null : (
        <CloseSprint
          project={project}
          // Listed because nobody has closed it.
          sprint={{ ...closing, rolloverStatus: null }}
          open
          onClose={() => {
            setClosing(undefined);
            reread();
          }}
        />
      )}
    </>
  );
}
