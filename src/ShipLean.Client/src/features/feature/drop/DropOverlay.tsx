import type { AttachmentOutcome } from '@shiplean/core/api/attachments';
import { useTouchShell } from '../../../touch/useTouchShell';
import { Dialog } from '../../../components/Dialog';
import { formatSize } from '../../workItem/side/fileSize';
import { limitsNote } from '../attachments/attachmentGroups';
import { designReviewTestIds } from '../../designReview/testIds';
import { featureTestIds as ids } from '../testIds';
import { pairsLightDark } from './pairsLightDark';

export interface DropEntry {
  file: File;
  outcome: AttachmentOutcome;
  message: string;
  /** The file it replaces is a design (and review is on), and the version the new file becomes. */
  design?: boolean;
  nextVersion?: number | null;
  /** Set when the upload of this file was refused. */
  error: string | null;
}

const badge: Record<AttachmentOutcome, string> = {
  add: 'New',
  replace: 'Replace',
  tooLarge: 'Too large',
  overTotal: 'Over the item limit',
};

const tickOn = 'border-signal bg-signal-soft';
const tickOff = 'border-edge';

export const isUploadable = (entry: DropEntry) =>
  entry.outcome === 'add' || entry.outcome === 'replace';

export function DropOverlay({
  itemKey,
  entries,
  uploading,
  onUpload,
  mockups,
  designs,
  onCancel,
}: {
  itemKey: string;
  entries: DropEntry[];
  uploading: boolean;
  onUpload: () => void;
  mockups: { offered: boolean; checked: boolean; onChange: (checked: boolean) => void };
  designs: { offered: boolean; checked: boolean; onChange: (checked: boolean) => void };
  onCancel: () => void;
}) {
  const { touch } = useTouchShell();
  const allowed = entries.filter(isUploadable).length;
  const pairs =
    mockups.offered &&
    pairsLightDark(entries.map((entry) => ({ name: entry.file.name, type: entry.file.type })));
  return (
    <Dialog
      title={touch ? `Attach to ${itemKey}` : `Drop to attach to ${itemKey}`}
      onClose={onCancel}
      footer={
        <>
          <button
            type="button"
            data-testid={ids.dropCancel}
            className="ml-auto h-7 touch:h-10 rounded-control border border-edge px-3 text-[length:var(--text-sm)] text-ink"
            onClick={onCancel}
          >
            Cancel
          </button>
          <button
            type="button"
            data-testid={ids.dropUpload}
            disabled={allowed === 0 || uploading}
            className="h-7 touch:h-10 rounded-control bg-signal px-3 text-[length:var(--text-sm)] text-white disabled:opacity-50"
            onClick={onUpload}
          >
            {uploading ? 'Uploading…' : allowed === 1 ? 'Upload 1 file' : `Upload ${allowed} files`}
          </button>
        </>
      }
    >
      <div data-testid={ids.dropOverlay} className="grid gap-2">
        {designs.offered ? (
          <label
            className={`grid grid-cols-[18px_minmax(0,1fr)] items-start gap-2 rounded-md border px-3 py-2.5 text-[length:var(--text-sm)] text-ink ${designs.checked ? tickOn : tickOff}`}
          >
            <input
              type="checkbox"
              data-testid={designReviewTestIds.attachDesignTick}
              checked={designs.checked}
              onChange={(event) => designs.onChange(event.target.checked)}
              className="mt-[3px] touch:size-5 accent-signal"
            />
            <span className="grid gap-0.5">
              <b className="font-semibold">This is a design to review</b>
              <span className="text-[length:var(--text-xs)] text-ink-muted">
                People can comment on it and answer its choices. For HTML pages.
              </span>
              {entries
                .filter((entry) => entry.design && entry.nextVersion)
                .map((entry) => (
                  <span
                    key={entry.file.name}
                    data-testid={designReviewTestIds.attachDesignVersion}
                    className="text-[length:var(--text-xs)] text-ink-muted"
                  >
                    Page. Replaces the one on {itemKey} and becomes v{entry.nextVersion}. Its
                    comments stay.
                  </span>
                ))}
            </span>
          </label>
        ) : null}
        {mockups.offered ? (
          <label
            className={`grid grid-cols-[18px_minmax(0,1fr)] items-start gap-2 rounded-md border px-3 py-2.5 text-[length:var(--text-sm)] text-ink ${mockups.checked ? tickOn : tickOff}`}
          >
            <input
              type="checkbox"
              data-testid={ids.dropMockupTick}
              checked={mockups.checked}
              onChange={(event) => mockups.onChange(event.target.checked)}
              className="mt-[3px] touch:size-5 accent-signal"
            />
            <span className="grid gap-0.5">
              <b className="font-semibold">These are screen mock-ups</b>
              <span
                data-testid={ids.dropMockupHint}
                className="text-[length:var(--text-xs)] text-ink-muted"
              >
                They show on this Feature and under Design › Mock-ups.
              </span>
            </span>
          </label>
        ) : null}
        {entries.map((entry) => (
          <div
            key={entry.file.name}
            data-testid={ids.dropOutcome}
            data-outcome={entry.outcome}
            className={`grid gap-0.5 rounded-md border px-3 py-2 ${
              entry.outcome === 'replace' ? 'border-caution bg-caution/15' : 'border-edge'
            }`}
          >
            <div className="flex items-center gap-2 text-[length:var(--text-sm)]">
              <span className="min-w-0 flex-1 truncate font-mono">{entry.file.name}</span>
              <span className="text-[length:var(--text-xs)] text-ink-muted">
                {formatSize(entry.file.size)}
              </span>
              <span className="rounded-full bg-canvas px-2 text-[length:var(--text-xs)] font-medium text-ink">
                {badge[entry.outcome]}
              </span>
            </div>
            {entry.message ? (
              <span
                data-testid={ids.dropOutcomeMessage}
                className="text-[length:var(--text-xs)] text-ink-muted"
              >
                {entry.message}
              </span>
            ) : null}
            {entry.error ? (
              <span
                data-testid={ids.dropError}
                role="alert"
                className="text-[length:var(--text-xs)] text-alert"
              >
                {entry.error}
              </span>
            ) : null}
          </div>
        ))}
        {pairs ? (
          <p
            data-testid={ids.dropPairNote}
            className="m-0 text-[length:var(--text-sm)] text-ink-muted"
          >
            A light and a dark picture with the same name become one screen that follows the
            viewer's theme.
          </p>
        ) : null}
        <p className="m-0 text-[length:var(--text-sm)] text-ink-muted">{limitsNote}</p>
      </div>
    </Dialog>
  );
}
