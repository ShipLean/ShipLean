import { useState } from 'react';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { lockedNote, stateLockChipText } from '../../../components/stateLock/stateLockText';
import { StateDot } from '../../../components/StateDot';
import { StateMenu } from '../../../components/StateMenu';
import { Sheet } from '../../../touch/Sheet';
import { RowLock } from '../../backlog/list/ListCell';
import { sprintsTestIds as ids } from '../testIds';
import { CutStateName, type StateChanger } from './RowStateMenu';

/**
 * A row's state at touch (SHIP-724 D3): a 28px pill inside a 32px hit area that opens the States sheet, "State of {key}"
 * with the item's title under it. The sheet is the shared `StateMenu` (K1b); picking another state applies it and closes
 * the sheet.
 */
export function StatesSheet({ item, changer }: { item: WorkItemDto; changer: StateChanger }) {
  const lock = item.stateLock;
  const [open, setOpen] = useState(false);
  const options = changer.states
    .filter((state) => state.type === item.type.id && state.category !== 'removed')
    .sort((a, b) => a.order - b.order);
  return (
    <>
      {/* The lock stands beside the pill, which may shrink: a long state name is cut and the lock is not. */}
      <span className="inline-flex max-w-full min-w-0 items-center gap-2">
        <button
          type="button"
          data-testid={ids.stateButton}
          aria-label={`State of ${item.key}: ${item.state.name}${lock ? `, ${stateLockChipText(lock)}` : ''}`}
          aria-haspopup="dialog"
          aria-expanded={open}
          disabled={changer.busy}
          className="relative inline-flex h-[var(--touch-target)] min-w-0 cursor-pointer items-center border-0 bg-transparent p-0 text-[length:var(--text-sm)] text-ink disabled:cursor-default disabled:opacity-60"
          onClick={() => setOpen(true)}
        >
          <span
            className={`inline-flex h-7 max-w-full min-w-0 items-center gap-1.5 rounded-full border px-2 ${open ? 'border-signal bg-signal-soft' : 'border-edge bg-panel'}`}
          >
            {lock ? (
              <CutStateName state={item.state} />
            ) : (
              <>
                <StateDot category={item.state.category} name={item.state.name} />
                <span aria-hidden="true" className="text-[9px] text-ink-muted">
                  ▾
                </span>
              </>
            )}
          </span>
        </button>
        {lock ? <RowLock lock={lock} /> : null}
      </span>
      <Sheet
        open={open}
        title={`State of ${item.key}`}
        subtitle={item.title}
        onClose={() => setOpen(false)}
      >
        {/* K1b: the states under their category headings, the current one ticked and tinted. */}
        <StateMenu
          states={options}
          currentId={item.state.id}
          title={`State of ${item.key}`}
          lockedNote={lock ? lockedNote(lock) : undefined}
          onClose={() => setOpen(false)}
          onSelect={(stateId) => {
            setOpen(false);
            if (stateId !== item.state.id) changer.onChange(item, stateId);
          }}
        />
      </Sheet>
    </>
  );
}
