import type { AttachmentVideoDto } from '@shiplean/core/api/attachments';
import { PanelHeading } from '../side/PanelHeading';
import { attachmentTestIds as ids } from '../testIds';
import { VideoFacts, type VideoMeta } from './VideoFacts';
import { VideoSiblings } from './VideoSiblings';

// The page's right column (below the player on a phone): About this video, the item's videos and what plays here.
export function VideoSidePanel({
  projectKey,
  itemKey,
  data,
  meta,
}: {
  projectKey: string;
  itemKey: string;
  data: AttachmentVideoDto;
  meta: VideoMeta | null;
}) {
  return (
    <aside
      aria-label="About this video"
      className="grid content-start gap-4 border-l border-edge p-4 touch:border-t touch:border-l-0"
    >
      <VideoFacts attachment={data.attachment} meta={meta} />
      <VideoSiblings
        projectKey={projectKey}
        itemKey={itemKey}
        current={data.attachment}
        others={data.otherVideos}
      />
      <section className="grid gap-1">
        <PanelHeading>What plays here</PanelHeading>
        <div
          data-testid={ids.videoFormats}
          className="rounded-[var(--radius-sm)] border border-edge border-l-[3px] border-l-notice bg-panel px-3 py-2 text-[length:var(--text-sm)]"
        >
          <b className="block">MP4, WebM and MOV</b>
          H.264, VP9 and AV1 play in every browser. HEVC (H.265), the iPhone's default, may not play
          in Chrome or Firefox: the player says so and offers Download. ShipLean doesn't convert
          videos.
        </div>
      </section>
    </aside>
  );
}
