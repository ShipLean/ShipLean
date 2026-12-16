import { AttachmentHarness } from '../../ct/AttachmentHarness';

// The attachment page for a video: AttachmentScreen under the providers AttachmentHarness uses; the spec stubs the
// Markdown read (not_markdown) and the video read.
export function VideoScreenHarness({
  itemKey,
  attachmentId,
}: {
  itemKey: string;
  attachmentId: string;
}) {
  return <AttachmentHarness itemKey={itemKey} attachmentId={attachmentId} />;
}
