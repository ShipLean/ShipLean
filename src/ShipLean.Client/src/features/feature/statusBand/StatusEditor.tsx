import { useContext } from 'react';
import type { StateRef } from '@shiplean/core/api/refs';
import { StateLockIcon } from '../../../components/stateLock/StateLockIcon';
import { lockedNote, stateLockChipText } from '../../../components/stateLock/stateLockText';
import { StateDot } from '../../../components/StateDot';
import { StateMenu } from '../../../components/StateMenu';
import { useTouchShell } from '../../../touch/useTouchShell';
import { FieldMenu } from '../../workItem/form/FieldMenu';
import { textareaClass } from '../../workItem/form/inputClasses';
import { lockedCaretClass, StateLockContext } from '../../workItem/form/StateField';
import { useProjectStates } from '../../workItem/workItemApi';
import type { FeatureRegionProps } from '../FeatureRegionProps';
import { featureTestIds as ids } from '../testIds';

// The band editor: the state menu and the status line, both edits to the form's draft that its Save writes.
export function StatusEditor({
  projectId,
  draft,
  setField,
  onDone,
  onCancel,
}: Pick<FeatureRegionProps, 'draft' | 'setField'> & {
  projectId: string;
  onDone: () => void;
  onCancel: () => void;
}) {
  const { touch } = useTouchShell();
  const states = useProjectStates(projectId);
  const { lock } = useContext(StateLockContext);
  const ofType = (states.data ?? [])
    .filter((state) => state.type === 'feature')
    .sort((a, b) => a.order - b.order)
    .map(({ id, name, category }) => ({ id, name, category }));
  const pick = (stateId: string, close: () => void) => {
    const picked: StateRef | undefined = ofType.find((state) => state.id === stateId);
    if (picked) setField({ state: picked });
    close();
  };
  return (
    <div data-testid={ids.statusEditor} className="grid grid-cols-[minmax(0,1fr)] gap-3">
      <div className={`grid gap-1 ${lock ? lockedCaretClass : ''}`}>
        <span className="text-[length:var(--text-xs)] font-semibold tracking-wide text-ink-muted uppercase">
          State
        </span>
        <FieldMenu
          buttonTestId={ids.statusEditState}
          buttonLabel={lock && !touch ? `State, ${stateLockChipText(lock)}` : 'State'}
          button={
            <>
              <StateDot category={draft.state.category} name={draft.state.name} />
              {lock ? <StateLockIcon lock={lock} /> : null}
            </>
          }
        >
          {(close) => (
            <StateMenu
              states={ofType}
              currentId={draft.state.id}
              lockedNote={lock ? lockedNote(lock) : undefined}
              onClose={close}
              onSelect={(stateId) => pick(stateId, close)}
            />
          )}
        </FieldMenu>
      </div>
      <label className="grid gap-1">
        <span className="text-[length:var(--text-xs)] font-semibold tracking-wide text-ink-muted uppercase">
          Status · one honest line
        </span>
        <textarea
          data-testid={ids.statusEditLine}
          rows={2}
          value={draft.statusLine}
          onChange={(event) => setField({ statusLine: event.target.value })}
          className={`${textareaClass} min-h-0 font-[family-name:var(--font-sans)] touch:min-h-20`}
        />
      </label>
      <p className="text-[length:var(--text-xs)] text-ink-muted">
        Saving sets Verified at to now. The old line stays in History.
      </p>
      <div className="flex flex-wrap items-center gap-3 touch:gap-2">
        <button
          type="button"
          data-testid={ids.statusEditSave}
          className="h-7 rounded-control border border-edge bg-panel px-3 text-[length:var(--text-sm)] hover:bg-signal-soft touch:h-10 touch:flex-1"
          onClick={onDone}
        >
          Done editing
        </button>
        <button
          type="button"
          data-testid={ids.statusEditCancel}
          className="h-7 rounded-control px-3 text-[length:var(--text-sm)] text-ink-muted hover:bg-signal-soft touch:h-10 touch:flex-1"
          onClick={onCancel}
        >
          Cancel
        </button>
        <span
          data-testid={ids.statusEditHint}
          className="text-[length:var(--text-xs)] text-ink-muted touch:basis-full"
        >
          {touch
            ? 'Save writes it with any other changes.'
            : 'Save in the header writes it with any other changes.'}
        </span>
      </div>
    </div>
  );
}
