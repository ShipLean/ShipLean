import { afterEach, describe, expect, test, vi } from 'vitest';
import form from '../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-form.json';
import list from '../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-list.json';
import mark from '../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-mark.json';
import put from '../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-put.json';
import run from '../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-run.json';
import runs from '../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-runs.json';
import preview from '../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual-schedule-preview.json';
import ritual from '../../../ShipLean.TestSupport/DtoFixtures/rituals/ritual.json';
import { apiErrorCodes, ApiRequestError, type ApiError } from './client';
import { noContent, ok, sent, stubFetch } from '../test-support/fetchStub';
import {
  createRitual,
  getRitual,
  getRitualForm,
  getRitualMark,
  getRitualRun,
  listRitualRuns,
  listRituals,
  markRitualRunSeen,
  previewRitualSchedule,
  replyToRitualRun,
  runRitualNow,
  setRitualEnabled,
  stopRitualRun,
  updateRitual,
  type RitualDto,
  type RitualFormDto,
  type RitualListDto,
  type RitualMarkDto,
  type RitualPut,
  type RitualRunDetailDto,
  type RitualRunsDto,
  type RitualSchedulePreviewDto,
} from './rituals';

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

test('rituals_ShouldTypeEveryFixture', () => {
  const rituals = typed<RitualListDto>()(list);
  const one = typed<RitualDto>()(ritual);
  const marked = typed<RitualMarkDto>()(mark);
  const edit = typed<RitualFormDto>()(form);
  const body = typed<RitualPut>()(put);
  const previewed = typed<RitualSchedulePreviewDto>()(preview);
  const page = typed<RitualRunsDto>()(runs);
  const detail = typed<RitualRunDetailDto>()(run);

  expect(rituals.rituals.map((r) => r.enabled)).toEqual([true, true, false]);
  expect(one.runsAs.isMember).toBe(true);
  expect(one.runsAs.initials).toBe('PS');
  expect(one.runsAs.avatarColour).toBe('#2f7fd8');
  expect(one.runsAs.photoUrl).toBeNull();
  expect(marked.count).toBe(2);
  expect(edit.ritual?.schedule.kind).toBe('daysOfWeek');
  expect(body.schedule.days).toEqual([1, 2, 3, 4, 5]);
  expect(previewed.nextRuns).toHaveLength(5);
  expect(page.runs.map((r) => r.state)).toEqual(['completed', 'completed', 'skipped', 'failed']);
  expect(detail.run.state).toBe('needsInput');
  expect(detail.session?.state).toBe('inputRequired');
});

