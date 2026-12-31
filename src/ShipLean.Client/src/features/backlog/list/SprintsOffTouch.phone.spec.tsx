import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import { touchTestIds } from '../../../touch/testIds';
import { stubSprintsOff } from '../../shell/shellFixtures';
import { backlogView, itemRow, PROJECT } from '../ct/fixtures';
import { SelectModeHarness } from '../ct/SelectModeHarness';
import { stubBacklog } from '../ct/stubApi';
import { backlogTestIds as ids } from '../testIds';
import { ListMode } from './ListMode';

// The phone's Stories list with sprints off. Runs in the CT phone project.

const route = { hooksConfig: { route: '/p/SHIP/backlogs/stories' } };
const ROWS = [
  itemRow({
    key: 'SHIP-160',
    rank: 1,
    sprint: { id: 'sp24', name: 'Sprint 24', status: 'current' },
  }),
  itemRow({ key: 'SHIP-161', rank: 2 }),
];
const action = (page: Page, id: string) =>
  page.locator(`[data-testid="${touchTestIds.actionSheetRow}"][data-action-id="${id}"]`);
const rowOf = (page: Page, key: string) =>
  page.locator(`[data-testid="${ids.row}"][data-key="${key}"]`);

async function open(
  mount: (node: React.JSX.Element, options?: object) => Promise<unknown>,
  page: Page,
) {
  await stubBacklog(page, backlogView(ROWS));
  await stubSprintsOff(page);
  await mount(
    <SelectModeHarness>
      <ListMode project={PROJECT} />
    </SelectModeHarness>,
    route,
  );
  await expect(page.getByTestId(ids.row)).toHaveCount(2);
}

test('TouchRow_WhenSprintsOff_ShouldShowNoSprintChipOrSprintAction', async ({ mount, page }) => {
  await open(mount, page);
  await expect(page.getByTestId(ids.sprintChip)).toHaveCount(0);

  await rowOf(page, 'SHIP-160').getByTestId(touchTestIds.moreButton).tap();

  await expect(action(page, 'top')).toBeVisible();
  await expect(action(page, 'sprint')).toHaveCount(0);
});

test('BulkBar_WhenTouchAndSprintsOff_ShouldOfferNoMoveToSprint', async ({ mount, page }) => {
  await open(mount, page);

  await page.getByTestId(touchTestIds.moreButton).first().tap();
  await expect(action(page, 'select')).toContainText(
    'Then change state or points for many at once',
  );
  await action(page, 'select').tap();
  await rowOf(page, 'SHIP-160').getByTestId(ids.touchRowSelect).tap();

  await expect(page.getByTestId(ids.bulkTouchPoints)).toBeVisible();
  await expect(page.getByTestId(ids.bulkTouchSprint)).toHaveCount(0);
});
