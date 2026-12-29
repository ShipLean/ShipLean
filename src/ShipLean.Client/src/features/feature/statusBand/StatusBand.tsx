import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { ApiRequestError } from '@shiplean/core/api/client';
import { conflictOf } from '@shiplean/core/api/workItems';
import type { StateRef } from '@shiplean/core/api/refs';
import { StateDot } from '../../../components/StateDot';
import { useTouchShell } from '../../../touch/useTouchShell';
import { cacheIfNewer } from '../../workItem/form/cacheIfNewer';
import { workItemHistoryKey, workItemKey } from '../../workItem/workItemApi';
import type { FeatureRegionProps } from '../FeatureRegionProps';
import { featureTestIds as ids } from '../testIds';
import { confirmStatus } from './statusApi';
import { HealthButton } from './HealthButton';
import { HealthMenu } from './HealthMenu';
import { StatusEditor } from './StatusEditor';
import { VerifiedChip } from './VerifiedChip';

const buttonClass =
  'h-7 rounded-control border border-edge bg-panel px-3 text-[length:var(--text-sm)] text-ink hover:bg-signal-soft focus-visible:outline-2 focus-visible:outline-signal disabled:cursor-not-allowed disabled:opacity-50 touch:h-10 touch:flex-1';

// Above 900px the band's left edge follows the state (feature.html .band): grey while proposed, the in-progress colour,
// green once completed, red with a tint for a state named Blocked, and muted with a tint for one named Parked (or a
// removed Feature). While the band is being edited it is the accent. At touch it is always the accent.
type BandTone = 'proposed' | 'inProgress' | 'completed' | 'blocked' | 'parked' | 'editing';

const bandToneClass: Record<BandTone, string> = {
  proposed: 'border-l-state-proposed bg-panel',
  inProgress: 'border-l-state-in-progress bg-panel',
  completed: 'border-l-state-completed bg-panel',
  blocked: 'border-l-alert bg-[color-mix(in_srgb,var(--color-danger)_6%,var(--color-surface))]',
  parked:
    'border-l-ink-muted bg-[color-mix(in_srgb,var(--color-surface-2)_55%,var(--color-surface))]',
  editing: 'border-l-signal bg-panel',
};

const bandToneOf = (state: StateRef, editing: boolean): BandTone => {
  if (editing) return 'editing';
  const name = state.name.trim().toLowerCase();
  if (name === 'blocked') return 'blocked';
  if (name === 'parked' || state.category === 'removed') return 'parked';
  if (state.category === 'proposed' || state.category === 'completed') return state.category;
  return 'inProgress';
};

