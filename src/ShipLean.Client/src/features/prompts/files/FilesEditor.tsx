import { useEffect, useRef, type Dispatch, type SetStateAction } from 'react';
import type { PromptRulesDto } from '@shiplean/core/api/prompts';
import { promptByteSize } from '../editor/byteSize';
import { unknownPlaceholders } from '../editor/placeholders';
import { promptsTestIds as ids } from '../testIds';
import { FileEditor } from './FileEditor';
import {
  fileCountProblem,
  fileNameProblem,
  hasConflictMarks,
  type FileDraft,
} from './fileNameProblem';
import { languageLabel } from './language';

const CHOICES = {
  youRemoved: 'You removed this file and the built-in changed it.',
  builtInRemoved: 'The built-in removed this file and you changed it.',
} as const;

const BUTTON = 'btn touch:min-h-[var(--touch-target)]';
const DANGER = 'btn-danger-ghost touch:min-h-[var(--touch-target)]';
// Toggle, name, language, size and Remove; a phone drops the language.
const ROW =
  'grid grid-cols-[1.75rem_minmax(0,1fr)_6rem_4.5rem_auto] items-center gap-x-2 border-t border-edge px-3 py-1.5 touch:grid-cols-[2rem_minmax(0,1fr)_auto_auto]';

// As the server labels a saved file: one decimal, without ".0".
const sizeLabel = (text: string) => `${Math.round((promptByteSize(text) / 1024) * 10) / 10} KB`;

