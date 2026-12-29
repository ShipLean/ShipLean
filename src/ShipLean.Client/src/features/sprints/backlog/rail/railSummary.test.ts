import { expect, test } from 'vitest';
import type { StateCategory, UserRef } from '@shiplean/core/api/refs';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { railSummary } from './railSummary';

const priya = { id: 'u1', name: 'Priya' } as UserRef;

const item = (
  key: string,
  type: 'story' | 'task' | 'bug' | 'action',
  category: StateCategory,
  options: { assignee?: UserRef; points?: number } = {},
) =>
  ({
    id: key,
    key,
    title: `Title ${key}`,
    type: { id: type, name: type },
    state: { id: category, name: category, category },
    assignee: options.assignee ?? null,
    points: options.points ?? null,
  }) as unknown as WorkItemDto;

test('railSummary lists the unassigned, not started items, each story before its tasks and the loose tasks last', () => {
  const summary = railSummary(
    [
      {
        story: item('S1', 'story', 'proposed'),
        tasks: [item('T1', 'task', 'proposed'), item('T2', 'task', 'inProgress')],
      },
      { story: item('S2', 'bug', 'proposed', { assignee: priya }), tasks: [] },
    ],
    [item('T9', 'task', 'proposed')],
  );
  expect(summary.ready.map((r) => [r.item.key, r.sub])).toEqual([
    ['S1', 'S1'],
    ['T1', 'Title S1'],
    ['T9', 'T9'],
  ]);
});

test('railSummary counts what each person has in progress and ignores other categories and the unassigned', () => {
  const summary = railSummary(
    [
      {
        story: item('S1', 'story', 'inProgress', { assignee: priya }),
        tasks: [
          item('T1', 'task', 'inProgress', { assignee: priya }),
          item('T2', 'task', 'completed', { assignee: priya }),
          item('T3', 'task', 'inProgress'),
        ],
      },
    ],
    [],
  );
  expect(summary.activeByUser.get('u1')?.map((item) => item.key)).toEqual(['S1', 'T1']);
  expect(summary.activeByUser.size).toBe(1);
});

test("railSummary keeps each person's active items apart, in backlog order", () => {
  const tom = { id: 'u2', name: 'Tom' } as UserRef;
  const summary = railSummary(
    [
      {
        story: item('S1', 'story', 'inProgress', { assignee: tom }),
        tasks: [item('T1', 'task', 'inProgress', { assignee: priya })],
      },
      { story: item('S2', 'bug', 'inProgress', { assignee: priya }), tasks: [] },
    ],
    [item('T9', 'task', 'inProgress', { assignee: tom })],
  );
  expect(summary.activeByUser.get('u1')?.map((i) => i.key)).toEqual(['T1', 'S2']);
  expect(summary.activeByUser.get('u2')?.map((i) => i.key)).toEqual(['S1', 'T9']);
});

test('railSummary sums action item points with story and bug points', () => {
  const summary = railSummary(
    [
      { story: item('S1', 'story', 'inProgress', { points: 5 }), tasks: [] },
      { story: item('A1', 'action', 'inProgress', { points: 2 }), tasks: [] },
      { story: item('A2', 'action', 'completed', { points: 1 }), tasks: [] },
    ],
    [],
  );
  expect(summary.points).toEqual({ proposed: 0, inProgress: 7, resolved: 0, completed: 1 });
});

test('railSummary sums story and bug points by category and leaves task points out', () => {
  const summary = railSummary(
    [
      {
        story: item('S1', 'story', 'inProgress', { points: 5 }),
        tasks: [item('T1', 'task', 'inProgress', { points: 3 })],
      },
      { story: item('S2', 'bug', 'inProgress', { points: 2 }), tasks: [] },
      { story: item('S3', 'story', 'completed', { points: 8 }), tasks: [] },
      { story: item('S4', 'story', 'proposed'), tasks: [] },
    ],
    [],
  );
  expect(summary.points).toEqual({ proposed: 0, inProgress: 7, resolved: 0, completed: 8 });
});

test('railSummary has no points by state in a project that estimates in tokens', () => {
  const summary = railSummary(
    [{ story: item('S1', 'story', 'proposed'), tasks: [] }],
    [],
    'tokens',
  );
  expect(summary.ready.map((r) => r.item.key)).toEqual(['S1']);
  expect(summary.points).toBeNull();
});
