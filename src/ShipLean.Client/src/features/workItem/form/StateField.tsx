import { createContext, useContext } from 'react';
import type { StateRef, WorkItemTypeId } from '@shiplean/core/api/refs';
import type { StateLockDto } from '@shiplean/core/api/workItems';
import { StateLockIcon } from '../../../components/stateLock/StateLockIcon';
import { lockedNote, stateLockChipText } from '../../../components/stateLock/stateLockText';
import { StateDot } from '../../../components/StateDot';
import { StateMenu } from '../../../components/StateMenu';
import { useTouchShell } from '../../../touch/useTouchShell';
import { FieldCell } from './FieldCell';
import { FieldMenu } from './FieldMenu';
import { useProjectStates } from '../workItemApi';
import { workItemTestIds as ids } from '../testIds';

// What the page knows about the lock on the item's state, for every state control on it: the field strips and the
// Feature's status editor. `note` is the line under the State field: why a change was refused or undone.
export const StateLockContext = createContext<{ lock: StateLockDto | null; note: string | null }>({
  lock: null,
  note: null,
});

// A locked field shows its lock where the caret is (FieldMenu draws the caret last in its button).
export const lockedCaretClass = '[&_button>span[aria-hidden]:last-child]:hidden';

export function StateField({
  projectId,
  type,
  value,
  changed,
  onChange,
}: {
  projectId: string;
  type: WorkItemTypeId;
  value: StateRef;
  changed: boolean;
  onChange: (state: StateRef) => void;
}) {
  const states = useProjectStates(projectId);
  const { lock, note } = useContext(StateLockContext);
  const { touch } = useTouchShell();
  const ofType = (states.data ?? [])
    .filter((state) => state.type === type)
    .sort((a, b) => a.order - b.order)
    .map(({ id, name, category }) => ({ id, name, category }));
  return (
    <FieldCell
      label="State"
      field="state"
      changed={changed}
      className={lock ? lockedCaretClass : ''}
    >
      <FieldMenu
        buttonTestId={ids.stateButton}
        // At touch the label is also the sheet's title; there the bar and the sheet's note say who holds the state.
        buttonLabel={lock && !touch ? `State, ${stateLockChipText(lock)}` : 'State'}
        look="cell"
        button={
          <>
            {/* On a tile a long name is cut here, so the lock after it stays inside the button. Above 900px the cell grows. */}
            <span className="touch:min-w-0 touch:truncate">
              <StateDot category={value.category} name={value.name} />
            </span>
            {lock ? <StateLockIcon lock={lock} /> : null}
          </>
        }
      >
        {(close) => (
          <StateMenu
            states={ofType}
            currentId={value.id}
            lockedNote={lock ? lockedNote(lock) : undefined}
            onClose={close}
            onSelect={(id) => {
              const picked = ofType.find((state) => state.id === id);
              if (picked) onChange(picked);
              close();
            }}
          />
        )}
      </FieldMenu>
      {note ? (
        // Above 900px the cell takes the sentence's width, or a value's width would cut it into a tall column. At touch it
        // wraps to its tile.
        <p
          data-testid={ids.stateNote}
          role="alert"
          className="m-0 w-56 text-[length:var(--text-xs)] text-alert touch:w-auto"
        >
          {note}
        </p>
      ) : null}
    </FieldCell>
  );
}
