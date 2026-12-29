import { useState, type ReactNode } from 'react';
import type { BacklogRowDto } from '@shiplean/core/api/views';
import { StateDot } from '../../../../components/StateDot';
import { TypeIcon } from '../../../../components/TypeIcon';
import { TouchHandle } from '../../touch/TouchHandle';
import { TouchRow } from '../../touch/TouchRow';
import { TouchRowGhost } from '../../touch/TouchRowGhost';
import { backlogTestIds as ids } from '../../testIds';
import { visibleRows } from '../treeRows';
import { GroupRollup } from '../TreeGroupRow';
import { treeParents } from './treePath';
import { useTouchReparent } from './useTouchReparent';

// A group's header at touch: a caret at least --touch-target square, the path from its Epic down ("Checkout › Address
// autocomplete", never cut) and its roll-up. It is a drop target for a lifted handle, and lights while one is over it.
export function TouchTreeGroup({
  row,
  parents,
  open,
  rollup,
  over = false,
  onToggle,
}: {
  row: BacklogRowDto;
  // The ancestors above it, "Epic › Feature ›", or '' for an Epic and the No parent group.
  parents: string;
  open: boolean;
  // The roll-up on the right.
  rollup: ReactNode;
  over?: boolean;
  onToggle: () => void;
}) {
  // An estimate and its sum are wide: in a token project the key and title run as text, so a word breaks only when it
  // doesn't fit a line alone, and the roll-up takes a line of its own when it doesn't fit beside them.
  const wraps = row.tokens != null;
  return (
    <div
      data-testid={ids.treeGroup}
      data-kind={row.kind}
      data-key={row.key}
      data-drop-target={row.id}
      data-over={over}
      className={`flex min-h-[var(--touch-target)] items-stretch border-b border-edge text-[length:var(--text-sm)] ${over ? 'bg-signal-soft' : 'bg-panel'}`}
    >
      <button
        type="button"
        data-testid={ids.treeCaret}
        aria-expanded={open}
        aria-label={`${open ? 'Collapse' : 'Expand'} ${row.title}`}
        className="flex min-h-[var(--touch-target)] min-w-[var(--touch-target)] flex-none items-center justify-center text-ink-muted"
        onClick={onToggle}
      >
        {open ? '▼' : '▶'}
      </button>
      <div
        className={`flex min-w-0 flex-1 items-center gap-2 py-1.5 pr-3 ${wraps ? 'flex-wrap gap-y-0.5' : ''}`}
      >
        <div className={`min-w-0 ${wraps ? 'flex-auto' : 'flex-1'}`}>
          {parents !== '' ? (
            <div
              data-testid={ids.treeGroupPath}
              className="break-words text-[length:var(--text-xs)] text-ink-muted"
            >
              {parents}
            </div>
          ) : null}
          <div className={wraps ? 'break-words *:mr-1' : 'flex min-w-0 items-center gap-1.5'}>
            {row.kind === 'group' && row.type ? <TypeIcon type={row.type.id} /> : null}
            {row.kind === 'group' ? (
              <span data-testid={ids.key} className="flex-none text-ink-muted">
                {row.key}
              </span>
            ) : null}
            {wraps ? ' ' : null}
            <span
              data-testid={ids.title}
              className={`min-w-0 break-words ${row.kind === 'group' ? 'font-semibold' : 'text-ink-muted'}`}
            >
              {row.title}
            </span>
          </div>
        </div>
        {row.state ? <StateDot category={row.state.category} name={row.state.name} /> : null}
        <span
          data-testid={ids.treeRollup}
          data-warn={row.sumWarn}
          className={`flex-none text-right text-[length:var(--text-xs)] ${wraps ? 'ml-auto' : ''} ${row.sumWarn ? 'text-caution' : 'text-ink-muted'}`}
        >
          {rollup}
        </span>
      </div>
    </div>
  );
}

// One story in the tree: a TouchRow, never indented, with its drag handle while handles are on. It fades while lifted.
function TouchTreeItem({
  row,
  projectKey,
  handle,
  flash,
  onOver,
  onDrop,
}: {
  row: BacklogRowDto;
  projectKey: string;
  handle: boolean;
  flash: boolean;
  onOver: (targetId: string | null) => void;
  onDrop: (targetId: string | null) => void;
}) {
  const [lifted, setLifted] = useState(false);
  return (
    <div className={lifted ? 'opacity-40' : ''}>
      <TouchRow
        row={row}
        projectKey={projectKey}
        flash={flash}
        handle={
          handle ? (
            <TouchHandle
              rowId={row.id}
              rank={row.rank ?? ''}
              onOver={onOver}
              onDrop={onDrop}
              onLiftedChange={setLifted}
              ghost={<TouchRowGhost row={row} />}
            />
          ) : undefined
        }
      />
    </div>
  );
}

/**
 * The Stories tree at touch (900px and below, SHIP-716 D6): a path header per group and a TouchRow per story, none of
 * them indented. A story is lifted by its handle and dropped on a group header (or another story); the drop goes to
 * `onDrop`, TreeMode's one write. `handles` is false while filtering or selecting.
 */
export function TouchTree({
  rows,
  projectKey,
  handles,
  includeCompleted,
  flashing,
  filtered,
  addRow,
  onDrop,
}: {
  rows: BacklogRowDto[];
  projectKey: string;
  handles: boolean;
  includeCompleted: boolean;
  flashing: ReadonlySet<string>;
  filtered: boolean;
  addRow?: ReactNode;
  onDrop: (active: BacklogRowDto, over: BacklogRowDto) => void;
}) {
  const [collapsed, setCollapsed] = useState<ReadonlySet<string>>(new Set());
  const reparent = useTouchReparent(rows, onDrop);
  function toggle(id: string) {
    const next = new Set(collapsed);
    if (!next.delete(id)) next.add(id);
    setCollapsed(next);
  }
  return (
    <div data-testid={ids.touchTree} className="min-w-0 flex-1">
      <div data-testid={ids.list}>
        {addRow}
        {visibleRows(rows, collapsed).map((row) =>
          row.kind === 'item' ? (
            <TouchTreeItem
              key={row.id}
              row={row}
              projectKey={projectKey}
              handle={handles}
              flash={flashing.has(row.id)}
              onOver={reparent.over}
              onDrop={(target) => reparent.drop(row.id, target)}
            />
          ) : (
            <TouchTreeGroup
              key={row.id}
              row={row}
              parents={treeParents(rows, row)}
              open={!collapsed.has(row.id)}
              over={reparent.overId === row.id}
              rollup={<GroupRollup row={row} includeCompleted={includeCompleted} />}
              onToggle={() => toggle(row.id)}
            />
          ),
        )}
        {rows.length === 0 ? (
          <div
            data-testid={ids.noRows}
            className="flex h-16 items-center justify-center text-[length:var(--text-sm)] text-ink-muted"
          >
            {filtered ? 'Nothing matches this filter' : 'Nothing to show'}
          </div>
        ) : null}
      </div>
    </div>
  );
}
