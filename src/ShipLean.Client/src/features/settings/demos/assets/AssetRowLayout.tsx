import type { ReactNode } from 'react';
import type { DemoAssetDto } from '@shiplean/core/api/demos';
import { demosTestIds as ids } from '../../../demos/testIds';
import { formatSize } from '../../../workItem/side/fileSize';

export const PREVIEW_BOX =
  'grid h-11 w-[92px] place-items-center overflow-hidden rounded-control border border-edge text-ink';

/**
 * One asset's row: the preview cell, the name with `file · size`, the note and source, and the buttons. At 900 px and
 * below the note goes under the name and the buttons share a full row. `preview` is the first cell; `underName` sits
 * below the file line (a seek bar, or why a file can't play).
 */
export function AssetRowLayout({
  asset,
  preview,
  underName,
  onEdit,
}: {
  asset: DemoAssetDto;
  preview: ReactNode;
  underName?: ReactNode;
  /** Absent for a member: no Edit. */
  onEdit?: () => void;
}) {
  return (
    <li
      data-testid={ids.demoAssetRow}
      className="grid grid-cols-[92px_minmax(0,1fr)_minmax(0,1.55fr)_auto] items-start gap-x-3.5 gap-y-1 px-4 pt-2 pb-2.5 text-[length:var(--text-sm)] text-ink not-first:border-t not-first:border-edge/55 touch:grid-cols-[92px_minmax(0,1fr)] touch:px-3 touch:pt-2.5 touch:pb-3"
    >
      {preview}
      <div className="min-w-0">
        <div className="text-[13px] leading-[1.35] font-semibold [overflow-wrap:anywhere]">
          {asset.name}
        </div>
        <div className="text-[length:var(--text-xs)] leading-normal text-ink-muted [overflow-wrap:anywhere]">
          {asset.fileName} · {formatSize(asset.sizeBytes)}
        </div>
        {underName}
      </div>
      <div className="min-w-0 leading-[1.45] [overflow-wrap:anywhere] touch:col-span-full">
        {asset.whenToUse === null ? (
          <>
            <span data-testid={ids.demoAssetNoNote} className="font-medium text-caution">
              No note on when to use it.
            </span>{' '}
            Agents see only its name and kind.
          </>
        ) : (
          asset.whenToUse
        )}
        <span className="mt-0.5 block text-[length:var(--text-xs)] text-ink-muted">
          {asset.source === null ? 'No source noted' : `Source: ${asset.source}`}
        </span>
      </div>
      <div className="flex gap-1.5 touch:col-span-full">
        <a
          data-testid={ids.demoAssetDownload}
          className="btn touch:flex-1"
          aria-label={`Download ${asset.name}`}
          href={asset.contentUrl}
          download={asset.fileName}
        >
          Download
        </a>
        {onEdit === undefined ? null : (
          <button
            type="button"
            data-testid={ids.demoAssetEdit}
            aria-label={`Edit ${asset.name}`}
            className="btn touch:flex-1"
            onClick={onEdit}
          >
            Edit
          </button>
        )}
      </div>
    </li>
  );
}
