import type {
  PromptAssembledDto,
  PromptDto,
  PromptFileChange,
  PromptFileChangeDto,
  PromptFileDto,
  PromptFileNeedsYou,
  PromptFileUpdateDto,
  PromptHistoryDto,
  PromptsPageDto,
} from '@shiplean/core/api/prompts';
import { adminPage } from './promptsData';
import { withPrompt } from './promptVariants';

// Sample data for prompts with files, with the names, sizes and labels of the design. The sprint demo is the prompt that has them.

// A file whose text is exactly `bytes` long, so a size read from the text agrees with its label.
function file(name: string, bytes: number, sizeLabel: string, head: string): PromptFileDto {
  const line = name.endsWith('.py') ? '# more\n' : 'More.\n';
  const text = head + line.repeat(Math.ceil((bytes - head.length) / line.length));
  return { name, text: text.slice(0, bytes), bytes, sizeLabel };
}

const lines = (mark: '+' | '-', count: number) =>
  Array.from({ length: count }, (_, i) => `${mark}Line ${i + 1}\n`).join('');

// One hunk with exactly `added` new and `removed` old lines.
function patch(added: number, removed: number): string {
  const range = (count: number) => (count === 0 ? '0,0' : `1,${count}`);
  return `@@ -${range(removed)} +${range(added)} @@\n${lines('-', removed)}${lines('+', added)}`;
}

function change(
  name: string,
  kind: PromptFileChange,
  added: number,
  removed: number,
): PromptFileChangeDto {
  return { name, change: kind, patch: patch(added, removed), added, removed };
}

function updated(
  name: string,
  kind: PromptFileChange,
  added: number,
  removed: number,
  needsYou: PromptFileNeedsYou | null = null,
): PromptFileUpdateDto {
  return { ...change(name, kind, added, removed), needsYou };
}

const recordingClips =
  '## Recording a clip\n\n- **Wait until the app answers before you act.** Never act on a blank page.\n';

/** The five files of the built-in. */
export const builtInFiles: PromptFileDto[] = [
  file('recording-clips.md', 2970, '2.9 KB', recordingClips),
  file('phone-frames.md', 1638, '1.6 KB', '## Phone frames\n\n'),
  file('slides-and-branding.md', 3174, '3.1 KB', '## Slides and branding\n\n'),
  file('code-and-diagrams.md', 1024, '1 KB', '## Code and diagrams\n\n'),
  file('audio-and-assembly.md', 3686, '3.6 KB', '## Audio and assembly\n\n'),
];

const audio = file('audio-and-assembly.md', 3994, '3.9 KB', '## Audio and assembly\n\n');
const scenes = file('scenes.md', 6963, '6.8 KB', '## Scenes\n\n');

/** The four files of custom v3. */
export const customFiles: PromptFileDto[] = [
  file('recording-clips.md', 4198, '4.1 KB', recordingClips),
  scenes,
  file(
    'stage.py',
    12_595,
    '12.3 KB',
    'import base64, subprocess, time\nfrom pathlib import Path\n\nFPS = 30\n',
  ),
  audio,
];

/** The files of the older built-in custom v3 started from. */
export const baseFiles: PromptFileDto[] = [
  file('recording-clips.md', 2970, '2.9 KB', recordingClips),
  scenes,
  file('code-and-diagrams.md', 1024, '1 KB', '## Code and diagrams\n\n'),
  audio,
];

// With the text's +12 −9: 214 added and 61 removed in 4 files.
export const textChange = { patch: patch(12, 9), added: 12, removed: 9 };

export const yourFileChanges: PromptFileChangeDto[] = [
  change('stage.py', 'added', 198, 0),
  change('recording-clips.md', 'changed', 4, 28),
  change('code-and-diagrams.md', 'removed', 0, 24),
];

const sprintDemo = adminPage.stages
  .flatMap((stage) => stage.prompts)
  .find((prompt) => prompt.key === 'sprintDemo')!;

const builtInRef = `built-in@${sprintDemo.builtInHash.slice(0, 8)}`;

export const builtInWithFiles: PromptDto = {
  ...sprintDemo,
  builtInFiles,
  inUseRef: builtInRef,
  builtInRef,
};

export const customWithFiles: PromptDto = {
  ...builtInWithFiles,
  status: 'custom',
  custom: {
    number: 3,
    text: `${sprintDemo.builtInText}Before you record, read \`recording-clips.md\`.\n`,
    inUse: true,
    by: 'Joel Dickson',
    atLabel: '29 Dec',
    note: 'Split into files',
    baseLabel: '29 Dec',
    baseText: sprintDemo.builtInText,
    files: customFiles,
    baseFiles,
    waiting: null,
  },
  yourChangesPatch: textChange.patch,
  yourFileChanges,
  inUseRef: 'v3',
};

// The update's own versions of the files, so base, yours, the new built-in and the merged list follow the merge rule.
const [builtInRecording, phoneFrames, slides, diagrams, builtInAudio] = builtInFiles;
const [yourRecording, , stage] = customFiles;
const results = file('results.md', 1229, '1.2 KB', '## Results\n\n');
const oldPhoneFrames = file('phone-frames.md', 1434, '1.4 KB', '## Phone frames\n\n');
const oldSlides = file('slides-and-branding.md', 2867, '2.8 KB', '## Slides and branding\n\n');

const updateBase = [builtInRecording, oldPhoneFrames, oldSlides, diagrams, audio];
const updateYours = [yourRecording, stage, oldSlides, diagrams, audio];
const updateBuiltIn = [builtInRecording, phoneFrames, slides, diagrams, builtInAudio, results];
const updateMerged = [yourRecording, stage, slides, diagrams, builtInAudio, phoneFrames, results];

