import type { AttachmentYouTubeDto } from '@shiplean/core/api/attachments';
import { Chip } from '../../../components/Chip';
import { workItemTestIds as ids } from '../testIds';

/**
 * A video's trip to YouTube (publish_video), as a line under its attachment: sending, a link once published (with what
 * didn't stick, such as the thumbnail, when YouTube refused it), the reason it failed with Retry, or when and by whom it
 * was deleted there. The file stays on the item whichever it is. The item page and the Feature rail both use it.
 */
export function AttachmentYouTube({
  youtube,
  retrying,
  onRetry,
}: {
  youtube: AttachmentYouTubeDto;
  retrying: boolean;
  onRetry: () => void;
}) {
  return (
    <div
      data-testid={ids.attachmentYoutube}
      data-state={youtube.state}
      className="flex basis-full flex-wrap items-center gap-x-2 gap-y-1 pb-1.5 text-[length:var(--text-xs)] text-ink-muted touch:col-span-2"
    >
      {youtube.state === 'pending' && <Chip tone="info">Sending to YouTube</Chip>}
      {youtube.state === 'published' && youtube.url && (
        <a
          data-testid={ids.attachmentYoutubeLink}
          href={youtube.url}
          target="_blank"
          rel="noopener noreferrer"
          className="text-signal hover:underline"
        >
          Watch on YouTube{youtube.privacy ? ` (${youtube.privacy})` : ''}
        </a>
      )}
      {youtube.state === 'published' && youtube.warning && (
        <span
          data-testid={ids.attachmentYoutubeWarning}
          className="min-w-0 basis-full [overflow-wrap:anywhere]"
        >
          {youtube.warning}
        </span>
      )}
      {youtube.state === 'deleted' && (
        <>
          <Chip>Deleted from YouTube</Chip>
          <span className="min-w-0 [overflow-wrap:anywhere]">{youtube.deletedLabel}</span>
        </>
      )}
      {youtube.state === 'failed' && (
        <>
          <Chip tone="danger">YouTube upload failed</Chip>
          <span
            data-testid={ids.attachmentYoutubeFailure}
            className="min-w-0 basis-full [overflow-wrap:anywhere]"
          >
            {youtube.failure}
          </span>
          <button
            type="button"
            data-testid={ids.attachmentYoutubeRetry}
            disabled={retrying}
            onClick={onRetry}
            className="inline-flex h-6 items-center rounded-control border border-edge bg-panel px-2 font-medium text-ink hover:bg-sunken disabled:opacity-50 touch:h-[var(--touch-target)]"
          >
            Retry upload
          </button>
        </>
      )}
    </div>
  );
}
