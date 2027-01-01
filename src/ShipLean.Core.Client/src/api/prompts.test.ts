import { afterEach, expect, test, vi } from 'vitest';
import page from '../../../ShipLean.TestSupport/DtoFixtures/prompts/prompts-page.json';
import filledPage from '../../../ShipLean.TestSupport/DtoFixtures/prompts/prompts-page-files.json';
import history from '../../../ShipLean.TestSupport/DtoFixtures/prompts/prompt-history.json';
import assembled from '../../../ShipLean.TestSupport/DtoFixtures/prompts/prompt-assembled.json';
import saved from '../../../ShipLean.TestSupport/DtoFixtures/prompts/prompt-saved.json';
import mark from '../../../ShipLean.TestSupport/DtoFixtures/prompts/prompt-mark.json';
import {
  PROMPT_FILE_CHANGES,
  PROMPT_FILE_NEEDS_YOU,
  PROMPT_KEYS,
  PROMPT_LAYER_KINDS,
  PROMPT_STAGES,
  PROMPT_STATUSES,
  PROMPT_VERSION_SOURCES,
  getPromptAssembled,
  getPromptHistory,
  getPromptMark,
  getPrompts,
  keepPromptMine,
  savePromptVersion,
  usePromptBuiltIn,
  usePromptVersion,
  type PromptAssembledDto,
  type PromptHistoryDto,
  type PromptMarkDto,
  type PromptSavedDto,
  type PromptsPageDto,
} from './prompts';
import { ok, sent, stubFetch } from '../test-support/fetchStub';

afterEach(() => {
  vi.unstubAllGlobals();
});

// Typecheck fails if the fixture lacks a field, has one of the wrong type, or has one the type doesn't declare.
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

test('prompts_ShouldRoundTripEachFixture', () => {
  const typedPage = typed<PromptsPageDto>()(page);
  typed<PromptHistoryDto>()(history);
  const typedAssembled = typed<PromptAssembledDto>()(assembled);
  typed<PromptSavedDto>()(saved);
  typed<PromptMarkDto>()(mark);

  const prompts = typedPage.stages.flatMap((stage) => stage.prompts);
  expect(typedPage.stages.map((stage) => stage.id)).toEqual(
    PROMPT_STAGES.slice(0, typedPage.stages.length),
  );
  expect(prompts.map((prompt) => prompt.key)).toEqual(
    PROMPT_KEYS.filter((key) => prompts.some((p) => p.key === key)),
  );
  for (const prompt of prompts) expect(PROMPT_STATUSES).toContain(prompt.status);
  for (const version of history.versions) expect(PROMPT_VERSION_SOURCES).toContain(version.source);
  for (const layer of typedAssembled.layers) expect(PROMPT_LAYER_KINDS).toContain(layer.kind);
  expect(saved.key).toBe('brief');
});

// The file shapes and their enum values, which the empty lists of prompts-page.json leave out.
test('prompts_ShouldRoundTripTheFilledFileFixture', () => {
  const [prompt] = typed<PromptsPageDto>()(filledPage).stages.flatMap((stage) => stage.prompts);

  expect(prompt!.yourFileChanges.map((change) => change.change).sort()).toEqual([
    ...PROMPT_FILE_CHANGES,
  ]);
  expect(prompt!.update?.fileChanges.map((change) => change.needsYou)).toEqual([
    null,
    ...PROMPT_FILE_NEEDS_YOU,
  ]);
});

// D19: the server sends the day alone; each surface writes its own copy around it.
test('prompts_ShouldCarryDayOnlyBuiltInLabels', () => {
  const prompts = (page as PromptsPageDto).stages.flatMap((stage) => stage.prompts);
  const guide = prompts.find((prompt) => prompt.key === 'guide')!;

  expect(guide.custom?.baseLabel).toBe('10 Nov');
  expect(guide.update?.baseLabel).toBe('10 Nov');
  expect(guide.update?.changedLabel).toBe('20 Nov');
  expect(history.baseLabel).toBe('10 Nov');
});

test('prompts_ShouldListTheFilesLayerAfterTheAgentSections', () => {
  expect(PROMPT_LAYER_KINDS.indexOf('files')).toBe(PROMPT_LAYER_KINDS.indexOf('agentSections') + 1);
});

test('prompts_ShouldEncodeThePromptKeyInUrls', async () => {
  const calls = [
    [() => getPromptMark('p/1'), '/api/projects/p%2F1/prompts/mark', 'GET', mark],
    [
      () => getPromptHistory('p/1', 'planReviewer'),
      '/api/projects/p%2F1/prompts/planReviewer/history',
      'GET',
      history,
    ],
    [
      () => getPromptAssembled('p/1', 'brief', 'claude code'),
      '/api/projects/p%2F1/prompts/brief/assembled?agent=claude%20code',
      'GET',
      assembled,
    ],
    [
      () => usePromptBuiltIn('p/1', 'sprintDemo'),
      '/api/projects/p%2F1/prompts/sprintDemo/use-built-in',
      'POST',
      saved,
    ],
    [
      () => usePromptVersion('p/1', 'brief', 3),
      '/api/projects/p%2F1/prompts/brief/versions/3/use',
      'POST',
      saved,
    ],
    [
      () => keepPromptMine('p/1', 'brief'),
      '/api/projects/p%2F1/prompts/brief/update/keep',
      'POST',
      saved,
    ],
  ] as const;
  for (const [call, url, method, body] of calls) {
    const fetchStub = stubFetch(ok(body));
    await call();
    expect(sent(fetchStub)).toMatchObject({ url, method });
  }
  const fetchStub = stubFetch(ok(page));
  await getPrompts('p/1');
  expect(sent(fetchStub).url).toBe('/api/projects/p%2F1/prompts');
});

test('savePromptVersion_ShouldPostTheTextNoteAndSource', async () => {
  const fetchStub = stubFetch(ok(saved));
  await savePromptVersion('p/1', 'brief', { text: 'T', note: 'N', source: 'builtInUpdate' });
  expect(sent(fetchStub)).toEqual({
    url: '/api/projects/p%2F1/prompts/brief/versions',
    method: 'POST',
    body: { text: 'T', note: 'N', source: 'builtInUpdate' },
  });
});

test('savePromptVersion_WhenGivenFilesAndItsBase_ShouldPostThem', async () => {
  const fetchStub = stubFetch(ok(saved));
  const body = {
    text: 'T',
    note: 'N',
    source: 'editor',
    files: [{ name: 'stage.py', text: 'FPS = 30\n' }],
    basedOn: 'v3',
    builtIn: 'built-in@1a2b3c4d',
  } as const;
  await savePromptVersion('p/1', 'brief', { ...body, files: [...body.files] });
  expect(sent(fetchStub).body).toEqual(body);
});
