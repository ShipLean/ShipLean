import { Link } from 'react-router-dom';
import type { AttachmentVideoDto } from '@shiplean/core/api/attachments';
import { TypeIcon } from '../../../components/TypeIcon';
import { routePath } from '../../../routes';
import { useTouchShell } from '../../../touch/useTouchShell';
import { attachmentMeta } from '../header/attachmentMeta';
import { attachmentTestIds as ids } from '../testIds';
import { videoExtension } from './videoLength';

// The page head: ← the item (desktop; the phone's back is in the top bar), then the type badge, the name, the facts line
// and Download. On a phone the facts line takes its own row.
export function VideoHeader({
  projectKey,
  itemKey,
  data,
}: {
  projectKey: string;
  itemKey: string;
  data: AttachmentVideoDto;
}) {
  const { touch } = useTouchShell();
  const { attachment, workItem } = data;
  return (
    <header
      data-testid={ids.videoHeader}
      className="grid gap-1 border-b border-edge bg-panel px-4 pt-2 pb-3 touch:px-3"
    >
      {touch ? null : (
        <Link
          data-testid={ids.videoBack}
          to={routePath('workItem', { key: projectKey, itemKey })}
          className="inline-flex items-center gap-1.5 text-[length:var(--text-sm)] text-ink-muted no-underline hover:text-signal hover:underline"
        >
          <span aria-hidden="true">←</span>
          <TypeIcon type={workItem.type.id} />
          <span>
            {workItem.key} {workItem.title}
          </span>
        </Link>
      )}
      <div className="flex flex-wrap items-center gap-2">
        <span
          aria-hidden="true"
          className="inline-grid h-[18px] min-w-[26px] flex-none place-items-center rounded-[var(--radius-xs)] border border-signal/45 bg-signal-soft px-0.5 font-[family-name:var(--font-mono)] text-[8px] leading-none font-bold text-signal"
        >
          {videoExtension(attachment.name)}
        </span>
        <h1
          data-testid={ids.videoName}
          className="m-0 min-w-0 truncate font-[family-name:var(--font-mono)] text-[length:var(--text-lg)] font-semibold touch:text-[length:var(--text-md)]"
        >
          {attachment.name}
        </h1>
        <span
          data-testid={ids.videoMeta}
          className="text-[length:var(--text-xs)] text-ink-muted touch:basis-full"
        >
          {attachmentMeta(attachment)}
        </span>
        <span className="flex-1 touch:hidden" />
        <a
          data-testid={ids.videoDownload}
          href={attachment.downloadUrl}
          download={attachment.name}
          className="inline-flex h-7 touch:h-[var(--touch-target)] touch:w-full touch:justify-center items-center rounded-control border border-edge bg-panel px-3 text-[length:var(--text-sm)] text-ink no-underline"
        >
          Download
        </a>
      </div>
    </header>
  );
}
