import { afterEach, expect, test, vi } from 'vitest';
import tokenBoards from '../../../ShipLean.TestSupport/DtoFixtures/views/task-boards-tokens.json';
import boards from '../../../ShipLean.TestSupport/DtoFixtures/views/task-boards.json';
import { getTaskBoards, taskBoardsKeys } from './taskBoards';
import type { TaskBoardsDto } from './views';

// Typecheck fails if a fixture lacks a field, has one of the wrong type, or has one the type doesn't declare.
type DeepWiden<T> = T extends string
  ? string
  : T extends number
    ? number
    : T extends boolean
      ? boolean
      : T extends readonly (infer U)[]
        ? DeepWiden<U>[]
        : T extends object
          ? { [K in keyof T]: DeepWiden<T[K]> }
          : T;

type NoExtraKeys<U, T> = U extends readonly (infer UE)[]
  ? T extends readonly (infer TE)[]
    ? NoExtraKeys<UE, TE>[]
    : U
  : U extends object
    ? T extends object
      ? { [K in keyof U]: K extends keyof T ? NoExtraKeys<U[K], T[K]> : never }
      : U
    : U;

function typed<T>() {
  return <U extends DeepWiden<T>>(value: U & NoExtraKeys<U, DeepWiden<T>>): DeepWiden<T> => value;
}

afterEach(() => {
  vi.unstubAllGlobals();
});

test('TaskBoardsDto_WhenSerialised_ShouldMatchTheFixture', async () => {
  const fetchStub = vi
    .fn()
    .mockResolvedValue(new Response(JSON.stringify(typed<TaskBoardsDto>()(boards))));
  vi.stubGlobal('fetch', fetchStub);

  const list = await getTaskBoards('p/1');

  const [url, init] = fetchStub.mock.calls[0] as [string, RequestInit];
  expect([init.method, url]).toEqual(['GET', '/api/projects/p%2F1/task-boards']);
  expect(list.noFeature.looseTasks).toBe(2);
  expect(taskBoardsKeys.list('p')).toEqual(['projects', 'p', 'task-boards']);
});

test('TaskBoardsDto_WhenATokenProject_ShouldMatchTheFixture', async () => {
  vi.stubGlobal(
    'fetch',
    vi.fn().mockResolvedValue(new Response(JSON.stringify(typed<TaskBoardsDto>()(tokenBoards)))),
  );

  const list = await getTaskBoards('p');

  expect([list.features[0]?.pointsTotal, list.features[0]?.tokens?.left]).toEqual([null, 610000]);
  expect(list.noFeature.tokens?.total).toBe(180000);
});
