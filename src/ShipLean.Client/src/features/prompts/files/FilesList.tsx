import { useState } from 'react';
import type { PromptFileDto } from '@shiplean/core/api/prompts';
import { promptsTestIds as ids } from '../testIds';
import { FileSource } from './FileSource';
import { languageLabel } from './language';

// One grid for the toggle and the space Copy takes, so the columns line up whether a row is open or not. A phone
// drops the language and Copy.
const rowGrid =
  'grid grid-cols-[14px_minmax(0,1fr)_78px_62px] items-center gap-2.5 phone:grid-cols-[14px_minmax(0,1fr)_56px]';

/** A prompt's files, read only: one row per file, at most one of them open. */
export function FilesList({ files }: { files: PromptFileDto[] }) {
  const [open, setOpen] = useState<string | null>(null);
  return (
    <section
      data-testid={ids.filesSection}
      aria-label="Files"
      className="min-w-0 border-t border-edge text-[length:var(--text-sm)]"
    >
      <div className="flex items-center gap-2 bg-sunken px-3 py-2">
        <strong>Files</strong>
        <span data-testid={ids.filesCount} className="text-ink-muted">
          {files.length}
        </span>
      </div>
      <ul className="m-0 list-none p-0">
        {files.map((file) => {
          const isOpen = open === file.name;
          return (
            <li key={file.name} data-testid={ids.fileRow} className="border-t border-edge">
              <div
                className={`flex min-h-[var(--row-height)] items-stretch gap-2.5 px-3 phone:min-h-[44px] ${
                  isOpen ? 'bg-signal-soft/55' : ''
                }`}
              >
                <button
                  type="button"
                  data-testid={ids.fileToggle}
                  aria-expanded={isOpen}
                  onClick={() => setOpen(isOpen ? null : file.name)}
                  className={`${rowGrid} min-w-0 flex-1 cursor-pointer border-0 bg-transparent p-0 py-[3px] text-left text-ink focus-visible:outline-2 focus-visible:outline-signal`}
                >
                  <span aria-hidden="true">{isOpen ? '▾' : '▸'}</span>
                  <span
                    data-testid={ids.fileName}
                    className="font-[family-name:var(--font-mono)] [overflow-wrap:anywhere]"
                  >
                    {file.name}
                  </span>
                  <span
                    data-testid={ids.fileLanguage}
                    className="text-[length:var(--text-xs)] text-ink-muted phone:hidden"
                  >
                    {languageLabel(file.name)}
                  </span>
                  <span
                    data-testid={ids.fileSize}
                    className="text-right text-[length:var(--text-xs)] text-ink-muted"
                  >
                    {file.sizeLabel}
                  </span>
                </button>
                <span className="flex w-[58px] items-center justify-end phone:hidden">
                  {isOpen ? (
                    <button
                      type="button"
                      data-testid={ids.fileCopy}
                      aria-label={`Copy ${file.name}`}
                      onClick={() =>
                        void navigator.clipboard.writeText(file.text).catch(() => undefined)
                      }
                      className="cursor-pointer border-0 bg-transparent px-1 font-medium text-signal focus-visible:outline-2 focus-visible:outline-signal touch:min-h-(--touch-target)"
                    >
                      Copy
                    </button>
                  ) : null}
                </span>
              </div>
              {isOpen ? (
                <div data-testid={ids.fileBody} className="border-t border-edge">
                  <FileSource name={file.name} text={file.text} label={file.name} />
                </div>
              ) : null}
            </li>
          );
        })}
      </ul>
    </section>
  );
}
