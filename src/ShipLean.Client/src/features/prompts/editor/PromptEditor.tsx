import { useEffect, useMemo, useRef, useState, type SetStateAction } from 'react';
import { isApiError } from '@shiplean/core/api/client';
import type { PromptDto, PromptFile, PromptRulesDto } from '@shiplean/core/api/prompts';
import { Dialog } from '../../../components/Dialog';
import { Markdown } from '../../../components/Markdown';
import { useItemMarkdown } from '../../feature/featureApi';
import { useUnsavedGuard } from '../../workItem/form/useUnsavedGuard';
import { fileDiffs, filesBlocker, newDraftId, type FileDraft } from '../files/fileNameProblem';
import { FilesEditor } from '../files/FilesEditor';
import type { EditorState } from '../PromptsPage';
import { promptsTestIds as ids } from '../testIds';
import { TabBand } from '../detail/TabBand';
import { useSavePromptVersion } from '../usePrompts';
import { promptByteSize } from './byteSize';
import { changesFromBuiltIn, countChanges } from './changesDiff';
import { ChangesPanel } from './ChangesPanel';
import { EditorChecks } from './EditorChecks';
import { checkPrompt } from './promptChecks';
import { SideHeading } from './SideHeading';
import { SizeMeter } from './SizeMeter';
import { TookInBox } from './TookInBox';

type EditorTab = 'edit' | 'preview' | 'changes';

const sameFiles = (a: readonly PromptFile[], b: readonly PromptFile[]) =>
  a.length === b.length && a.every((f, i) => f.name === b[i]!.name && f.text === b[i]!.text);

function draftsOf(state: EditorState): FileDraft[] {
  return state.initialFiles.map(({ name, text }) => ({
    id: newDraftId(),
    name,
    text,
    needsYou:
      state.updates.find((u) => u.name.toLowerCase() === name.toLowerCase())?.needsYou ?? null,
  }));
}

// What the server refused: its message, and the field it names (`text`, `note`, `files` or `files[2]`).
function refusal(error: unknown): { field: string | undefined; message: string } {
  const body = (error as { body?: unknown } | null)?.body;
  const field = isApiError(body) ? body.field : undefined;
  return {
    field,
    message: error instanceof Error ? error.message : 'The prompt could not be saved.',
  };
}

const fileIndex = (field: string | undefined) => {
  const match = /^files\[(\d+)\]$/.exec(field ?? '');
  return match === null ? null : Number(match[1]);
};

