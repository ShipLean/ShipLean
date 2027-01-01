import type { CardDto, NoFeatureBoardViewDto, TaskboardCellDto } from '@shiplean/core/api/views';
import fixture from '../../../../../ShipLean.TestSupport/DtoFixtures/views/no-feature-board-view.json' with { type: 'json' };

/** The contract's board: the bug SHIP-190 with no tasks, and the loose tasks SHIP-182 (New) and SHIP-183 (Active). */
export const BOARD = fixture as unknown as NoFeatureBoardViewDto;

export const BUG_ID = BOARD.rows[0].parent!.id;
export const [NEW_ID, ACTIVE_ID, , CLOSED_ID] = BOARD.columns.map((c) => c.state.id);

const copy = (card: CardDto, n: number, overrides: Partial<CardDto>): CardDto => ({
  ...card,
  id: `${card.id}-${n}`,
  key: `SHIP-${1000 + n}`,
  ...overrides,
});

const inCell = (cells: TaskboardCellDto[], stateId: string, tasks: CardDto[]) =>
  cells.map((cell) => (cell.stateId === stateId ? { ...cell, tasks } : cell));

/** The loose task SHIP-182 as a task of the story or bug of `row`, in Active. */
export function taskUnder(row: NoFeatureBoardViewDto['rows'][number]): CardDto {
  const { id, key, type, title } = row.parent!;
  return copy(BOARD.rows[1].cells[0].tasks[0], 0, {
    id: `task-under-${id}`,
    state: BOARD.columns[1].state,
    parent: { id, key, type, title },
  });
}

/** `view` with that task in the given row. */
export function withTaskUnder(view: NoFeatureBoardViewDto, at: number): NoFeatureBoardViewDto {
  return {
    ...view,
    rows: view.rows.map((row, index) =>
      index === at ? { ...row, cells: inCell(row.cells, ACTIVE_ID, [taskUnder(row)]) } : row,
    ),
  };
}

/** The closed loose tasks of a board, in order. */
export const closedLoose = (view: NoFeatureBoardViewDto): CardDto[] =>
  view.rows.at(-1)!.cells.find((cell) => cell.stateId === CLOSED_ID)!.tasks;

/** The board of an old project: `count` closed stories and as many closed loose tasks. */
export function longBoard(count: number): NoFeatureBoardViewDto {
  const [bugRow, looseRow] = BOARD.rows;
  const closed = BOARD.columns[3].state;
  const loose = looseRow.cells[0].tasks[0];
  const numbers = Array.from({ length: count }, (_, n) => n);
  const closedRows = numbers.map((n) => ({
    ...bugRow,
    parent: copy(bugRow.parent!, n, { title: `Closed bug ${n}`, state: closed }),
  }));
  const looseCells: TaskboardCellDto[] = looseRow.cells.map((cell) =>
    cell.stateId === closed.id
      ? { ...cell, tasks: numbers.map((n) => copy(loose, count + n, { state: closed })) }
      : cell,
  );
  return { ...BOARD, rows: [bugRow, ...closedRows, { ...looseRow, cells: looseCells }] };
}
