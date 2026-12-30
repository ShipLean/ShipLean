import { Fragment } from 'react';
import type { PromptFileChange } from '@shiplean/core/api/prompts';
import type { FileDiff } from '../files/fileNameProblem';
import type { PromptDiffHunk } from '../detail/diffParse';
import { PatchView } from '../detail/update/PatchView';
import { promptsTestIds as ids } from '../testIds';
import { countChanges } from './changesDiff';

const marks = { add: '+', del: '−', context: ' ' } as const;
const tones = {
  add: 'bg-signal-soft',
  del: 'bg-alert/10 text-alert',
  context: 'text-ink-muted',
} as const;

const kinds: Record<PromptFileChange, string> = {
  added: 'Added',
  changed: 'Changed',
  removed: 'Removed',
};

function TextDiff({ hunks }: { hunks: PromptDiffHunk[] }) {
  return (
    <div className="overflow-x-auto font-[family-name:var(--font-mono)] text-[length:var(--text-sm)]">
      {hunks.map((hunk, h) => (
        <Fragment key={h}>
          {hunk.skippedBefore > 0 ? (
            <div data-testid={ids.diffGap} className="bg-sunken px-3 py-0.5 text-ink-muted">
              {hunk.skippedBefore} unchanged {hunk.skippedBefore === 1 ? 'line' : 'lines'}
            </div>
          ) : null}
          {hunk.lines.map((line, i) => (
            <div
              key={i}
              data-testid={ids.diffLine}
              data-kind={line.kind}
              className={`flex gap-2 whitespace-pre px-3 ${tones[line.kind]}`}
            >
              <span aria-hidden>{marks[line.kind]}</span>
              <span>{line.text}</span>
            </div>
          ))}
        </Fragment>
      ))}
    </div>
  );
}

const HEADING = 'flex flex-wrap items-center gap-2 border-y border-edge bg-sunken px-3 py-1';

// The editor's "Changes from built-in" tab: the unified diff of the text and files being edited against the built-in they started from.
export function ChangesPanel({ hunks, files }: { hunks: PromptDiffHunk[]; files: FileDiff[] }) {
  if (hunks.length === 0 && files.length === 0) {
    return (
      <p data-testid={ids.editorChanges} className="m-0 p-3 text-ink-muted">
        The text is the same as the built-in.
      </p>
    );
  }
  const counts = countChanges(hunks);
  return (
    <div data-testid={ids.editorChanges} className="min-w-0">
      {files.length > 0 && hunks.length > 0 ? (
        <div className={HEADING}>
          <b>Prompt text</b>
          <span>
            +{counts.adds} −{counts.dels}
          </span>
        </div>
      ) : null}
      {hunks.length > 0 ? <TextDiff hunks={hunks} /> : null}
      {files.map((file) => (
        <div key={file.name} data-testid={ids.fileChangeRow}>
          <div className={HEADING}>
            <b data-testid={ids.fileChangeName} className="font-mono [overflow-wrap:anywhere]">
              {file.name}
            </b>
            <span data-testid={ids.fileChangeKind} className="text-ink-muted">
              {kinds[file.change]}
            </span>
            <span>
              +{file.adds} −{file.dels}
            </span>
          </div>
          <PatchView patch={file.patch} testId={ids.fileChangeDiff} />
        </div>
      ))}
    </div>
  );
}
