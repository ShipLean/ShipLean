import { DesignMarkIcon } from '../../designReview/DesignMarkIcon';
import { Link } from 'react-router-dom';
import { isHtmlPage, type AttachmentDto } from '@shiplean/core/api/attachments';
import { isCodeFile } from './codeFiles';
import { routePath } from '../../../routes';
import { PlayMarker } from '../../workItem/side/PlayMarker';
import { AttachmentYouTube } from '../../workItem/side/AttachmentYouTube';
import { canMarkAsMockup } from '@shiplean/core/api/mockupFiles';
import { formatSize } from '../../workItem/side/fileSize';
import { workItemTestIds } from '../../workItem/testIds';
import { designReviewTestIds } from '../../designReview/testIds';
import { featureTestIds as ids } from '../testIds';

const rowClass =
  'flex min-h-7.5 touch:min-h-10 min-w-0 flex-1 items-center gap-1.5 px-2 text-left text-[length:var(--text-sm)] text-ink first:border-t-0 hover:text-signal';

// One attachment, by what opening it does: Markdown, video and an HTML page go to their page, an image or a source file
// to the preview, anything else downloads. A video sent with publish_video adds a line for its YouTube upload.
export function RailItem({
  attachment,
  projectKey,
  itemKey,
  onPreview,
  onRemove,
  designOn,
  reviewOn,
  inDesignGroup,
  markingMockup,
  markingDesign,
  onToggleMockup,
  onToggleDesign,
  retryingYouTube,
  onRetryYouTube,
}: {
  attachment: AttachmentDto;
  projectKey: string;
  itemKey: string;
  onPreview: (attachment: AttachmentDto) => void;
  onRemove: (attachment: AttachmentDto) => void;
  designOn: boolean;
  reviewOn: boolean;
  /** Listed under Designs to review: the link opens the review page. */
  inDesignGroup: boolean;
  markingMockup: boolean;
  markingDesign: boolean;
  onToggleMockup: (attachment: AttachmentDto) => void;
  onToggleDesign: (attachment: AttachmentDto) => void;
  retryingYouTube: boolean;
  onRetryYouTube: () => void;
}) {
  const html = attachment.kind === 'file' && isHtmlPage(attachment.name, attachment.contentType);
  const code = attachment.kind === 'file' && !html && isCodeFile(attachment.name);
  const content = (
    <>
      {attachment.kind === 'video' && <PlayMarker />}
      <span className="min-w-0 flex-1 truncate">{attachment.name}</span>
      <span
        data-testid={ids.railItemSize}
        className="text-[length:var(--text-xs)] whitespace-nowrap text-ink-muted"
      >
        {formatSize(attachment.sizeBytes)}
      </span>
    </>
  );
  return (
    <li
      data-testid={ids.railItem}
      data-attachment-id={attachment.id}
      className="flex flex-wrap items-center border-t border-edge/60 first:border-t-0 pr-1"
    >
      {attachment.kind === 'markdown' || attachment.kind === 'video' || html ? (
        <Link
          data-testid={
            attachment.kind === 'video' ? ids.railItemPlay : html ? ids.railItemOpen : undefined
          }
          title={attachment.kind === 'video' ? `Play ${attachment.name}` : undefined}
          className={rowClass}
          to={
            inDesignGroup && reviewOn
              ? routePath('designMockup', { key: projectKey, itemKey }, { file: attachment.name })
              : routePath('workItemAttachment', {
                  key: projectKey,
                  itemKey,
                  attachmentId: attachment.id,
                })
          }
        >
          {content}
        </Link>
      ) : attachment.kind === 'image' || code ? (
        <button type="button" className={rowClass} onClick={() => onPreview(attachment)}>
          {content}
        </button>
      ) : (
        <a
          data-testid={workItemTestIds.attachmentDownload}
          className={rowClass}
          href={attachment.downloadUrl}
          download={attachment.name}
        >
          {content}
        </a>
      )}
      {designOn && canMarkAsMockup(attachment.name, attachment.contentType) && (
        <button
          type="button"
          data-testid={ids.railItemMockupToggle}
          aria-label={`Screen mock-up: ${attachment.name}`}
          aria-pressed={attachment.screenMockup}
          disabled={markingMockup}
          className="size-5.5 flex-none rounded-control border border-transparent text-ink-muted hover:border-edge aria-pressed:bg-signal-soft aria-pressed:text-signal disabled:opacity-50 touch:h-10 touch:min-w-10 focus-visible:outline-2 focus-visible:outline-signal"
          onClick={() => onToggleMockup(attachment)}
        >
          ▣
        </button>
      )}
      {reviewOn && html && (
        <button
          type="button"
          data-testid={designReviewTestIds.railDesignToggle}
          aria-label={`Design to review: ${attachment.name}`}
          aria-pressed={attachment.design}
          disabled={markingDesign}
          className="size-5.5 flex-none rounded-control border border-transparent text-ink-muted hover:border-edge aria-pressed:bg-signal-soft aria-pressed:text-signal disabled:opacity-50 touch:h-10 touch:min-w-10 focus-visible:outline-2 focus-visible:outline-signal"
          onClick={() => onToggleDesign(attachment)}
        >
          <span data-testid={attachment.design ? designReviewTestIds.railDesignMark : undefined}>
            <DesignMarkIcon />
          </span>
        </button>
      )}
      <button
        type="button"
        data-testid={ids.railItemRemove}
        aria-label={`Remove ${attachment.name}`}
        className="h-6 rounded-control px-1.5 text-ink-muted hover:bg-signal-soft touch:h-10 touch:min-w-10 focus-visible:outline-2 focus-visible:outline-signal"
        onClick={() => onRemove(attachment)}
      >
        ✕
      </button>
      {attachment.youtube && (
        <div className="basis-full px-2">
          <AttachmentYouTube
            youtube={attachment.youtube}
            retrying={retryingYouTube}
            onRetry={onRetryYouTube}
          />
        </div>
      )}
    </li>
  );
}
