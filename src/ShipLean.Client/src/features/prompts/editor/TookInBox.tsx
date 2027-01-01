import { useId, useState } from 'react';
import type { PromptWaitingDto } from '@shiplean/core/api/prompts';
import { promptDiffHunks } from '../detail/diffParse';
import { PatchView } from '../detail/update/PatchView';
import { ChangedPart, FileChanges } from '../files/FileChanges';
import { promptsTestIds as ids } from '../testIds';

// "I have taken in the ShipLean update" (SHIP-3213 D2), with the built-in's change to read beside the draft.
export function TookInBox(props: {
  waiting: PromptWaitingDto;
  ticked: boolean;
  onTick: (ticked: boolean) => void;
}) {
  const { waiting } = props;
  const [open, setOpen] = useState(false);
  const changeId = useId();
  const lines = promptDiffHunks(waiting.patch).flatMap((hunk) => hunk.lines);
  return (
    <div
      data-testid={ids.editorTookIn}
      className="mb-1 grid min-w-0 gap-1 rounded-control border border-edge border-l-[3px] border-l-caution bg-[color-mix(in_srgb,var(--color-caution)_9%,var(--color-panel))] px-3 py-2 text-[length:var(--text-sm)]"
    >
      <label className="flex items-center gap-2 font-semibold touch:min-h-[var(--touch-target)]">
        <input
          type="checkbox"
          data-testid={ids.editorTookInTick}
          checked={props.ticked}
          onChange={(event) => props.onTick(event.target.checked)}
        />
        I have taken in the ShipLean update
      </label>
      <p className="m-0 text-ink-muted">
        The built-in changed on {waiting.changedLabel}. Unticked, your save keeps this prompt in the
        count.{' '}
        <button
          type="button"
          data-testid={ids.editorTookInSee}
          aria-expanded={open}
          aria-controls={changeId}
          className="text-signal underline touch:min-h-[var(--touch-target)]"
          onClick={() => setOpen(!open)}
        >
          {open ? 'Hide what changed' : 'See what changed'}
        </button>
      </p>
      {open ? (
        // Its own scroll, so a long change never pushes Save off the screen.
        <div
          id={changeId}
          data-testid={ids.editorTookInChange}
          className="max-h-[30vh] min-w-0 overflow-y-auto rounded-control border border-edge bg-panel"
        >
          {waiting.patch === '' ? null : (
            <ChangedPart
              name="Prompt text"
              added={lines.filter((line) => line.kind === 'add').length}
              removed={lines.filter((line) => line.kind === 'del').length}
            >
              <PatchView patch={waiting.patch} testId={ids.editorTookInDiff} />
            </ChangedPart>
          )}
          <FileChanges changes={waiting.fileChanges} />
        </div>
      ) : null}
    </div>
  );
}