// The plain text editor with its side panel and pinned footer: Save as custom vN, Cancel, the leave guard (SHIP-744 D6, D10, D12).
export function PromptEditor(props: {
  projectId: string;
  prompt: PromptDto;
  /** The save rules the page serves (SHIP-2444): the editor keeps no copies of the server's limits. */
  rules: PromptRulesDto;
  /** What the editor opened with. */
  state: EditorState;
  onClose: () => void;
  /** Tells the page whether there are unsaved edits, so it can ask before showing another prompt. */
  onDirtyChange?: (dirty: boolean) => void;
}) {
  const { projectId, prompt, rules, state, onClose, onDirtyChange } = props;
  const { initialText, initialFiles, source, waiting, fromVersion } = state;
  const [text, setText] = useState(initialText);
  const [files, showFiles] = useState(() => draftsOf(state));
  // The newest drafts, ahead of the render: Ctrl/⌘+S right after a key must send that key.
  const newest = useRef(files);
  const setFiles = (change: SetStateAction<FileDraft[]>) => {
    newest.current = typeof change === 'function' ? change(newest.current) : change;
    showFiles(newest.current);
  };
  const [saveTried, setSaveTried] = useState(false);
  const [openId, setOpenId] = useState<number | null>(null);
  // The ids in the order the last save sent them, to find the file a refusal names.
  const [sentIds, setSentIds] = useState<number[]>([]);
  const [note, setNote] = useState('');
  const [tookIn, setTookIn] = useState(false);
  const [tab, setTab] = useState<EditorTab>('edit');
  const [leaving, setLeaving] = useState(false);
  const save = useSavePromptVersion(projectId, prompt.key);

  const dirty = text !== initialText || note !== '' || !sameFiles(files, initialFiles);
  useUnsavedGuard(dirty);
  useEffect(() => {
    onDirtyChange?.(dirty);
    return () => onDirtyChange?.(false);
  }, [dirty, onDirtyChange]);

  // What agents get now: P7 refuses only a save equal to it.
  const inUseText = prompt.custom?.inUse === true ? prompt.custom.text : prompt.builtInText;
  const inUseFiles = prompt.custom?.inUse === true ? prompt.custom.files : prompt.builtInFiles;
  const blocker = filesBlocker(files, rules);
  const bytes = promptByteSize(text);
  const checks = checkPrompt(text, prompt);
  const nextNumber = (prompt.custom?.number ?? 0) + 1;
  const textAllows =
    !save.isPending &&
    note.length <= rules.maxNoteLength &&
    (!rules.noteRequired || note.trim() !== '') &&
    bytes <= rules.maxTextBytes &&
    checks.canSave;
  const differs = (drafts: readonly FileDraft[]) =>
    text !== inUseText || !sameFiles(drafts, inUseFiles);
  // The tick is itself a change, but only to the version in use: with the built-in in use, the ordinary rule holds.
  const worthSaving = (drafts: readonly FileDraft[]) =>
    differs(drafts) || (tookIn && fromVersion === null);
  const savable = (drafts: readonly FileDraft[]) =>
    textAllows && worthSaving(drafts) && filesBlocker(drafts, rules) === null;
  const canSave = textAllows && worthSaving(files) && blocker === null;
  // An update can end as what is in use, after Keep or Remove. Save is then off, and this says why.
  const nothingToSave =
    source === 'builtInUpdate' &&
    blocker === null &&
    (initialFiles.length > 0 || inUseFiles.length > 0) &&
    !differs(files)
      ? 'Nothing differs from your version. Choose “Keep mine as it is” on the Built-in update tab.'
      : null;

  // The built-in this text starts from: the new one after a built-in update, else the one the custom version was cut from.
  const baseText =
    source === 'builtInUpdate' || prompt.custom === null
      ? prompt.builtInText
      : prompt.custom.baseText;
  const baseFiles =
    source === 'builtInUpdate' || prompt.custom === null
      ? prompt.builtInFiles
      : prompt.custom.baseFiles;
  // The aside of the tab band: the built-in this text started from, composed around the server's day labels (D19).
  const startedFrom =
    source === 'builtInUpdate' && prompt.update !== null
      ? `the built-in of ${prompt.update.changedLabel}`
      : prompt.custom !== null
        ? `the built-in of ${prompt.custom.baseLabel}`
        : 'the built-in of today';
  const hunks = useMemo(
    () => (tab === 'edit' ? [] : changesFromBuiltIn(baseText, text)),
    [tab, baseText, text],
  );
  const textCounts = useMemo(
    () => countChanges(changesFromBuiltIn(baseText, text)),
    [baseText, text],
  );
  const changedFiles = useMemo(() => fileDiffs(baseFiles, files), [baseFiles, files]);
  const adds = changedFiles.reduce((sum, f) => sum + f.adds, textCounts.adds);
  const dels = changedFiles.reduce((sum, f) => sum + f.dels, textCounts.dels);
  // With files the label says how many differ, the text counted as one.
  const changedCount = changedFiles.length + (textCounts.adds + textCounts.dels > 0 ? 1 : 0);
  const inFiles =
    changedFiles.length === 0 ? '' : ` in ${changedCount} ${changedCount === 1 ? 'file' : 'files'}`;
  const preview = useItemMarkdown(text, undefined, tab === 'preview' && text.trim() !== '');

  const doSave = () => {
    const drafts = newest.current;
    if (!savable(drafts)) {
      setSaveTried(true);
      return;
    }
    const sent = drafts.map((f) => f.id);
    setSentIds(sent);
    save.mutate(
      {
        text,
        note: note.trim(),
        source,
        files: drafts.map((f) => ({ name: f.name, text: f.text })),
        basedOn: state.inUseRef,
        ...(source === 'builtInUpdate' ? { builtIn: state.builtInRef } : {}),
        ...(tookIn ? { tookInBuiltIn: state.builtInRef } : {}),
        ...(fromVersion === null ? {} : { fromVersion }),
      },
      {
        onSuccess: onClose,
        onError: (error) => {
          const { field } = refusal(error);
          const index = fileIndex(field);
          if (index === null && field !== 'files') return;
          setTab('edit');
          if (index !== null) setOpenId(sent[index] ?? null);
        },
      },
    );
  };
  // Ctrl/⌘+S saves wherever focus is in the page.
  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 's') {
        event.preventDefault();
        doSave();
      }
    };
    document.addEventListener('keydown', onKeyDown);
    return () => document.removeEventListener('keydown', onKeyDown);
  });

  const cancel = () => (dirty ? setLeaving(true) : onClose());
  const failure = save.isError ? refusal(save.error) : null;
  const textError = failure?.field === 'text' ? failure.message : null;
  const refusedIndex = fileIndex(failure?.field);
  const refusedFiles =
    failure !== null && (refusedIndex !== null || failure.field === 'files')
      ? {
          id: refusedIndex === null ? null : (sentIds[refusedIndex] ?? null),
          message: failure.message,
        }
      : null;
  const otherError =
    failure !== null && failure.field !== 'text' && refusedFiles === null ? failure.message : null;
  const footerError = otherError ?? blocker ?? nothingToSave;
  const openFile = files.find((f) => f.id === openId);

  return (
    <section
      data-testid={ids.editor}
      aria-label={`Edit ${prompt.name}`}
      data-source={source}
      className="grid min-w-0"
    >
      <TabBand
        label="Editor"
        tabs={[
          { id: 'edit', label: 'Edit', testId: ids.editorTabEdit },
          { id: 'preview', label: 'Preview', testId: ids.editorTabPreview },
          {
            id: 'changes',
            label: 'Changes from built-in',
            count: `+${adds} −${dels}${inFiles}`,
            testId: ids.editorTabChanges,
          },
        ]}
        active={tab}
        onChange={setTab}
        aside={<span data-testid={ids.editorStartedFrom}>Started from {startedFrom}</span>}
      />

      <div className="min-w-0">
        {tab === 'edit' ? (
          // The text is the editing body; the files are their own section under it, beside the same side panel.
          <div className="grid min-w-0 grid-cols-[minmax(0,1fr)_230px] grid-rows-[1fr_auto] touch:grid-cols-[minmax(0,1fr)] touch:grid-rows-none">
            <div data-testid={ids.editorBody} className="flex min-w-0 flex-col">
              <textarea
                data-testid={ids.editorText}
                aria-label={`Custom ${prompt.name} Markdown`}
                spellCheck={false}
                value={text}
                onChange={(event) => setText(event.target.value)}
                className={`block w-full flex-1 ${files.length === 0 ? 'min-h-[460px]' : 'min-h-[340px]'} resize-none border-0 bg-panel p-3 font-mono text-[length:var(--text-sm)] leading-[1.55] text-ink outline-none [tab-size:2] focus-visible:shadow-[inset_0_0_0_2px_var(--color-accent)]`}
              />
            </div>
            <div className="min-w-0">
              <FilesEditor
                files={files}
                setFiles={setFiles}
                openId={openId}
                setOpenId={setOpenId}
                rules={rules}
                refused={refusedFiles}
                saveTried={saveTried}
              />
            </div>
            <div
              data-testid={ids.editorSide}
              className="col-start-2 row-span-2 row-start-1 grid min-w-0 content-start gap-3 border-l border-edge bg-canvas p-3 text-[length:var(--text-xs)] touch:col-start-1 touch:row-span-1 touch:row-start-auto touch:border-t touch:border-l-0"
            >
              <EditorChecks
                text={text}
                prompt={prompt}
                onChange={setText}
                hasFiles={files.length > 0}
              />
              <SizeMeter
                bytes={bytes}
                maxBytes={rules.maxTextBytes}
                file={
                  openFile === undefined
                    ? undefined
                    : {
                        name: openFile.name === '' ? 'New file' : openFile.name,
                        bytes: promptByteSize(openFile.text),
                        maxBytes: rules.maxFileBytes,
                      }
                }
              />
              <section>
                <SideHeading>Tips</SideHeading>
                <p data-testid={ids.editorTip} className="m-0 text-ink-muted">
                  {files.length === 0
                    ? 'Add project rules at the end rather than rewriting built-in sections: built-in updates then apply cleanly.'
                    : 'Keep what every run needs in the prompt’s text. Move the details of one step to a file.'}
                </p>
              </section>
            </div>
          </div>
        ) : null}
        {tab === 'preview' ? (
          <div data-testid={ids.editorPreview} className="min-h-[200px] p-3">
            {text.trim() === '' ? (
              <p className="m-0 text-ink-muted">Nothing to preview.</p>
            ) : preview.data ? (
              <Markdown html={preview.data.html} />
            ) : preview.isError ? (
              <p role="alert" className="m-0 text-alert">
                The preview could not be rendered.
              </p>
            ) : (
              <p className="m-0 text-ink-muted">Rendering…</p>
            )}
          </div>
        ) : null}
        {tab === 'changes' ? <ChangesPanel hunks={hunks} files={changedFiles} /> : null}
        {textError ? (
          <p
            data-testid={ids.editorError}
            role="alert"
            className="m-0 px-3 py-1 text-[length:var(--text-sm)] text-alert"
          >
            {textError}
          </p>
        ) : null}
      </div>

      {/* Pinned to the bottom of the panel, so a long side panel never pushes Save out of view (design-gaps §13). */}
      <div
        data-testid={ids.editorFooter}
        className="sticky bottom-0 z-10 grid gap-1 border-t border-edge bg-canvas px-3 py-2"
      >
        {waiting === null ? null : (
          <TookInBox
            waiting={waiting}
            ticked={tookIn}
            paused={fromVersion !== null}
            onTick={setTookIn}
          />
        )}
        <div className="flex flex-wrap items-center gap-2">
          <input
            data-testid={ids.editorNote}
            className="field min-w-[200px] flex-1"
            aria-label="Change note"
            placeholder="What did you change? (shown in History)"
            maxLength={rules.maxNoteLength}
            value={note}
            onChange={(event) => setNote(event.target.value)}
          />
          <span className="text-[length:var(--text-xs)] text-ink-muted" aria-hidden>
            {note.length}/{rules.maxNoteLength}
          </span>
          <button
            type="button"
            data-testid={ids.editorCancel}
            className="btn touch:min-h-[var(--touch-target)]"
            onClick={cancel}
          >
            Cancel
          </button>
          <button
            type="button"
            data-testid={ids.editorSave}
            className="btn-signal touch:min-h-[var(--touch-target)]"
            disabled={!canSave}
            onClick={doSave}
          >
            {save.isPending ? 'Saving…' : `Save as custom v${nextNumber}`}
          </button>
        </div>
        {footerError ? (
          <p
            data-testid={ids.editorSaveError}
            role="alert"
            className="m-0 text-[length:var(--text-sm)] text-alert"
          >
            {footerError}
          </p>
        ) : null}
      </div>

      {leaving ? (
        <Dialog
          title="Discard your unsaved custom prompt?"
          testId={ids.editorLeaveDialog}
          width="440px"
          onClose={() => setLeaving(false)}
          footer={
            <>
              <button
                type="button"
                data-testid={ids.editorLeaveStay}
                className="btn-ghost touch:min-h-[var(--touch-target)]"
                onClick={() => setLeaving(false)}
              >
                Keep editing
              </button>
              <button
                type="button"
                data-testid={ids.editorLeaveDiscard}
                className="btn-danger-ghost touch:min-h-[var(--touch-target)]"
                onClick={onClose}
              >
                Discard
              </button>
            </>
          }
        >
          <p className="m-0">Your edits to {prompt.name} haven’t been saved.</p>
        </Dialog>
      ) : null}
    </section>
  );
}
