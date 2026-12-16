import { Link } from 'react-router-dom';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { routePath } from '../../../routes';
import { formatSize } from '../../workItem/side/fileSize';
import { attachmentTestIds as ids } from '../testIds';

// One video in the "Videos on SHIP-n" list: the ▶ marker, its name (a link to its page unless it is this one) and size.
export function VideoSiblingRow({
  projectKey,
  itemKey,
  file,
  isCurrent,
}: {
  projectKey: string;
  itemKey: string;
  file: AttachmentDto;
  isCurrent: boolean;
}) {
  return (
    <li
      data-testid={ids.videoSibling}
      aria-current={isCurrent ? 'page' : undefined}
      className="flex min-h-7.5 touch:min-h-12 items-center gap-1.5 border-t border-edge/60 px-2 text-[length:var(--text-sm)] first:border-t-0 aria-[current=page]:bg-signal-soft"
    >
      <span
        aria-hidden="true"
        className="inline-grid size-4 flex-none place-items-center rounded-full bg-signal-soft text-[8px] text-signal"
      >
        ▶
      </span>
      {isCurrent ? (
        <span className="min-w-0 flex-1 truncate">{file.name}</span>
      ) : (
        <Link
          to={routePath('workItemAttachment', {
            key: projectKey,
            itemKey,
            attachmentId: file.id,
          })}
          className="min-w-0 flex-1 truncate touch:flex touch:items-center touch:self-stretch text-ink no-underline hover:text-signal hover:underline"
        >
          {file.name}
        </Link>
      )}
      <span className="text-[length:var(--text-xs)] whitespace-nowrap text-ink-muted">
        {formatSize(file.sizeBytes)}
      </span>
    </li>
  );
}
