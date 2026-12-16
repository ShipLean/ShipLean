import type { AttachmentSlotProps } from '../../../slots/AttachmentSlot';
import { VideoPage } from './VideoPage';

// A video on its own page. Keyed by the attachment, so moving to another video starts it afresh: its own length and
// picture, and its own first play.
export function VideoAttachmentScreen(props: AttachmentSlotProps) {
  return <VideoPage key={props.attachmentId} {...props} />;
}
