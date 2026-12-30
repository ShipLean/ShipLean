import type {
  PromptFile,
  PromptFileChange,
  PromptFileNeedsYou,
  PromptRulesDto,
} from '@shiplean/core/api/prompts';
import type { PromptDiffHunk } from '../detail/diffParse';
import { promptByteSize } from '../editor/byteSize';
import { changesFromBuiltIn, countChanges } from '../editor/changesDiff';

/** A file as the editor holds it. The id is the editor's own, so renaming keeps the text and the open row. */
export interface FileDraft extends PromptFile {
  id: number;
  /** Why a built-in update needs the person, until they have chosen. */
  needsYou: PromptFileNeedsYou | null;
}

const NAME = /^[A-Za-z0-9][A-Za-z0-9._-]*\.[A-Za-z0-9]+$/;
const CONFLICT = /^<<<<<<< yours/m;

export const hasConflictMarks = (text: string) => CONFLICT.test(text);

/** Why a name is refused, or null. `earlier` holds the names above it in the list. */
export function fileNameProblem(
  name: string,
  earlier: readonly string[],
  maxLength: number,
): string | null {
  if (name === '') return 'Give the file a name.';
  if (name.length > maxLength) return `A file name is at most ${maxLength} characters.`;
  if (!NAME.test(name)) return 'Use letters, numbers, . - and _, with an extension such as .md.';
  const same = earlier.find((other) => other.toLowerCase() === name.toLowerCase());
  return same === undefined ? null : `There is already a file called ${same}.`;
}

/** The problem of the whole list, shown under it. */
export function fileCountProblem(count: number, maxFiles: number): string | null {
  return count > maxFiles
    ? `A prompt has at most ${maxFiles} files. Remove ${count - maxFiles} to save.`
    : null;
}

/** Why these files can't be saved, as the footer says it, or null. */
export function filesBlocker(files: readonly FileDraft[], rules: PromptRulesDto): string | null {
  const names = files.map((file) => file.name);
  if (
    files.some((file, i) => fileNameProblem(file.name, names.slice(0, i), rules.maxFileNameLength))
  )
    return 'Fix the file name to save.';
  const choice = files.find((f) => f.needsYou === 'youRemoved' || f.needsYou === 'builtInRemoved');
  if (choice) return `Choose Keep or Remove for ${choice.name} to save.`;
  const conflicted = files.find((f) => hasConflictMarks(f.text));
  if (conflicted) return `Fix the conflict marks in ${conflicted.name} to save.`;
  const blank = files.find((f) => f.text.trim() === '');
  if (blank) return `Write the content of ${blank.name} to save.`;
  const large = files.find((f) => promptByteSize(f.text) > rules.maxFileBytes);
  if (large) return `${large.name} is too large to save.`;
  return fileCountProblem(files.length, rules.maxFiles);
}

export interface FileDiff {
  name: string;
  change: PromptFileChange;
  patch: string;
  adds: number;
  dels: number;
}

const marks = { add: '+', del: '-', context: ' ' } as const;

// The header-less patch PatchView reads, written from the hunks.
function patchOf(hunks: PromptDiffHunk[]): string {
  return hunks
    .map((hunk) => {
      const range = (side: 'oldLine' | 'newLine') => {
        const numbers = hunk.lines.flatMap((line) => line[side] ?? []);
        return `${numbers[0] ?? 0},${numbers.length}`;
      };
      const body = hunk.lines.map((line) => `${marks[line.kind]}${line.text}\n`);
      return `@@ -${range('oldLine')} +${range('newLine')} @@\n${body.join('')}`;
    })
    .join('');
}

/** The files that differ from the built-in's. Names match ignoring case. */
export function fileDiffs(base: readonly PromptFile[], files: readonly PromptFile[]): FileDiff[] {
  const key = (file: PromptFile) => file.name.toLowerCase();
  const before = new Map(base.map((file) => [key(file), file]));
  const kept = new Set(files.map(key));
  const diff = (name: string, change: PromptFileChange, from: string, to: string): FileDiff => {
    const hunks = changesFromBuiltIn(from, to);
    return { name, change, patch: patchOf(hunks), ...countChanges(hunks) };
  };
  return [
    ...files.flatMap((file) => {
      const old = before.get(key(file));
      if (old === undefined) return [diff(file.name, 'added', '', file.text)];
      return old.text === file.text && old.name === file.name
        ? []
        : [diff(file.name, 'changed', old.text, file.text)];
    }),
    ...base.flatMap((file) =>
      kept.has(key(file)) ? [] : [diff(file.name, 'removed', file.text, '')],
    ),
  ];
}
