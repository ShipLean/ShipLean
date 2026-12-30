import { useState } from 'react';
import type { PromptDto } from '@shiplean/core/api/prompts';
import { promptsTestIds as ids } from '../testIds';
import { useKeepMine, useSavePromptVersion } from '../usePrompts';
import { PatchView } from './update/PatchView';
import { errorText } from './update/errorText';
import { Chip } from '../../../components/Chip';
import { Code } from './update/Code';
import { ApplyChip, ChangedPart, FileUpdates } from '../files/FileChanges';
import { promptDiffHunks } from './diffParse';

const bannerClass =
  'rounded-control border border-edge border-l-[3px] border-l-caution bg-[color-mix(in_srgb,var(--color-caution)_9%,var(--color-panel))] px-3 py-2 text-[length:var(--text-sm)]';

const textConflict = 'Conflicts with your changes: Apply and edit to resolve them';

// The built-in's own change, with Applies cleanly and the apply actions.
export function UpdateTab(props: {
  projectId: string;
  prompt: PromptDto;
  canEdit: boolean;
  onApplyAndEdit: () => void;
}) {
  const { prompt, projectId } = props;
  const save = useSavePromptVersion(projectId, prompt.key);
  const keep = useKeepMine(projectId, prompt.key);
  const [applyError, setApplyError] = useState<string | null>(null);
  const [keepError, setKeepError] = useState<string | null>(null);
  const update = prompt.update;
  if (update === null) {
    return (
      <section
        data-testid={ids.panelUpdate}
        aria-label={`Built-in update of ${prompt.name}`}
        data-can-edit={props.canEdit}
      />
    );
  }
  const busy = save.isPending || keep.isPending;
  const apply = () => {
    setApplyError(null);
    save.mutate(
      {
        text: update.mergedText,
        note: `Applied the ${update.changedLabel} built-in change`,
        source: 'builtInUpdate',
        files: update.mergedFiles.map(({ name, text }) => ({ name, text })),
        basedOn: prompt.inUseRef,
        builtIn: prompt.builtInRef,
      },
      { onError: (e) => setApplyError(errorText(e, 'The change could not be applied.')) },
    );
  };
  const keepMine = () => {
    setKeepError(null);
    keep.mutate(undefined, {
      onError: (e) => setKeepError(errorText(e, 'Your version could not be kept.')),
    });
  };
  // With files, or a result that can't be saved, the update is shown part by part.
  const inParts = update.fileChanges.length > 0 || update.mergedProblem !== null;
  const applyButton =
    props.canEdit && update.appliesCleanly ? (
      <button
        type="button"
        data-testid={ids.updateApply}
        className="btn-signal touch:min-h-[var(--touch-target)]"
        disabled={busy}
        onClick={apply}
      >
        Apply to my version{prompt.custom ? ` (makes v${prompt.custom.number + 1})` : ''}
      </button>
    ) : null;
  const applyEditButton = props.canEdit ? (
    <button
      type="button"
      data-testid={ids.updateApplyEdit}
      className={
        update.appliesCleanly
          ? 'btn touch:min-h-[var(--touch-target)]'
          : 'btn-signal touch:min-h-[var(--touch-target)]'
      }
      disabled={busy}
      onClick={props.onApplyAndEdit}
    >
      Apply and edit
    </button>
  ) : null;
  const keepButton = props.canEdit ? (
    <button
      type="button"
      data-testid={ids.updateKeep}
      className="btn-plain"
      disabled={busy}
      onClick={keepMine}
    >
      Keep mine as it is
    </button>
  ) : null;
  const errors = (
    <>
      {applyError === null ? null : (
        <p role="alert" data-testid={ids.updateApplyError} className="m-0 text-alert">
          {applyError}
        </p>
      )}
      {keepError === null ? null : (
        <p role="alert" data-testid={ids.updateKeepError} className="m-0 text-alert">
          {keepError}
        </p>
      )}
    </>
  );
  if (inParts) {
    const clean = update.fileChanges.filter((f) => f.needsYou === null).length;
    const needs = update.fileChanges.length - clean + (update.textAppliesCleanly ? 0 : 1);
    const textLines = promptDiffHunks(update.patch).flatMap((h) => h.lines);
    return (
      <section
        data-testid={ids.panelUpdate}
        aria-label={`Built-in update of ${prompt.name}`}
        data-can-edit={props.canEdit}
        className="grid grid-cols-[minmax(0,1fr)]"
      >
        <div className="grid gap-2 border-b border-edge p-3">
          <div
            role="note"
            data-testid={ids.updateExplainer}
            className={`flex flex-wrap items-center gap-2 ${bannerClass}`}
          >
            <span className="flex-[1_1_220px]">
              <b className="font-semibold">The built-in changed on {update.changedLabel}.</b>
              {clean > 0
                ? ` ${clean} ${clean === 1 ? 'file applies' : 'files apply'} cleanly.`
                : ''}
              {needs > 0 ? ` ${needs} ${needs === 1 ? 'needs' : 'need'} you.` : ''}
              {update.mergedProblem === null ? null : (
                <span data-testid={ids.updateProblem} className="block text-alert">
                  {update.mergedProblem}
                </span>
              )}
            </span>
            {keepButton}
            {applyEditButton}
            {applyButton}
          </div>
          {errors}
        </div>
        <div>
          {update.patch === '' && update.textAppliesCleanly ? null : (
            <ChangedPart
              name="Prompt text"
              // A result that can't be saved doesn't apply, so a clean merge of the text isn't said to.
              chips={
                update.textAppliesCleanly && update.mergedProblem !== null ? null : (
                  <ApplyChip needsYou={!update.textAppliesCleanly} />
                )
              }
              added={textLines.filter((l) => l.kind === 'add').length}
              removed={textLines.filter((l) => l.kind === 'del').length}
            >
              {update.textAppliesCleanly ? null : (
                <p
                  data-testid={ids.updateNeedsMerge}
                  className="m-0 px-3 py-2 text-[length:var(--text-sm)]"
                >
                  {textConflict}
                </p>
              )}
              <PatchView patch={update.patch} testId={ids.updateDiff} />
            </ChangedPart>
          )}
          <FileUpdates changes={update.fileChanges} />
        </div>
      </section>
    );
  }
  return (
    <section
      data-testid={ids.panelUpdate}
      aria-label={`Built-in update of ${prompt.name}`}
      data-can-edit={props.canEdit}
      className="grid gap-3 p-3"
    >
      <div role="note" data-testid={ids.updateExplainer} className={bannerClass}>
        ShipLean shipped a new built-in <Code>{prompt.file}</Code> on {update.changedLabel} (
        <Code>{prompt.builtInHash.slice(0, 8)}</Code>). Below is only what changed in the built-in.{' '}
        {update.appliesCleanly
          ? 'It doesn\u2019t touch the lines you changed, so it applies cleanly to your version.'
          : 'It touches lines you changed, so apply it and edit to resolve them.'}
      </div>
      <div className="overflow-hidden rounded-control border border-edge bg-panel">
        <div
          data-testid={ids.updateDiffHeader}
          className="flex flex-wrap items-center gap-2 border-b border-edge bg-sunken px-3 py-1.5 text-[length:var(--text-sm)]"
        >
          <strong data-testid={ids.updateBaseNote}>What changed in the built-in</strong>
          <span className="text-ink-muted">
            {update.baseLabel} {'\u2192'} {update.changedLabel}
          </span>
          <span className="flex-1" />
          {update.appliesCleanly ? (
            <span data-testid={ids.updateAppliesCleanly} className="inline-flex">
              <Chip tone="ok">Applies cleanly</Chip>
            </span>
          ) : (
            <span data-testid={ids.updateNeedsMerge} className="text-caution">
              {textConflict}
            </span>
          )}
        </div>
        <PatchView patch={update.patch} testId={ids.updateDiff} />
      </div>
      {props.canEdit ? (
        <div className="flex flex-wrap items-center gap-2">
          {applyButton}
          {applyEditButton}
          {keepButton}
          <span className="text-[length:var(--text-xs)] text-ink-muted">
            Keep mine hides this until the built-in changes again.
          </span>
        </div>
      ) : null}
      {errors}
    </section>
  );
}
