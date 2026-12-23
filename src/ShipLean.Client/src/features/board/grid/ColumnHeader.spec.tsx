import { expect, test } from '@playwright/experimental-ct-react';
import { ColumnPartsHarness } from '../ct/ColumnPartsHarness';
import { GridHarness } from '../ct/GridHarness';
import { column, storiesBoard } from '../ct/fixtures';
import { boardTestIds as ids } from '../testIds';

const done = { id: 's-done', name: 'Done', category: 'completed' } as const;
const open = { id: 's-open', name: 'Open', category: 'proposed' } as const;

test('ColumnHeader_WhenTheStateRepeatsTheName_ShouldLeaveItOut', async ({ mount, page }) => {
  const board = storiesBoard();
  await mount(
    <GridHarness
      view={{
        ...board,
        columns: [
          column({
            id: 'c1',
            name: ' done ',
            states: [
              { type: 'story', state: done },
              { type: 'bug', state: done },
            ],
          }),
          ...board.columns.slice(1),
        ],
      }}
    />,
  );
  const header = page.getByTestId(ids.columnHeader).first();
  await expect(header.getByTestId(ids.columnName)).toBeVisible();
  await expect(header.getByTestId(ids.columnMap)).toHaveCount(0);
});

test('ColumnHeader_WhenTheStateDiffersOrThereAreSeveral_ShouldListThem', async ({
  mount,
  page,
}) => {
  const board = storiesBoard();
  await mount(
    <GridHarness
      view={{
        ...board,
        columns: [
          column({ id: 'c1', name: 'Done', states: [{ type: 'story', state: open }] }),
          column({
            id: 'c2',
            name: 'Done',
            states: [
              { type: 'story', state: done },
              { type: 'bug', state: open },
            ],
          }),
          ...board.columns.slice(2),
        ],
      }}
    />,
  );
  await expect(page.getByTestId(ids.columnHeader).nth(0).getByTestId(ids.columnMap)).toHaveText(
    'Open',
  );
  await expect(page.getByTestId(ids.columnHeader).nth(1).getByTestId(ids.columnMap)).toHaveText(
    'Done · Open',
  );
});

test('ColumnHeaders_WhenOnlySomeHaveAStateLine_ShouldBeTheSameHeight', async ({ mount, page }) => {
  const board = storiesBoard();
  await mount(
    <GridHarness
      view={{
        ...board,
        columns: [
          column({ id: 'c1', name: 'Done', states: [{ type: 'story', state: done }] }),
          column({ id: 'c2', name: 'Waiting', states: [{ type: 'story', state: open }] }),
          ...board.columns.slice(2),
        ],
      }}
    />,
  );
  const headers = page.getByTestId(ids.columnHeader);
  await expect(headers.nth(0).getByTestId(ids.columnMap)).toHaveCount(0);
  await expect(headers.nth(1).getByTestId(ids.columnMap)).toBeVisible();
  const first = await headers.nth(0).boundingBox();
  const second = await headers.nth(1).boundingBox();
  expect(first!.height).toBeCloseTo(second!.height, 0);
});

// Keeps the harness import honest for the phone column page the touch specs draw.
test('ColumnHeader_WhenDrawnOnItsOwn_ShouldShowTheName', async ({ mount, page }) => {
  await mount(<ColumnPartsHarness part="header" />);
  await expect(page.getByTestId(ids.columnName)).toBeVisible();
});
