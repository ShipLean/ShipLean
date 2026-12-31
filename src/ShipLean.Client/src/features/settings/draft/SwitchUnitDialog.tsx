import { useQuery } from '@tanstack/react-query';
import {
  getEstimateSwitch,
  type EstimateSwitchDto,
  type EstimateUnit,
} from '@shiplean/core/api/estimates';
import { Dialog } from '../../../components/Dialog';
import { settingsTestIds } from '../testIds';

const text = 'm-0 text-[length:var(--text-sm)] text-ink';

function TokenConsequences({
  counts,
  failed,
  sprintsOn,
}: {
  counts?: EstimateSwitchDto;
  failed: boolean;
  sprintsOn: boolean;
}) {
  const tagged = counts?.taggedTasks ?? 0;
  const pointed = counts?.pointedItems ?? 0;
  return (
    <>
      {failed ? (
        <p role="alert" className={text} data-testid={settingsTestIds.unitDialogCountsFailed}>
          The number of items affected could not be read. You can still switch.
        </p>
      ) : null}
      <ul className="m-0 grid list-disc gap-1 pl-5 text-[length:var(--text-sm)] text-ink">
        {tagged > 0 ? (
          <li data-testid={settingsTestIds.unitDialogTagged}>
            <b>{tagged === 1 ? '1 item' : `${tagged} items`}</b> {tagged === 1 ? 'has' : 'have'} a{' '}
            <code>ctx:</code> tag.{' '}
            {tagged === 1
              ? 'The tag is removed, and becomes the estimate if the item has none.'
              : 'The tags are removed, and become the estimate of each item that has none.'}
          </li>
        ) : null}
        {pointed > 0 ? (
          <li data-testid={settingsTestIds.unitDialogPointed}>
            <b>{pointed === 1 ? '1 item' : `${pointed} items`}</b> {pointed === 1 ? 'has' : 'have'}{' '}
            story points. They are hidden, not deleted.
          </li>
        ) : null}
        {/* With sprints off these are hidden already. */}
        {sprintsOn ? <li>Capacity, velocity, burndown and forecast are hidden.</li> : null}
      </ul>
      <p className="m-0 text-[length:var(--text-sm)] text-ink-muted">
        You can switch back to points.
        {tagged > 0 ? (
          <>
            {' '}
            The <code>ctx:</code> tags don’t come back.
          </>
        ) : null}
      </p>
    </>
  );
}

/** The question before the save that changes what the project estimates in. */
export function SwitchUnitDialog({
  projectId,
  to,
  sprintsOn,
  onCancel,
  onConfirm,
}: {
  projectId: string;
  to: EstimateUnit;
  sprintsOn: boolean;
  onCancel(): void;
  onConfirm(): void;
}) {
  const tokens = to === 'tokens';
  // Counted each time the question is asked: the numbers move as people work.
  const counts = useQuery({
    queryKey: ['projects', projectId, 'estimate-switch'],
    queryFn: () => getEstimateSwitch(projectId),
    enabled: tokens,
    gcTime: 0,
    retry: false,
  });
  const counting = tokens && counts.isPending;

  return (
    <Dialog
      title={tokens ? 'Estimate this project in tokens?' : 'Estimate this project in story points?'}
      onClose={onCancel}
      footer={
        <>
          <span className="flex-1" />
          <button
            type="button"
            data-testid={settingsTestIds.unitDialogCancel}
            className="btn-ghost touch:min-h-[var(--touch-target)]"
            onClick={onCancel}
          >
            Cancel
          </button>
          <button
            type="button"
            data-testid={settingsTestIds.unitDialogConfirm}
            className="btn-signal touch:min-h-[var(--touch-target)]"
            disabled={counting}
            onClick={onConfirm}
          >
            {tokens ? 'Switch to tokens' : 'Switch to points'}
          </button>
        </>
      }
    >
      {/* The counts replace the line that says they are coming: the region announces them. */}
      <div aria-live="polite" className="grid gap-3">
        {!tokens ? (
          <p className={text}>
            Points come back as they were. Token estimates are hidden, not deleted.
          </p>
        ) : counting ? (
          <p className={text}>Counting what will change…</p>
        ) : (
          <TokenConsequences counts={counts.data} failed={counts.isError} sprintsOn={sprintsOn} />
        )}
      </div>
    </Dialog>
  );
}
