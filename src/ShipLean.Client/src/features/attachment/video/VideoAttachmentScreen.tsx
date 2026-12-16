import { ApiRequestError } from '@shiplean/core/api/client';
import type { AttachmentSlotProps } from '../../../slots/AttachmentSlot';
import { AttachmentUnavailable } from '../AttachmentUnavailable';
import { attachmentTestIds as ids } from '../testIds';
import { useAttachmentVideo } from './videoApi';
import { VideoPlayer } from './VideoPlayer';

// TODO: replaced by the full video page
export function VideoAttachmentScreen({ project, itemKey, attachmentId }: AttachmentSlotProps) {
  const query = useAttachmentVideo(project.id, attachmentId, true);
  const data = query.data;
  if (data) {
    return (
      <div data-testid={ids.videoScreen}>
        <h1 data-testid={ids.videoName}>{data.attachment.name}</h1>
        <VideoPlayer src={data.attachment.downloadUrl} name={data.attachment.name} />
      </div>
    );
  }
  if (query.error) {
    const error = query.error;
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
