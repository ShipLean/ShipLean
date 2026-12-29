import { expect, test } from '@playwright/experimental-ct-react';
import type { Locator } from 'playwright';
import type { BacklogRowDto } from '@shiplean/core/api/views';
import {
  backlogView,
  itemRow,
  LOCK,
  planningView,
  PROJECT,
  treeRows,
  treeView,
} from '../ct/fixtures';
import { LevelHarness } from '../ct/LevelHarness';
import { FEATURE_ROWS, levelView } from '../ct/levelFixtures';
import { stubBacklog } from '../ct/stubApi';
import { stubLevel } from '../ct/stubLevels';
import { PlanningMode } from '../planning/PlanningMode';
import { backlogTestIds as ids } from '../testIds';
import { TreeMode } from '../tree/TreeMode';
import { ListMode } from './ListMode';

// A row whose state a board automation holds, in every table of the backlogs.

const at = (path: string) => ({ hooksConfig: { route: `/p/SHIP/backlogs/${path}` } });
const active = { id: 's-active', name: 'Active', category: 'inProgress' } as const;
const waiting = {
  id: 's-waiting',
  name: 'Waiting for customer feedback',
  category: 'inProgress',
} as const;
const LONG_AGENT = 'Release notes and changelog agent';

const lockOne = (rows: BacklogRowDto[], key: string) =>
  rows.map((row) => (row.key === key ? { ...row, stateLock: LOCK } : row));

async function expectLocked(rows: Locator, key: string, words = 'Claude is working') {
  const lock = rows.page().getByTestId(ids.rowLock);
  await expect(lock).toHaveCount(1);
  const held = rows.and(rows.page().locator(`[data-key="${key}"]`)).getByTestId(ids.rowLock);
  await expect(held).toHaveAccessibleName(words);
  await expect(held).toHaveAttribute('title', words);
  await expect(held.locator('.state-lock-icon')).toBeVisible();
  await expect(held.locator('.state-lock-ring')).toBeVisible();
}

test('BacklogRow_WhenLocked_ShouldShowTheLock in the list', async ({ mount, page }) => {
  const rows = [
    itemRow({ key: 'SHIP-1', state: active, stateLock: LOCK }),
    itemRow({ key: 'SHIP-2', state: active }),
  ];
  await stubBacklog(page, backlogView(rows));
  await mount(<ListMode project={PROJECT} />, at('stories'));
  await expectLocked(page.getByTestId(ids.row), 'SHIP-1');
});

test('BacklogRow_WhenLocked_ShouldShowTheLock in the tree', async ({ mount, page }) => {
  await stubBacklog(page, treeView(lockOne(treeRows().rows, 'SHIP-141')));
  await mount(<TreeMode project={PROJECT} />, at('stories?mode=tree'));
  await expectLocked(page.getByTestId(ids.row), 'SHIP-141');
});

test('BacklogRow_WhenLocked_ShouldShowTheLock in planning', async ({ mount, page }) => {
  const view = planningView();
  await stubBacklog(page, {
    ...view,
    sections: view.sections.map((section) => ({
      ...section,
      rows: lockOne(section.rows, 'SHIP-171'),
    })),
  });
  await mount(<PlanningMode project={PROJECT} />, at('stories?mode=planning'));
  await expectLocked(page.getByTestId(ids.row), 'SHIP-171');
});

test('BacklogRow_WhenLocked_ShouldShowTheLock on the levels', async ({ mount, page }) => {
  await stubLevel(page, levelView('features', lockOne(FEATURE_ROWS, 'SHIP-101')));
  await mount(<LevelHarness project={PROJECT} level="features" />, at('features'));
  await expectLocked(page.getByTestId(ids.row), 'SHIP-101');
});

// The amber, dotted ring of an agent that needs a person stands still.
test('BacklogRow_WhenTheAgentNeedsInput_ShouldStopTheRing', async ({ mount, page }) => {
  const lock = { ...LOCK, agentName: LONG_AGENT, phase: 'waiting' } as const;
  await stubBacklog(page, backlogView([itemRow({ key: 'SHIP-1', stateLock: lock })]));
  await mount(<ListMode project={PROJECT} />, at('stories'));
  await expectLocked(page.getByTestId(ids.row), 'SHIP-1', `${LONG_AGENT} needs input`);
  const ring = page.getByTestId(ids.rowLock).locator('.state-lock-ring');
  await expect(ring).toHaveCSS('border-top-style', 'dotted');
  await expect(ring).toHaveCSS('animation-name', 'none');
});

for (const state of [active, waiting]) {
  test(`BacklogRow_WhenLocked_ShouldNotWidenTheStateColumn: ${state.name}`, async ({
    mount,
    page,
  }) => {
    const column = page.locator(`[data-testid="${ids.columnHeader}"][data-column="state"]`);
    const row = page.getByTestId(ids.row);
    const measure = async (stateLock: typeof LOCK | null) => {
      await stubBacklog(page, backlogView([itemRow({ key: 'SHIP-1', state, stateLock })]));
      const component = await mount(<ListMode project={PROJECT} />, at('stories'));
      await expect(row.getByTestId(ids.state)).toHaveText(state.name);
      await expect(row.getByTestId(ids.rowLock)).toHaveCount(stateLock ? 1 : 0);
      const widths = {
        column: (await column.boundingBox())!.width,
        row: (await row.boundingBox())!.height,
      };
      if (stateLock) {
        // The marks stay inside the cell, and only a name with no room left beside them is cut.
        const cell = (await row.locator('td', { has: page.getByTestId(ids.state) }).boundingBox())!;
        const marks = (await row.getByTestId(ids.rowLock).boundingBox())!;
        expect(marks.x + marks.width).toBeLessThanOrEqual(cell.x + cell.width);
        const cut = await row
          .getByTestId(ids.state)
          .evaluate((e) => e.firstElementChild!.scrollWidth > e.firstElementChild!.clientWidth);
        expect(cut).toBe(state === waiting);
      }
      await component.unmount();
      return widths;
    };
    const free = await measure(null);
    expect(await measure(LOCK)).toEqual(free);
  });
}
