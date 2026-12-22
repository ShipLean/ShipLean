import { useRef } from 'react';
import { featureTestIds as ids } from '../../feature/testIds';
import { workItemTestIds } from '../testIds';

// The "Attachments  n   + Attach" row. On a Feature the button opens the drop zone; everywhere else it opens a file picker.
export function AttachmentsHeading({
  count,
  attaching,
  onChoose,
  onFiles,
}: {
  count: number;
  attaching: boolean;
  onChoose: (() => void) | null;
  onFiles: (files: File[]) => void;
}) {
  const picker = useRef<HTMLInputElement>(null);
  return (
    <div className="flex items-center gap-2">
      <span className="text-[length:var(--text-xs)] font-semibold tracking-wide text-ink-muted uppercase">
        Attachments
      </span>
      <span
        data-testid={workItemTestIds.attachmentsCount}
        className="text-[length:var(--text-xs)] text-ink-muted"
      >
        {count}
      </span>
      <button
        type="button"
        data-testid={onChoose ? ids.railAttach : workItemTestIds.attachmentUpload}
        disabled={!onChoose && attaching}
        className="ml-auto h-6 rounded-control px-2 text-[length:var(--text-xs)] text-signal hover:bg-signal-soft disabled:opacity-50 touch:min-h-[var(--touch-target)]"
        onClick={() => (onChoose ? onChoose() : picker.current?.click())}
      >
        {!onChoose && attaching ? 'Attaching…' : '+ Attach'}
      </button>
      {onChoose ? null : (
        <input
          ref={picker}
          data-testid={workItemTestIds.attachmentFile}
          type="file"
          multiple
          aria-label="Attach files"
          className="hidden"
          onChange={(event) => {
            const files = Array.from(event.target.files ?? []);
            event.target.value = '';
            if (files.length > 0) onFiles(files);
          }}
        />
      )}
    </div>
  );
}
