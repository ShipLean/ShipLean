import { useEffect, useState } from 'react';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { Dialog } from '../../../components/Dialog';
import { featureTestIds as ids } from '../testIds';

const arrow =
  'grid size-9 shrink-0 place-items-center rounded-full border border-edge bg-panel text-lg text-ink hover:bg-signal-soft disabled:opacity-30';

// Every image on the work item, with left and right arrows when there is more than one. The picture stays at its own
// pixel size: the dialog grows with it, and the dialog body scrolls once the picture is taller or wider than the page.
export function ImagePreview({
  images,
  start,
  onClose,
}: {
  images: AttachmentDto[];
  start: number;
  onClose: () => void;
}) {
  const [index, setIndex] = useState(() =>
    Math.min(Math.max(start, 0), Math.max(images.length - 1, 0)),
  );
  const count = images.length;
  const at = Math.min(index, Math.max(count - 1, 0));
  const image = images[at];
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

  if (!image) return null;
  return (
    <Dialog title={image.name} onClose={onClose} width="max-content">
      <div data-testid={ids.imagePreview} className="flex w-max flex-col items-center">
        <div className="flex w-max items-center gap-2">
          {many ? (
            <button
              type="button"
              aria-label="Previous image"
              data-testid={ids.imagePreviewPrev}
              disabled={at === 0}
              className={arrow}
              onClick={() => setIndex((current) => Math.max(current - 1, 0))}
            >
              ‹
            </button>
          ) : null}
          <img
            data-testid={ids.imagePreviewImage}
            src={image.downloadUrl}
            alt={image.name}
            className="block h-auto w-auto max-w-none shrink-0"
          />
          {many ? (
            <button
              type="button"
              aria-label="Next image"
              data-testid={ids.imagePreviewNext}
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
            data-testid={ids.imagePreviewCounter}
            className="m-0 mt-2 text-[length:var(--text-sm)] text-ink-muted"
          >
            {at + 1} of {count}
          </p>
        ) : null}
        <button
          type="button"
          data-testid={ids.imagePreviewClose}
          className="mt-3 h-7 rounded-control border border-edge px-3 text-[length:var(--text-sm)] text-ink hover:bg-signal-soft"
          onClick={onClose}
        >
          Close
        </button>
      </div>
    </Dialog>
  );
}
