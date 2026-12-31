import { afterEach, expect, test, vi } from 'vitest';
import conflict from '../../../ShipLean.TestSupport/DtoFixtures/views/no-feature-board-move-conflict.json';
import moved from '../../../ShipLean.TestSupport/DtoFixtures/views/no-feature-board-move-result.json';
import board from '../../../ShipLean.TestSupport/DtoFixtures/views/no-feature-board-view.json';
import { ApiRequestError } from './client';
import { getNoFeatureBoard, moveOnNoFeatureBoard } from './noFeatureBoard';
import type { TaskboardMoveRequest, TaskboardMoveResultDto } from './taskboardMoves';
import type { NoFeatureBoardViewDto } from './views';
import { conflictOf, type ConflictDto } from './workItems';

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

function stubFetch(body: unknown, status = 200) {
  const fetchStub = vi.fn().mockResolvedValue(new Response(JSON.stringify(body), { status }));
  vi.stubGlobal('fetch', fetchStub);
  return fetchStub;
}

function sent(fetchStub: ReturnType<typeof stubFetch>) {
  const [url, init] = fetchStub.mock.calls[0] as [string, RequestInit];
  return {
    url,
    method: init.method,
    body: init.body === undefined ? undefined : (JSON.parse(String(init.body)) as unknown),
  };
}

afterEach(() => {
  vi.unstubAllGlobals();
});

const request: TaskboardMoveRequest = {
  taskId: 't',
  expectedRevision: 1,
  stateId: 's',
  row: null,
  beforeItemId: null,
};

test('NoFeatureBoardViewDto_WhenSerialised_ShouldMatchTheFixture', async () => {
  const stub = stubFetch(typed<NoFeatureBoardViewDto>()(board));

  const view = await getNoFeatureBoard('p/1');

  expect(sent(stub)).toEqual({
    url: '/api/projects/p%2F1/no-feature-board',
    method: 'GET',
    body: undefined,
  });
  expect(view.summary.looseTasks).toBe(2);
  expect(view.rows.at(-1)?.parent).toBeNull();
});

test('MoveOnNoFeatureBoard_WhenSerialised_ShouldMatchTheFixture', async () => {
  const stub = stubFetch(typed<TaskboardMoveResultDto>()(moved));

  const result = await moveOnNoFeatureBoard('p/1', request);

  expect(sent(stub)).toEqual({
    url: '/api/projects/p%2F1/no-feature-board/moves',
    method: 'POST',
    body: request,
  });
  expect(result.parentId).toBeNull();
});

test('MoveOnNoFeatureBoard_WhenItConflicts_ShouldHaveTheConflictBody', async () => {
  // The fixture's code is widened by the JSON import; the rest is held to the type.
  stubFetch(typed<Omit<ConflictDto, 'code'> & { code: string }>()(conflict), 409);

  const error = await moveOnNoFeatureBoard('p', request).catch((e: unknown) => e);

  expect(error).toBeInstanceOf(ApiRequestError);
  expect(conflictOf(error)?.current.parent).toBeNull();
});
