import { isHtmlPage, type AttachmentDto } from '@shiplean/core/api/attachments';
import { Link } from 'react-router-dom';
import { routePath } from '../../../routes';
import { workItemTestIds as ids } from '../testIds';
import { AttachmentYouTube } from './AttachmentYouTube';
import { formatSize } from './fileSize';
import { PlayMarker } from './PlayMarker';

const nameClass =
  'min-w-0 flex-1 truncate text-ink hover:text-signal hover:underline touch:flex touch:min-h-[var(--touch-target)] touch:items-center touch:whitespace-normal touch:[overflow-wrap:anywhere]';

// One attachment: a link (a video opens its page, an HTML page opens rendered on its page, any other file downloads), its size, who attached it and when (the label
// comes from the server), and remove. A video sent with publish_video adds a line for its YouTube upload.
export function AttachmentRow({
  projectKey,
  itemKey,
  attachment,
  onArchive,
  retryingYouTube,
  onRetryYouTube,
}: {
  projectKey: string;
  itemKey: string;
  attachment: AttachmentDto;
  onArchive: () => void;
  retryingYouTube: boolean;
  onRetryYouTube: () => void;
}) {
  const by = attachment.uploadedBy?.name ?? 'Jira import';
  const page = routePath('workItemAttachment', {
    key: projectKey,
    itemKey,
    attachmentId: attachment.id,
  });
  return (
    <li
      data-testid={ids.attachment}
      data-attachment-id={attachment.id}
      className="flex min-h-7.5 flex-wrap items-center gap-1.5 border-t border-edge/60 px-2 text-[length:var(--text-sm)] first:border-t-0 touch:grid touch:min-h-[var(--touch-target)] touch:grid-cols-[minmax(0,1fr)_auto] touch:gap-x-2 touch:gap-y-0 touch:py-1"
    >
      {attachment.kind === 'video' ? (
        <Link
          data-testid={ids.attachmentPlay}
          to={page}
          title={`Play ${attachment.name}`}
          className={nameClass}
        >
          <PlayMarker className="mr-1.5" />
          {attachment.name}
        </Link>
      ) : attachment.kind === 'file' && isHtmlPage(attachment.name, attachment.contentType) ? (
        <Link
          data-testid={ids.attachmentOpen}
          to={page}
          title={`Open ${attachment.name} · ${by}, ${attachment.createdLabel}`}
          className={nameClass}
        >
          {attachment.name}
        </Link>
      ) : (
        <a
          data-testid={ids.attachmentDownload}
          href={attachment.downloadUrl}
          download={attachment.name}
          title={`${attachment.name} · ${by}, ${attachment.createdLabel}`}
          className={nameClass}
        >
          {attachment.name}
        </a>
      )}
      <span className="contents touch:col-start-1 touch:row-start-2 touch:flex touch:flex-wrap touch:gap-x-2">
        <span
          data-testid={ids.attachmentSize}
          className="text-[length:var(--text-xs)] whitespace-nowrap text-ink-muted"
        >
          {formatSize(attachment.sizeBytes)}
        </span>
        <span
          data-testid={ids.attachmentBy}
          className="text-[length:var(--text-xs)] whitespace-nowrap text-ink-muted"
        >
          {by}, {attachment.createdLabel}
        </span>
      </span>
      <button
        type="button"
        data-testid={ids.attachmentArchive}
        aria-label={`Remove ${attachment.name}`}
        className="h-6 rounded-control px-1.5 text-ink-muted hover:bg-signal-soft focus-visible:outline-2 focus-visible:outline-signal touch:col-start-2 touch:row-span-2 touch:row-start-1 touch:size-[var(--touch-target)]"
        onClick={onArchive}
      >
        ✕
      </button>
      {attachment.youtube && (
        <AttachmentYouTube
          youtube={attachment.youtube}
          retrying={retryingYouTube}
          onRetry={onRetryYouTube}
        />
      )}
    </li>
  );
}