describe('rituals client', () => {
  afterEach(() => vi.unstubAllGlobals());
  const json = (body: unknown) => stubFetch(ok(body));
  const base = '/api/projects/proj/rituals';

  test('listRituals_ShouldGetTheList', async () => {
    const fetchStub = json(list);

    await listRituals('proj');

    expect(sent(fetchStub)).toMatchObject({ url: base, method: 'GET' });
  });

  test('getRitualMark_ShouldGetTheMark', async () => {
    const fetchStub = json(mark);

    await getRitualMark('proj');

    expect(sent(fetchStub)).toMatchObject({ url: `${base}/mark`, method: 'GET' });
  });

  test('getRitualForm_WithoutAnId_ShouldSendNoQuery', async () => {
    const fetchStub = json(form);

    await getRitualForm('proj');

    expect(sent(fetchStub).url).toBe(`${base}/form`);
  });

  test('getRitualForm_WithAnId_ShouldSendIt', async () => {
    const fetchStub = json(form);

    await getRitualForm('proj', 'r 1');

    expect(sent(fetchStub).url).toBe(`${base}/form?ritualId=r%201`);
  });

  test('previewRitualSchedule_ShouldPostTheScheduleInAnObject', async () => {
    const fetchStub = json(preview);

    await previewRitualSchedule('proj', put.schedule as RitualPut['schedule']);

    expect(sent(fetchStub)).toEqual({
      url: `${base}/schedule-preview`,
      method: 'POST',
      body: { schedule: put.schedule },
    });
  });

  test('createRitual_ShouldPostTheBody', async () => {
    const fetchStub = json({ id: 'r1' });

    const created = await createRitual('proj', put as RitualPut);

    expect(created).toEqual({ id: 'r1' });
    expect(sent(fetchStub)).toEqual({ url: base, method: 'POST', body: put });
  });

  test('getRitual_ShouldGetIt', async () => {
    const fetchStub = json(ritual);

    await getRitual('proj', 'r1');

    expect(sent(fetchStub)).toMatchObject({ url: `${base}/r1`, method: 'GET' });
  });

  test('updateRitual_ShouldPutTheBody', async () => {
    const fetchStub = stubFetch(noContent());

    await updateRitual('proj', 'r1', put as RitualPut);

    expect(sent(fetchStub)).toEqual({ url: `${base}/r1`, method: 'PUT', body: put });
  });

  test('setRitualEnabled_ShouldPutTheSwitch', async () => {
    const fetchStub = stubFetch(noContent());

    await setRitualEnabled('proj', 'r1', false);

    expect(sent(fetchStub)).toEqual({
      url: `${base}/r1/enabled`,
      method: 'PUT',
      body: { enabled: false },
    });
  });

  test('runRitualNow_ShouldPostAndReturnTheRunId', async () => {
    const fetchStub = json({ runId: 'run1' });

    const started = await runRitualNow('proj', 'r1');

    expect(started).toEqual({ runId: 'run1' });
    expect(sent(fetchStub)).toMatchObject({ url: `${base}/r1/run-now`, method: 'POST' });
  });

  test('listRitualRuns_WithoutACursor_ShouldSendNoQuery', async () => {
    const fetchStub = json(runs);

    await listRitualRuns('proj', 'r1');

    expect(sent(fetchStub).url).toBe(`${base}/r1/runs`);
  });

  test('listRitualRuns_WithACursor_ShouldSendBefore', async () => {
    const fetchStub = json(runs);

    await listRitualRuns('proj', 'r1', 'run9');

    expect(sent(fetchStub).url).toBe(`${base}/r1/runs?before=run9`);
  });

  test('getRitualRun_ShouldGetIt', async () => {
    const fetchStub = json(run);

    await getRitualRun('proj', 'r1', 'run1');

    expect(sent(fetchStub)).toMatchObject({ url: `${base}/r1/runs/run1`, method: 'GET' });
  });

  test('markRitualRunSeen_ShouldPostSeen', async () => {
    const fetchStub = stubFetch(noContent());

    await markRitualRunSeen('proj', 'r1', 'run1');

    expect(sent(fetchStub)).toMatchObject({ url: `${base}/r1/runs/run1/seen`, method: 'POST' });
  });

  test('replyToRitualRun_ShouldPostTheText', async () => {
    const fetchStub = stubFetch(noContent());

    await replyToRitualRun('proj', 'r1', 'run1', 'Compare with 3.1');

    expect(sent(fetchStub)).toEqual({
      url: `${base}/r1/runs/run1/reply`,
      method: 'POST',
      body: { text: 'Compare with 3.1' },
    });
  });

  test('stopRitualRun_ShouldPostStop', async () => {
    const fetchStub = stubFetch(noContent());

    await stopRitualRun('proj', 'r1', 'run1');

    expect(sent(fetchStub)).toMatchObject({ url: `${base}/r1/runs/run1/stop`, method: 'POST' });
  });

  test('listRituals_WhenRitualsIsOff_ShouldThrowTheRitualsDisabledError', async () => {
    const body = typed<ApiError>()({
      error: 'Rituals is turned off for this project.',
      code: 'rituals_disabled',
    });
    stubFetch(new Response(JSON.stringify(body), { status: 403 }));

    const error = await listRituals('proj').catch((caught: unknown) => caught);

    expect(apiErrorCodes).toContain(body.code);
    expect(error).toBeInstanceOf(ApiRequestError);
    expect(error).toMatchObject({ status: 403, code: 'rituals_disabled' });
  });
});
