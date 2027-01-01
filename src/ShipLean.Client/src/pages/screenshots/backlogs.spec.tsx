import { expect } from '@playwright/experimental-ct-react';
import type { BacklogRowDto } from '@shiplean/core/api/views';
import {
  backlogView,
  itemRow,
  LOCK,
  planningSprints,
  planningView,
  ROWS,
  treeRows,
  treeView,
} from '../../features/backlog/ct/fixtures';
import {
  EPIC_ROWS,
  FEATURE_ROWS,
  FEATURE_TREE_ROWS,
  levelView,
} from '../../features/backlog/ct/levelFixtures';
import { stubBacklog } from '../../features/backlog/ct/stubApi';
import { stubLevel } from '../../features/backlog/ct/stubLevels';
import { backlogTestIds } from '../../features/backlog/testIds';
import { shellTestIds } from '../../features/shell/testIds';
import { pageShots } from './shoot';
import { stubShell, stubSprintsOff } from './shellStub';

const { rows: TREE_ROWS } = treeRows();

// The lock-list mock-up: one agent working, one starting, one waiting for a person, and two rows that are free.
const ACTIVE = { id: 's-active', name: 'Active', category: 'inProgress' } as const;
const CHECKOUT = {
  id: 'id-SHIP-101',
  key: 'SHIP-101',
  type: { id: 'feature', name: 'Feature' },
  title: 'Checkout v2',
} as const;
const lockRow = (n: number, title: string, extra: Partial<BacklogRowDto> = {}) =>
  itemRow({
    key: `SHIP-${n}`,
    rank: n,
    title,
    state: ACTIVE,
    parent: CHECKOUT,
    ...extra,
  });
const LOCKED_ROWS: BacklogRowDto[] = [
  lockRow(141, 'Pay with saved card', { stateLock: LOCK }),
  lockRow(144, 'Address autocomplete', { stateLock: { ...LOCK, phase: 'starting' } }),
  lockRow(153, 'Voucher total is off by a cent', {
    type: { id: 'bug', name: 'Bug' },
    stateLock: { ...LOCK, phase: 'waiting' },
  }),
  lockRow(158, 'Gift card balance check'),
  lockRow(160, 'Biometric sign-in', { state: { id: 's-new', name: 'New', category: 'proposed' } }),
];

pageShots([
  {
    name: 'backlog',
    route: '/p/SHIP/backlogs/stories',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await stubBacklog(page, backlogView(ROWS));
    },
    ready: (page) => expect(page.getByTestId(backlogTestIds.row)).toHaveCount(ROWS.length),
  },
  {
    name: 'lock-list',
    route: '/p/SHIP/backlogs/stories',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await stubBacklog(page, backlogView(LOCKED_ROWS));
    },
    ready: (page) => expect(page.getByTestId(backlogTestIds.rowLock)).toHaveCount(3),
  },
  {
    name: 'backlog-tree',
    route: '/p/SHIP/backlogs/stories?mode=tree',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await stubBacklog(page, treeView(TREE_ROWS));
    },
    ready: (page) => expect(page.getByTestId(backlogTestIds.treeGroup).first()).toBeVisible(),
  },
  {
    name: 'features',
    route: '/p/SHIP/backlogs/features',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await stubLevel(page, levelView('features', FEATURE_ROWS));
    },
    ready: (page) => expect(page.getByTestId(backlogTestIds.row)).toHaveCount(FEATURE_ROWS.length),
  },
  {
    name: 'features-tree',
    route: '/p/SHIP/backlogs/features?mode=tree',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await stubLevel(page, levelView('features', FEATURE_TREE_ROWS, 'tree'));
    },
    ready: (page) => expect(page.getByTestId(backlogTestIds.treeGroup)).toHaveCount(3),
  },
  {
    name: 'features-epics',
    route: '/p/SHIP/backlogs/epics',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await stubLevel(page, levelView('epics', EPIC_ROWS));
    },
    ready: (page) => expect(page.getByTestId(backlogTestIds.row)).toHaveCount(EPIC_ROWS.length),
  },
  {
    name: 'planning',
    route: '/p/SHIP/backlogs/stories?mode=planning',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await stubBacklog(page, planningView(), { sprints: planningSprints() });
    },
    ready: (page) => expect(page.getByTestId(backlogTestIds.planningSection)).toHaveCount(4),
  },
  {
    name: 'user-menu',
    route: '/p/SHIP/backlogs/stories',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await stubBacklog(page, backlogView(ROWS));
    },
    ready: (page) => expect(page.getByTestId(backlogTestIds.row)).toHaveCount(ROWS.length),
    act: async (page) => {
      await page.getByTestId(shellTestIds.userButton).click();
      await expect(page.getByTestId(shellTestIds.userMenu)).toBeVisible();
    },
  },
]);

// Sprints off (SHIP-810): one ranked list, with no Planning mode, pull line or sprint chip.
pageShots([
  {
    name: 'backlog-sprintless',
    route: '/p/SHIP/backlogs/stories',
    shell: true,
    arrange: async (page) => {
      await stubShell(page);
      await stubSprintsOff(page);
      await stubBacklog(page, backlogView(ROWS));
    },
    ready: async (page) => {
      await expect(page.getByTestId(backlogTestIds.row)).toHaveCount(ROWS.length);
      await expect(page.getByTestId(shellTestIds.sideMenu)).toContainText('Task boards');
    },
  },
]);