/** The text and three files apply cleanly; phone-frames.md was removed by the project and needs you. */
export const updateWithFiles: PromptDto = {
  ...customWithFiles,
  status: 'builtInUpdated',
  builtInFiles: updateBuiltIn,
  custom: {
    ...customWithFiles.custom!,
    files: updateYours,
    baseFiles: updateBase,
    waiting: {
      changedLabel: '14 Jan',
      patch: patch(3, 1),
      fileChanges: [
        change('results.md', 'added', 38, 0),
        change('slides-and-branding.md', 'changed', 6, 2),
        change('audio-and-assembly.md', 'changed', 2, 2),
        change('phone-frames.md', 'changed', 5, 1),
      ],
    },
  },
  // Still 214 added and 61 removed in 4 files: here the removed file is phone-frames.md.
  yourFileChanges: [
    change('stage.py', 'added', 198, 0),
    change('recording-clips.md', 'changed', 4, 28),
    change('phone-frames.md', 'removed', 0, 24),
  ],
  update: {
    changedLabel: '14 Jan',
    baseLabel: '29 Dec',
    patch: patch(3, 1),
    appliesCleanly: false,
    mergedText: customWithFiles.custom!.text,
    fileChanges: [
      updated('results.md', 'added', 38, 0),
      updated('slides-and-branding.md', 'changed', 6, 2),
      updated('audio-and-assembly.md', 'changed', 2, 2),
      updated('phone-frames.md', 'changed', 5, 1, 'youRemoved'),
    ],
    mergedFiles: updateMerged,
    textAppliesCleanly: true,
    mergedProblem: null,
  },
};

// Files all three sides hold unchanged, so only the merged count moves: 19 yours, 20 built-in, 21 merged.
const sharedFiles = Array.from({ length: 14 }, (_, i) =>
  file(`notes-${i + 1}.md`, 1024, '1 KB', '## Notes\n\n'),
);

/** The same update on a longer list: the merged result has too many files to save. */
export const updateWithMergedProblem: PromptDto = {
  ...updateWithFiles,
  builtInFiles: [...updateBuiltIn, ...sharedFiles],
  custom: {
    ...updateWithFiles.custom!,
    files: [...updateYours, ...sharedFiles],
    baseFiles: [...updateBase, ...sharedFiles],
  },
  update: {
    ...updateWithFiles.update!,
    mergedFiles: [
      ...updateYours.map((f) => updateMerged.find((m) => m.name === f.name)!),
      ...sharedFiles,
      phoneFrames,
      results,
    ],
    mergedProblem: 'A prompt has at most 20 files. Applying this would make 21.',
  },
};

export const builtInFilesPage: PromptsPageDto = withPrompt(
  adminPage,
  'sprintDemo',
  () => builtInWithFiles,
);
// For page pictures: a short open file, so the other files' rows show under it.
const shortClips = `${recordingClips}- Use \`data-testid\` locators.\n`;
export const builtInFilesShortPage: PromptsPageDto = withPrompt(adminPage, 'sprintDemo', () => ({
  ...builtInWithFiles,
  builtInFiles: builtInFiles.map((f) =>
    f.name === 'recording-clips.md' ? { ...f, text: shortClips } : f,
  ),
}));
export const customFilesPage: PromptsPageDto = withPrompt(
  adminPage,
  'sprintDemo',
  () => customWithFiles,
);
export const updateFilesPage: PromptsPageDto = withPrompt(
  adminPage,
  'sprintDemo',
  () => updateWithFiles,
);

export const filesHistory: PromptHistoryDto = {
  key: 'sprintDemo',
  versions: [
    {
      number: 4,
      note: 'Split into files',
      by: 'Joel Dickson',
      atLabel: '2 Jan',
      inUse: true,
      source: 'editor',
      text: customWithFiles.custom!.text,
      agent: null,
      files: customFiles,
      filesLabel: 'stage.py added, scenes.md added, 2 more',
    },
    {
      number: 3,
      note: 'Brings in the built-in changes from #263 and #264',
      by: 'Joel Dickson',
      atLabel: '29 Dec',
      inUse: false,
      source: 'builtInUpdate',
      text: sprintDemo.builtInText,
      agent: null,
      files: [],
      filesLabel: 'no files',
    },
  ],
  baseLabel: '29 Dec',
};

const filesBlock = [
  '## Files',
  '',
  "Open a file at the step that needs it, with the `prompt_file` tool of the ShipLean MCP server: project `SHIP`, prompt `sprintDemo`, version `v3` and the file's name.",
  '',
  ...customFiles.map((f) => `- \`${f.name}\` (${f.sizeLabel})`),
  '',
  "If the tool is missing or fails, stop and say so. Don't go on without the file.",
].join('\n');

export const filesAssembled: PromptAssembledDto = {
  key: 'sprintDemo',
  agent: 'claude-code',
  layers: [
    {
      kind: 'serverInstructions',
      title: 'Server instructions',
      text: 'ShipLean is where work lives from the first idea through delivery.',
      planned: false,
      note: 'Sent when the agent connects. Same for every project.',
    },
    {
      kind: 'prompt',
      title: 'Sprint demo video — custom v3',
      text: customWithFiles.custom!.text,
      planned: false,
      note: 'create_sprint_demo. ShipLean fills in 17 placeholders.',
    },
    {
      kind: 'files',
      title: 'Files, 4',
      text: filesBlock,
      planned: false,
      note: 'Only this list goes with the prompt. The agent opens each file by its name.',
    },
  ],
  text: `${customWithFiles.custom!.text}\n${filesBlock}\n`,
};
