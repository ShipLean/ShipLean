import { useEffect, useId, useRef, type Dispatch, type SetStateAction } from 'react';
import type { PromptRulesDto } from '@shiplean/core/api/prompts';
import { useTouchShell } from '../../../touch/useTouchShell';
import { promptByteSize } from '../editor/byteSize';
import { unknownPlaceholders } from '../editor/placeholders';
import { promptsTestIds as ids } from '../testIds';
import { FileEditor } from './FileEditor';
import { fileNameProblem, hasConflictMarks, newDraftId, type FileDraft } from './fileNameProblem';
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
  saveTried: boolean;
}) {
  const { files, setFiles, openId, setOpenId, rules, refused, saveTried } = props;
  const { touch } = useTouchShell();
  // Where the focus goes once a change is drawn: what had it is gone, so it would fall to the page.
  const prefix = useId();
  const domId = (part: 'name' | 'toggle' | 'error' | 'add', id = 0) => `${prefix}${part}-${id}`;
  const focusNext = useRef<string | null>(null);
  useEffect(() => {
    if (focusNext.current === null) return;
    document.getElementById(focusNext.current)?.focus();
    focusNext.current = null;
  });

  const update = (id: number, change: Partial<FileDraft>) =>
    setFiles((current) => current.map((f) => (f.id === id ? { ...f, ...change } : f)));
  const add = () => {
    const id = newDraftId();
    setFiles((current) => [...current, { id, name: '', text: '', needsYou: null, fresh: true }]);
    focusNext.current = domId('name', id);
    setOpenId(id);
  };
  const remove = (index: number) => {
    const { id } = files[index]!;
    const next = files[index + 1] ?? files[index - 1];
    focusNext.current = next === undefined ? domId('add') : domId('toggle', next.id);
    setFiles((current) => current.filter((f) => f.id !== id));
    if (id === openId) setOpenId(null);
  };
  const names = files.map((f) => f.name);
  // Keep makes one row's buttons wider, so then every row gets that width and the columns still line up.
  const hasChoice = files.some(
    (f) => f.needsYou === 'youRemoved' || f.needsYou === 'builtInRemoved',
  );
  const listRefusal = refused?.id === null ? refused.message : null;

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
          id={domId('add')}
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
        const nameProblem =
          file.fresh === true && !saveTried && open
            ? null
            : fileNameProblem(file.name, names.slice(0, index), rules.maxFileNameLength);
        const errors = [nameProblem, refused?.id === file.id ? refused.message : null].filter(
          (message) => message !== null,
        );
        const invalid = errors.length > 0;
        const choice =
          file.needsYou === 'youRemoved' || file.needsYou === 'builtInRemoved'
            ? file.needsYou
            : null;
        const needsYou =
          choice !== null || (file.needsYou === 'bothChanged' && hasConflictMarks(file.text));
        const label = file.name === '' ? 'the new file' : file.name;
        const toggle = () => setOpenId(open ? null : file.id);
        const keepButton =
          choice === null ? null : (
            <button
              type="button"
              data-testid={ids.fileKeep}
              aria-label={`Keep ${label}`}
              // On a phone it has a line of its own, after Remove, so it is drawn there too: the tab order follows.
              className={`${BUTTON} touch:col-start-2 touch:justify-self-start`}
              onClick={() => {
                focusNext.current = domId('toggle', file.id);
                update(file.id, { needsYou: null });
              }}
            >
              Keep
            </button>
          );
        return (
          <div key={file.id} data-testid={ids.fileRow} data-name={file.name} className="min-w-0">
            <div className={`${ROW} ${open ? 'bg-signal-soft' : ''}`}>
              <button
                id={domId('toggle', file.id)}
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
                    id={domId('name', file.id)}
                    data-testid={ids.fileNameInput}
                    aria-label="File name"
                    aria-invalid={invalid}
                    aria-describedby={invalid ? domId('error', file.id) : undefined}
                    spellCheck={false}
                    autoCapitalize="none"
                    autoCorrect="off"
                    className={`field w-full font-mono touch:min-h-[var(--touch-target)] ${invalid ? 'border-alert' : ''}`}
                    value={file.name}
                    onChange={(event) =>
                      update(file.id, { name: event.target.value, fresh: false })
                    }
                  />
                ) : (
                  <button
                    type="button"
                    data-testid={ids.fileName}
                    aria-label={file.name === '' ? `Open ${label}` : undefined}
                    className="min-h-7 w-full cursor-pointer border-0 bg-transparent p-0 text-left font-mono text-[length:var(--text-sm)] [overflow-wrap:anywhere] text-ink touch:min-h-[var(--touch-target)]"
                    onClick={() => {
                      focusNext.current = domId('name', file.id);
                      toggle();
                    }}
                  >
                    {file.name}
                  </button>
                )}
                {invalid ? (
                  <div id={domId('error', file.id)}>
                    {errors.map((message) => (
                      <span
                        key={message}
                        data-testid={ids.fileNameError}
                        role="alert"
                        className="block text-[length:var(--text-sm)] text-alert"
                      >
                        {message}
                      </span>
                    ))}
                  </div>
                ) : null}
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
              <div
                className={`flex items-center justify-end gap-2 touch:contents ${hasChoice ? 'min-w-40' : ''}`}
              >
                {touch ? null : keepButton}
                <button
                  type="button"
                  data-testid={ids.fileRemove}
                  aria-label={`Remove ${label}`}
                  className={DANGER}
                  onClick={() => remove(index)}
                >
                  Remove
                </button>
              </div>
              {needsYou ? (
                <div className="col-[2/-1] flex flex-wrap items-center gap-2 py-1 text-[length:var(--text-sm)]">
                  <span data-testid={ids.fileNeedsYouChip} className="font-semibold text-caution">
                    Needs you
                  </span>
                  {choice === null ? null : (
                    <span className="text-ink-muted">{CHOICES[choice]}</span>
                  )}
                </div>
              ) : null}
              {touch ? keepButton : null}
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
      {listRefusal === null ? null : (
        <p
          data-testid={ids.editorSaveError}
          role="alert"
          className="m-0 border-t border-edge px-3 py-1 text-[length:var(--text-sm)] text-alert"
        >
          {listRefusal}
        </p>
      )}
    </section>
  );
}
