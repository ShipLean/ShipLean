import { Link } from 'react-router-dom';
import type { AttachmentFrameDto } from '@shiplean/core/api/attachments';
import { TypeIcon } from '../../../components/TypeIcon';
import { routePath } from '../../../routes';
import { useTouchShell } from '../../../touch/useTouchShell';
import { attachmentMeta } from '../header/attachmentMeta';
import { attachmentTestIds as ids } from '../testIds';

// The page head: ← the item (desktop; the phone's back is in the top bar), then the name, the facts line, Open in a tab
// (desktop, as on Design's viewer) and Download. On a phone the facts line takes its own row.
export function HtmlHeader({
  projectKey,
  itemKey,
  data,
}: {
  projectKey: string;
  itemKey: string;
  data: AttachmentFrameDto;
}) {
  const { touch } = useTouchShell();
  const { attachment, workItem, frame } = data;
  return (
    <header
      data-testid={ids.htmlHeader}
      className="grid gap-1 border-b border-edge bg-panel px-4 pt-2 pb-3 touch:px-3"
    >
      {touch ? null : (
        <Link
          data-testid={ids.htmlBack}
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
        <h1
          data-testid={ids.htmlName}
          className="m-0 min-w-0 truncate font-[family-name:var(--font-mono)] text-[length:var(--text-lg)] font-semibold touch:text-[length:var(--text-md)]"
        >
          {attachment.name}
        </h1>
        <span
          data-testid={ids.htmlMeta}
          className="text-[length:var(--text-xs)] text-ink-muted touch:basis-full"
        >
          {attachmentMeta(attachment)}
        </span>
        <span className="flex-1 touch:hidden" />
        <a
          data-testid={ids.htmlOpenTab}
          href={frame.baseUrl + encodeURIComponent(attachment.name)}
          target="_blank"
          rel="noopener"
          className="inline-flex h-7 items-center rounded-control border border-edge bg-panel px-3 text-[length:var(--text-sm)] text-ink no-underline touch:hidden"
        >
          Open in a tab
        </a>
        <a
          data-testid={ids.htmlDownload}
          href={attachment.downloadUrl}
          download={attachment.name}
          className="inline-flex h-7 touch:ml-auto touch:h-[var(--touch-target)] items-center rounded-control border border-edge bg-panel px-3 text-[length:var(--text-sm)] text-ink no-underline"
        >
          Download
        </a>
      </div>
    </header>
  );
}
