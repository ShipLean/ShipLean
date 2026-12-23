import { useDroppable } from '@dnd-kit/core';
import type { BoardCellDto } from '@shiplean/core/api/views';
import { DraggableCard } from '../cards/DraggableCard';
import { DropLine } from '../cards/DropLine';
import { useTouchOver } from '../moves/touch/TouchOverContext';
import { boardTestIds as ids } from '../testIds';
import type { BoardContext } from './boardContext';
import { NewCard } from './NewCard';
import { ShowOlder } from './ShowOlder';
import type { Track } from './layout';

// One cell: a lane's cards in one column (or one half of a split column). The first column of the default lane also
// holds "+ New"; a Done cell offers Show older when it hides cards.
export function Cell({
  cell,
  track,
  laneId,
  context,
  offersNew,
}: {
  cell: BoardCellDto | undefined;
  track: Track;
  laneId: string;
  context: BoardContext;
  offersNew: boolean;
}) {
  const {
    projectId,
    projectKey,
    boardId,
    level,
    compact,
    settings,
    onExpand,
    flashing,
    onRollupClick,
    tags,
  } = context;
  // Only a phone shows it: a column with nothing to show in a lane would otherwise be a blank box.
  const empty = !offersNew && (cell?.cards ?? []).length === 0 && !(cell && cell.olderCount > 0);
  const place = { laneId, columnId: track.column.id, done: track.doneHalf };
  const cellKey = `cell:${laneId}:${track.column.id}:${track.doneHalf}`;
  const over = useTouchOver().over;
  // A lifted card over this cell's end (the drop line at the bottom), or over one of its cards (lands above that card).
  const touchOver = over === cellKey;
  const touchLandsHere = touchOver || (cell?.cards ?? []).some((card) => card.id === over);
  const { setNodeRef, isOver } = useDroppable({
    id: cellKey,
    data: { kind: 'cell', ...place },
  });
  return (
    <div
      ref={setNodeRef}
      data-testid={ids.cell}
      data-drop-target={cellKey}
      data-over={isOver}
      data-lane={laneId}
      data-column={track.column.id}
      data-done-half={track.doneHalf}
      className="flex min-h-16 min-w-0 flex-col gap-1.5 rounded-control p-1.5 touch:min-h-12 touch:gap-2 touch:p-2"
      style={{
        background: track.doneHalf
          ? 'color-mix(in srgb, var(--color-surface-2) 30%, transparent)'
          : 'color-mix(in srgb, var(--color-surface-2) 55%, transparent)',
        border: track.doneHalf ? '1px dashed var(--color-border)' : undefined,
        // The cell a card would land in is outlined: under the pointer for a mouse drag (dnd-kit), and wherever a lifted
        // card would land for a touch drag (BACKLOG-21).
        outline: isOver || touchLandsHere ? '2px solid var(--color-accent)' : undefined,
      }}
    >
      {offersNew ? <NewCard projectId={projectId} boardId={boardId} level={level} /> : null}
      {(cell?.cards ?? []).map((card) => (
        <DraggableCard
          place={place}
          key={card.id}
          card={card}
          projectKey={projectKey}
          level={level}
          compact={compact}
          settings={settings}
          inDone={track.last}
          flashing={flashing.has(card.id)}
          tagsShown={tags.shown}
          pickedTags={tags.picked}
          onTagClick={tags.onClick}
          onRollupClick={onRollupClick && ((type) => onRollupClick(card.id, card.key, type))}
        />
      ))}
      {isOver || touchOver ? <DropLine /> : null}
      {empty ? (
        <p
          data-testid={ids.cellEmpty}
          className="hidden px-1 py-1.5 text-center text-[length:var(--text-xs)] text-ink-muted touch:block"
        >
          No cards
        </p>
      ) : null}
      {cell && cell.olderCount > 0 && cell.olderCursor !== null ? (
        <ShowOlder count={cell.olderCount} cursor={cell.olderCursor} onExpand={onExpand} />
      ) : null}
    </div>
  );
}
