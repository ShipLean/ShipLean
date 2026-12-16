import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { PanelHeading } from '../side/PanelHeading';
import { attachmentTestIds as ids } from '../testIds';
import { VideoSiblingRow } from './VideoSiblingRow';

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
          <VideoSiblingRow
            key={file.id}
            projectKey={projectKey}
            itemKey={itemKey}
            file={file}
            isCurrent={file.id === current.id}
          />
        ))}
      </ul>
    </section>
  );
}