// The Feature's status band: the state, the status line, when it was verified and by whom. Still true confirms it at once
// (its own revision, so only while the form is clean); Edit status opens the editor, whose changes the form's Save writes.
export function StatusBand({ item, draft, dirty, setField, saveError }: FeatureRegionProps) {
  const queryClient = useQueryClient();
  const { touch } = useTouchShell();
  const [editing, setEditing] = useState(false);
  const [confirmError, setConfirmError] = useState<string | null>(null);

  const stillTrue = useMutation({
    mutationFn: () => confirmStatus(item.id, item.revision),
    onSuccess: (fresh) => {
      setConfirmError(null);
      cacheIfNewer(queryClient, fresh);
      void queryClient.invalidateQueries({
        queryKey: workItemHistoryKey(item.projectId, item.key),
      });
    },
    onError: (failure) => {
      const stale = conflictOf(failure);
      // A stale write's `current` never says who holds the state: it keeps the lock the page has until the read below.
      if (stale) cacheIfNewer(queryClient, { ...stale.current, stateLock: item.stateLock });
      setConfirmError(
        stale || (failure instanceof ApiRequestError && failure.status === 409)
          ? 'Someone changed this first. It is reloaded; confirm again if the status still holds.'
          : failure.message,
      );
      void queryClient.invalidateQueries({ queryKey: workItemKey(item.projectId, item.key) });
    },
  });

  const cancel = () => {
    setField({ state: item.state, statusLine: item.statusLine });
    setEditing(false);
  };
  const statusError =
    saveError?.field === 'statusLine' || saveError?.field === 'health'
      ? saveError.message
      : confirmError;
  const { healthSet } = item;
  const setBy =
    healthSet === null
      ? null
      : healthSet.agent !== null
        ? `${healthSet.agent} (agent)`
        : (healthSet.by?.name ?? null);

  const healthControl = touch ? (
    <HealthButton health={draft.health} onChange={(health) => setField({ health })} />
  ) : (
    <HealthMenu health={draft.health} onChange={(health) => setField({ health })} />
  );
  const healthSetBy =
    healthSet !== null &&
    draft.health === item.health &&
    (draft.health === 'atRisk' || draft.health === 'blocked') ? (
      <span
        data-testid={ids.statusHealthSetBy}
        className="text-[length:var(--text-xs)] text-ink-muted"
      >
        Set {setBy === null ? '' : `by ${setBy} `}
        {healthSet.atLabel}
      </span>
    ) : null;
  const tone = bandToneOf(draft.state, editing);
  return (
    <section
      data-testid={ids.statusBand}
      data-tone={touch ? undefined : tone}
      aria-label="Status"
      className={
        touch
          ? 'border-b border-l-[3px] border-b-edge border-l-signal bg-panel px-4 py-3'
          : `border-b border-l-[3px] border-b-edge px-4 py-2 ${bandToneClass[tone]}`
      }
    >
      {editing ? (
        <StatusEditor
          projectId={item.projectId}
          draft={draft}
          setField={setField}
          onDone={() => setEditing(false)}
          onCancel={cancel}
        />
      ) : (
        // Above 900px one row of three: the state and health pills, the status line over its meta, the actions. The
        // pills-and-line wrapper only groups them at touch, where everything stacks.
        <div className="grid grid-cols-[auto_minmax(0,1fr)_auto] items-center gap-3 touch:flex touch:flex-col touch:items-stretch touch:justify-between touch:gap-3">
          <div className="contents touch:flex touch:min-w-0 touch:flex-col touch:items-start touch:gap-2">
            <div className="flex items-center gap-1.5 touch:gap-2 touch:self-start">
              <span
                data-testid={ids.statusState}
                className={
                  touch
                    ? 'rounded-full border border-edge bg-signal-soft px-2.5 py-0.5'
                    : 'inline-flex h-6 items-center rounded-full bg-sunken px-2.5 font-semibold'
                }
              >
                <StateDot category={draft.state.category} name={draft.state.name} />
              </span>
              {healthControl}
            </div>
            <div className="grid min-w-0 grid-cols-[minmax(0,1fr)] gap-px touch:gap-1">
              <p
                data-testid={ids.statusLine}
                className={
                  touch
                    ? 'text-[length:var(--text-lg)] break-words text-ink'
                    : `text-[length:var(--text-md)] break-words ${
                        draft.statusLine === ''
                          ? 'font-normal text-ink-muted'
                          : 'font-medium text-ink'
                      }`
                }
              >
                {draft.statusLine === '' ? 'No status yet.' : draft.statusLine}
              </p>
              <div className="flex flex-wrap items-center gap-1.5 touch:gap-2">
                <VerifiedChip verified={item.statusVerified} />
                {touch ? null : healthSetBy}
              </div>
            </div>
          </div>
          <div className="flex flex-none gap-1.5 touch:flex-auto touch:gap-2">
            <button
              type="button"
              data-testid={ids.statusStillTrue}
              disabled={dirty || stillTrue.isPending}
              title={dirty ? 'Save or discard your changes first' : undefined}
              className={buttonClass}
              onClick={() => stillTrue.mutate()}
            >
              ✓ Still true
            </button>
            <button
              type="button"
              data-testid={ids.statusEdit}
              className={buttonClass}
              onClick={() => setEditing(true)}
            >
              Edit status
            </button>
          </div>
        </div>
      )}
      <div className="mt-2 flex flex-wrap items-center gap-2 empty:hidden">
        {touch || editing ? healthSetBy : null}
        {editing ? healthControl : null}
      </div>
      {statusError === null ? null : (
        <p
          data-testid={ids.statusError}
          role="alert"
          className="mt-2 text-[length:var(--text-sm)] text-alert"
        >
          {statusError}
        </p>
      )}
    </section>
  );
}
