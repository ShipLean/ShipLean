import { useState, type ReactNode } from 'react';
import type {
  PromptFileChangeDto,
  PromptFileNeedsYou,
  PromptFileUpdateDto,
} from '@shiplean/core/api/prompts';
import { Chip } from '../../../components/Chip';
import { PatchView } from '../detail/update/PatchView';
import { promptsTestIds as ids } from '../testIds';

const needsYouText: Record<PromptFileNeedsYou, string> = {
  bothChanged:
    'You and the built-in both changed this file. Apply and edit marks the lines to choose between.',
  youRemoved:
    'You removed this file and the built-in changed it. Apply and edit puts it back so you can choose.',
  builtInRemoved:
    'The built-in removed this file and you changed it. Apply and edit keeps yours so you can choose.',
};

export function ApplyChip({ needsYou }: { needsYou: boolean }) {
  return (
    <span data-testid={ids.fileNeedsYouChip} className="inline-flex">
      {needsYou ? (
        <Chip tone="warn">
          <i aria-hidden="true" className="size-1.5 rounded-full bg-caution" />
          Needs you
        </Chip>
      ) : (
        <Chip tone="ok">Applies cleanly</Chip>
      )}
    </span>
  );
}

// One part of a prompt that changed: a header with its name, chips and line counts, then what is passed in.
export function ChangedPart(props: {
  name: string;
  chips?: ReactNode;
  added?: number;
  removed?: number;
  toggle?: { open: boolean; onToggle: () => void };
  children?: ReactNode;
}) {
  const { added = 0, removed = 0, toggle } = props;
  const name = (
    <span
      data-testid={ids.fileChangeName}
      className="min-w-0 font-[family-name:var(--font-mono)] [overflow-wrap:anywhere]"
    >
      {props.name}
    </span>
  );
  return (
    <div data-testid={ids.fileChangeRow} className="border-b border-edge last:border-b-0">
      <div className="flex flex-wrap items-center gap-2 bg-sunken px-3 py-1.5 text-[length:var(--text-sm)]">
        {toggle ? (
          <button
            type="button"
            data-testid={ids.fileToggle}
            aria-expanded={toggle.open}
            className="inline-flex min-w-0 items-center gap-1 text-left touch:min-h-[var(--touch-target)]"
            onClick={toggle.onToggle}
          >
            <span aria-hidden="true">{toggle.open ? '\u25BE' : '\u25B8'}</span>
            {name}
          </button>
        ) : (
          name
        )}
        {props.chips}
        <span className="ml-auto text-ink-muted">
          {[added > 0 ? `+${added}` : '', removed > 0 ? `\u2212${removed}` : '']
            .filter(Boolean)
            .join(' ')}
        </span>
      </div>
      {props.children}
    </div>
  );
}

// `needsYou` is set for an update to apply, null for a file that applies cleanly. `builtIn` says the change is the
// built-in's own where nothing is applied, as in the editor.
function FileChange({
  file,
  needsYou,
  builtIn,
}: {
  file: PromptFileChangeDto;
  needsYou?: PromptFileNeedsYou | null;
  builtIn?: boolean;
}) {
  const [open, setOpen] = useState(false);
  const update = needsYou !== undefined;
  const isNew = (update || builtIn === true) && file.change === 'added';
  let body: ReactNode = <PatchView patch={file.patch} testId={ids.fileChangeDiff} />;
  if (file.change === 'removed') body = null;
  else if (file.change === 'changed' && file.patch === '') {
    body = (
      <p className="m-0 px-3 py-2 text-[length:var(--text-sm)]">
        Only the capitals in the name changed.
      </p>
    );
  }
  const chips = (
    <>
      {file.change === 'changed' ? null : (
        <span data-testid={ids.fileChangeKind} className="inline-flex">
          {file.change === 'removed' ? (
            <Chip tone="danger">Removed</Chip>
          ) : (
            <Chip tone={isNew ? 'muted' : 'purple'}>{isNew ? 'New file' : 'Added'}</Chip>
          )}
        </span>
      )}
      {update && (needsYou || !isNew) ? <ApplyChip needsYou={!!needsYou} /> : null}
    </>
  );
  if (needsYou) {
    return (
      <ChangedPart name={file.name} chips={chips}>
        <p className="m-0 px-3 py-2 text-[length:var(--text-sm)]">{needsYouText[needsYou]}</p>
      </ChangedPart>
    );
  }
  return (
    <ChangedPart
      name={file.name}
      chips={chips}
      added={file.added}
      removed={file.removed}
      toggle={isNew ? { open, onToggle: () => setOpen(!open) } : undefined}
    >
      {isNew && !open ? null : body}
    </ChangedPart>
  );
}

/** Your changes to each file. */
export function FileChanges({ changes }: { changes: PromptFileChangeDto[] }) {
  return changes.map((file) => <FileChange key={file.name} file={file} />);
}

/** The built-in's change to each file, with nothing said about applying it. */
export function BuiltInChanges({ changes }: { changes: PromptFileChangeDto[] }) {
  return changes.map((file) => <FileChange key={file.name} file={file} builtIn />);
}

/** The built-in's change to each file, saying which apply cleanly and which need you. */
export function FileUpdates({ changes }: { changes: PromptFileUpdateDto[] }) {
  return changes.map((file) => <FileChange key={file.name} file={file} needsYou={file.needsYou} />);
}
