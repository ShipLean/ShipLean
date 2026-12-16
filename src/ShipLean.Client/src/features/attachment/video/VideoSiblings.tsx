import { Link } from 'react-router-dom';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { routePath } from '../../../routes';
import { formatSize } from '../../workItem/side/fileSize';
import { PanelHeading } from '../side/PanelHeading';
import { attachmentTestIds as ids } from '../testIds';

function PlayMark() {
  return (
    <span
      aria-hidden="true"
      className="inline-grid size-4 flex-none place-items-center rounded-full bg-signal-soft text-[8px] text-signal"
    >
      ▶
    </span>
  );
}

// "Videos on SHIP-n": this video, highlighted, and the item's other videos, each opening on its own page.
export function VideoSiblings({
  projectKey,
  itemKey,
  current,
  others,
}: {
  projectKey: string;
  itemKey: string;
  current: AttachmentDto;
  others: AttachmentDto[];
}) {
  return (
    <section
      data-testid={ids.videoSiblings}
      aria-label={`Videos on ${itemKey}`}
      className="grid gap-1"
    >
      <PanelHeading>Videos on {itemKey}</PanelHeading>
      <ul className="m-0 grid list-none overflow-hidden rounded-md border border-edge bg-panel p-0">
        {[current, ...others].map((file) => (
          <li
            key={file.id}
            data-testid={ids.videoSibling}
            aria-current={file.id === current.id ? 'page' : undefined}
            className="flex min-h-7.5 touch:min-h-12 items-center gap-1.5 border-t border-edge/60 px-2 text-[length:var(--text-sm)] first:border-t-0 aria-[current=page]:bg-signal-soft"
          >
            <PlayMark />
            {file.id === current.id ? (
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
        ))}
      </ul>
    </section>
  );
}
