import type { PromptDto, PromptsPageDto } from '@shiplean/core/api/prompts';

export const withPrompt = (
  base: PromptsPageDto,
  key: string,
  change: (p: PromptDto) => PromptDto,
): PromptsPageDto => ({
  ...base,
  stages: base.stages.map((s) => ({
    ...s,
    prompts: s.prompts.map((p) => (p.key === key ? change(p) : p)),
  })),
});
export const guideOf = (p: PromptsPageDto) =>
  p.stages.flatMap((s) => s.prompts).find((x) => x.key === 'guide')!;
export const BUILT_IN_REF = 'built-in@1a2b3c4d';
/** guide as pinned (custom v1 in use, waiting), with the built-in named. */
export const waitingNamed = (base: PromptsPageDto) =>
  withPrompt(base, 'guide', (p) => ({ ...p, builtInRef: BUILT_IN_REF, inUseRef: 'v1' }));
/** issueProposal on the built-in, with its paused custom v1 behind it. */
export const pausedAndWaiting = (base: PromptsPageDto) =>
  withPrompt(base, 'issueProposal', (p) => ({
    ...p,
    builtInRef: BUILT_IN_REF,
    inUseRef: BUILT_IN_REF,
    custom: {
      ...p.custom!,
      waiting: { changedLabel: '20 Nov', patch: '@@ -1 +1 @@\n-old\n+new\n', fileChanges: [] },
    },
  }));
/** guide waiting on a change to the built-in's files alone. */
export const filesOnlyWaiting = (base: PromptsPageDto) =>
  withPrompt(base, 'guide', (p) => ({
    ...p,
    custom: {
      ...p.custom!,
      waiting: {
        changedLabel: '20 Nov',
        patch: '',
        fileChanges: [
          {
            name: 'results.md',
            change: 'changed',
            patch: '@@ -1 +1 @@\n-old results\n+new results\n',
            added: 1,
            removed: 1,
          },
        ],
      },
    },
  }));
/** guide waiting on a file the built-in has since added. */
export const newFileWaiting = (base: PromptsPageDto) =>
  withPrompt(filesOnlyWaiting(base), 'guide', (p) => ({
    ...p,
    custom: {
      ...p.custom!,
      waiting: {
        ...p.custom!.waiting!,
        fileChanges: [
          {
            name: 'results.md',
            change: 'added',
            patch: '@@ -0,0 +1 @@\n+new results\n',
            added: 1,
            removed: 0,
          },
        ],
      },
    },
  }));
export const conflicting = (base: PromptsPageDto) =>
  withPrompt(base, 'guide', (p) => ({
    ...p,
    update: { ...p.update!, appliesCleanly: false, mergedText: '<<<<<<< mine\n' },
  }));
