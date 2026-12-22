import { useEffect, useState } from 'react';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { Dialog } from '../../../components/Dialog';
import { featureTestIds as ids } from '../testIds';
import { CodePreviewSource } from './CodePreviewSource';

const arrow =
  'grid size-9 shrink-0 place-items-center rounded-full border border-edge bg-panel text-lg text-ink hover:bg-signal-soft disabled:opacity-30';

const action =
  'mt-3 h-7 rounded-control border border-edge px-3 text-[length:var(--text-sm)] text-ink hover:bg-signal-soft';

export function CodePreview({
  files,
  start,
  onClose,
}: {
  files: AttachmentDto[];
  start: number;
  onClose: () => void;
}) {
  const [index, setIndex] = useState(() =>
    Math.min(Math.max(start, 0), Math.max(files.length - 1, 0)),
  );
  const count = files.length;
  const at = Math.min(index, Math.max(count - 1, 0));
  const file = files[at];
  const many = count > 1;

  useEffect(() => {
    if (!many) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'ArrowLeft') setIndex((current) => Math.max(current - 1, 0));
      if (event.key === 'ArrowRight') setIndex((current) => Math.min(current + 1, count - 1));
    };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [count, many]);

  if (!file) return null;
  return (
    <Dialog title={file.name} onClose={onClose} width="720px">
      <div data-testid={ids.codePreview} className="grid place-items-center">
        <div className="flex w-full items-center gap-2">
          {many ? (
            <button
              type="button"
              aria-label="Previous file"
              data-testid={ids.codePreviewPrev}
              disabled={at === 0}
              className={arrow}
              onClick={() => setIndex((current) => Math.max(current - 1, 0))}
            >
              ‹
            </button>
          ) : null}
          <CodePreviewSource file={file} />
          {many ? (
            <button
              type="button"
              aria-label="Next file"
              data-testid={ids.codePreviewNext}
              disabled={at >= count - 1}
              className={arrow}
              onClick={() => setIndex((current) => Math.min(current + 1, count - 1))}
            >
              ›
            </button>
          ) : null}
        </div>
        {many ? (
          <p
            data-testid={ids.codePreviewCounter}
            className="m-0 mt-2 text-[length:var(--text-sm)] text-ink-muted"
          >
            {at + 1} of {count}
          </p>
        ) : null}
        <div className="flex gap-2">
          <a
            data-testid={ids.codePreviewDownload}
            className={action}
            href={file.downloadUrl}
            download={file.name}
          >
            Download
          </a>
          <button
            type="button"
            data-testid={ids.codePreviewClose}
            className={action}
            onClick={onClose}
          >
            Close
          </button>
        </div>
      </div>
    </Dialog>
  );
}