/** The files under the prompt's text: one row each, one open at a time (D10). */
export function FilesEditor(props: {
  files: FileDraft[];
  setFiles: Dispatch<SetStateAction<FileDraft[]>>;
  openId: number | null;
  setOpenId: (id: number | null) => void;
  rules: PromptRulesDto;
  /** What the server refused about one file, or about the whole list. */
  refused: { id: number | null; message: string } | null;
}) {
  const { files, setFiles, openId, setOpenId, rules, refused } = props;
  const added = useRef<number | null>(null);
  const nameInput = useRef<HTMLInputElement>(null);
  // A new file opens with its name focused.
  useEffect(() => {
    if (added.current === null || added.current !== openId) return;
    added.current = null;
    nameInput.current?.focus();
  }, [openId]);

  const update = (id: number, change: Partial<FileDraft>) =>
    setFiles((current) => current.map((f) => (f.id === id ? { ...f, ...change } : f)));
  const add = () => {
    const id = files.reduce((highest, f) => Math.max(highest, f.id), 0) + 1;
    setFiles((current) => [...current, { id, name: '', text: '', needsYou: null }]);
    added.current = id;
    setOpenId(id);
  };
  const names = files.map((f) => f.name);
  const listProblem =
    (refused?.id === null ? refused.message : null) ??
    fileCountProblem(files.length, rules.maxFiles);

  return (
    <section
      data-testid={ids.filesSection}
      aria-label="Files"
      className="min-w-0 border-t border-edge"
    >
      <header className="flex flex-wrap items-center gap-2 bg-sunken px-3 py-2">
        <b>Files</b>
        <span
          data-testid={ids.filesCount}
          className="min-w-0 flex-1 text-[length:var(--text-sm)] text-ink-muted"
        >
          {files.length} of {rules.maxFiles}. The agent opens a file by its name, so say in the text
          when to read it.
        </span>
        <button
          type="button"
          data-testid={ids.filesAdd}
          className={BUTTON}
          disabled={files.length >= rules.maxFiles}
          onClick={add}
        >
          + Add file
        </button>
      </header>
      {files.map((file, index) => {
        const open = file.id === openId;
        const nameError =
          (refused?.id === file.id ? refused.message : null) ??
          fileNameProblem(file.name, names.slice(0, index), rules.maxFileNameLength);
        const choice =
          file.needsYou === 'youRemoved' || file.needsYou === 'builtInRemoved'
            ? file.needsYou
            : null;
        const needsYou =
          choice !== null || (file.needsYou === 'bothChanged' && hasConflictMarks(file.text));
        const label = file.name === '' ? 'the new file' : file.name;
        const toggle = () => setOpenId(open ? null : file.id);
        return (
          <div key={file.id} data-testid={ids.fileRow} data-name={file.name} className="min-w-0">
            <div className={`${ROW} ${open ? 'bg-signal-soft' : ''}`}>
              <button
                type="button"
                data-testid={ids.fileToggle}
                aria-expanded={open}
                aria-label={`${open ? 'Close' : 'Open'} ${label}`}
                className="min-h-7 cursor-pointer border-0 bg-transparent p-0 text-left text-ink touch:min-h-[var(--touch-target)]"
                onClick={toggle}
              >
                {open ? '▾' : '▸'}
              </button>
              <div className="min-w-0">
                {open ? (
                  <input
                    ref={nameInput}
                    data-testid={ids.fileNameInput}
                    aria-label="File name"
                    aria-invalid={nameError !== null}
                    spellCheck={false}
                    autoCapitalize="none"
                    autoCorrect="off"
                    className={`field w-full font-mono touch:min-h-[var(--touch-target)] ${nameError === null ? '' : 'border-alert'}`}
                    value={file.name}
                    onChange={(event) => update(file.id, { name: event.target.value })}
                  />
                ) : (
                  <button
                    type="button"
                    data-testid={ids.fileName}
                    className="min-h-7 w-full cursor-pointer border-0 bg-transparent p-0 text-left font-mono text-[length:var(--text-sm)] [overflow-wrap:anywhere] text-ink touch:min-h-[var(--touch-target)]"
                    onClick={toggle}
                  >
                    {file.name}
                  </button>
                )}
                {nameError === null ? null : (
                  <span
                    data-testid={ids.fileNameError}
                    role="alert"
                    className="block text-[length:var(--text-sm)] text-alert"
                  >
                    {nameError}
                  </span>
                )}
              </div>
              <span
                data-testid={ids.fileLanguage}
                className="text-[length:var(--text-xs)] text-ink-muted touch:hidden"
              >
                {languageLabel(file.name)}
              </span>
              <span
                data-testid={ids.fileSize}
                className="text-right text-[length:var(--text-xs)] whitespace-nowrap text-ink-muted"
              >
                {sizeLabel(file.text)}
              </span>
              <button
                type="button"
                data-testid={ids.fileRemove}
                data-choice="remove"
                className={DANGER}
                onClick={() => setFiles((current) => current.filter((f) => f.id !== file.id))}
              >
                Remove
              </button>
              {needsYou ? (
                <div className="col-[2/-1] flex flex-wrap items-center gap-2 py-1 text-[length:var(--text-sm)]">
                  <span data-testid={ids.fileNeedsYouChip} className="font-semibold text-caution">
                    Needs you
                  </span>
                  {choice === null ? null : (
                    <>
                      <span className="text-ink-muted">{CHOICES[choice]}</span>
                      {/* There is no test id of its own for Keep: it shares the row's choice id. */}
                      <button
                        type="button"
                        data-testid={ids.fileRemove}
                        data-choice="keep"
                        className={BUTTON}
                        onClick={() => update(file.id, { needsYou: null })}
                      >
                        Keep
                      </button>
                    </>
                  )}
                </div>
              ) : null}
            </div>
            {open ? (
              <div data-testid={ids.fileBody} className="relative min-w-0 border-t border-edge">
                <FileEditor
                  name={file.name}
                  text={file.text}
                  label={`Content of ${label}`}
                  testId={ids.fileTextEditor}
                  onChange={(text) => update(file.id, { text })}
                />
                {file.text === '' ? (
                  <span
                    aria-hidden
                    className="pointer-events-none absolute top-3 left-3 font-mono text-[length:var(--text-sm)] text-ink-muted"
                  >
                    The file’s content
                  </span>
                ) : null}
                {unknownPlaceholders(file.text, []).map((blank) => (
                  <p
                    key={blank}
                    data-testid={ids.fileBlankWarning}
                    className="m-0 px-3 pb-2 text-[length:var(--text-sm)] text-caution"
                  >
                    ShipLean doesn’t fill in {blank} in a file. Keep it in the prompt’s text.
                  </p>
                ))}
              </div>
            ) : null}
          </div>
        );
      })}
      {listProblem === null ? null : (
        <p
          data-testid={ids.editorSaveError}
          role="alert"
          className="m-0 border-t border-edge px-3 py-1 text-[length:var(--text-sm)] text-alert"
        >
          {listProblem}
        </p>
      )}
    </section>
  );
}
