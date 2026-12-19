import { useRef, useState } from 'react';
import { ApiRequestError } from '@shiplean/core/api/client';
import { routePath } from '../../../routes';
import type { AttachmentSlotProps } from '../../../slots/AttachmentSlot';
import { useTopBar } from '../../../touch/TopBar';
import { useTouchShell } from '../../../touch/useTouchShell';
import { AttachmentUnavailable } from '../AttachmentUnavailable';
import { HtmlPage } from '../html/HtmlPage';
import { useAttachmentVideo, recordVideoPlay } from './videoApi';
import type { VideoMeta } from './VideoFacts';
import { VideoHeader } from './VideoHeader';
import { VideoSidePanel } from './VideoSidePanel';
import { VideoStage } from './VideoStage';
import { attachmentTestIds as ids } from '../testIds';

// One video's page: the header, the player on its dark stage, and the side panel (below on a phone). The
// player reports the length and picture once the browser has read the file's head; a first play is counted once.
// A file that is not a video may be an HTML page, which has a page of its own.
export function VideoPage({ project, itemKey, attachmentId }: AttachmentSlotProps) {
  const { touch } = useTouchShell();
  useTopBar(
    touch
      ? { back: { to: routePath('workItem', { key: project.key, itemKey }), label: itemKey } }
      : {},
  );
  const query = useAttachmentVideo(project.id, attachmentId, true);
  const [meta, setMeta] = useState<VideoMeta | null>(null);
  const played = useRef(false);
  const data = query.data;
  if (data) {
    return (
      <div data-testid={ids.videoScreen} className="flex min-h-0 flex-1 flex-col touch:block">
        <VideoHeader projectKey={project.key} itemKey={itemKey} data={data} />
        <div className="grid min-h-0 flex-1 grid-cols-[minmax(0,1fr)_22rem] grid-rows-[1fr] overflow-auto touch:grid-rows-none touch:grid-cols-1 touch:overflow-visible">
          <VideoStage
            src={data.attachment.downloadUrl}
            name={data.attachment.name}
            onMetadata={setMeta}
            onCannotPlay={() => setMeta(null)}
            onFirstPlay={() => {
              if (played.current) return;
              played.current = true;
              // A failed count must never break playback.
              recordVideoPlay(data.attachment.id).catch(() => undefined);
            }}
          />
          <VideoSidePanel projectKey={project.key} itemKey={itemKey} data={data} meta={meta} />
        </div>
      </div>
    );
  }
  if (query.error) {
    const error = query.error;
    if (error instanceof ApiRequestError && error.code === 'not_video') {
      return <HtmlPage project={project} itemKey={itemKey} attachmentId={attachmentId} />;
    }
    const notFound = error instanceof ApiRequestError && error.code === 'not_found';
    return (
      <AttachmentUnavailable
        kind={notFound ? 'notFound' : 'loadFailed'}
        message={error.message}
        projectKey={project.key}
        itemKey={itemKey}
      />
    );
  }
  return null;
}
