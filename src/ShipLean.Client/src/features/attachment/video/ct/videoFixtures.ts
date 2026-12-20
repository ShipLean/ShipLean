import type { AttachmentDto, AttachmentVideoDto } from '@shiplean/core/api/attachments';
// The fixture's bytes are served by the spec at downloadUrl (the .mp4 is imported by harnesses only: the runner cannot load it).

const attachment: AttachmentDto = {
  id: 'v1',
  workItemId: 'w1',
  name: 'checkout-repro.mp4',
  contentType: 'video/mp4',
  sizeBytes: 1_048_576,
  uploadedBy: null,
  createdAt: '2026-12-16T08:00:00+00:00',
  createdLabel: '16 Dec',
  downloadUrl: '/api/attachments/v1/content',
  kind: 'video',
  replacedCount: 0,
  agentName: null,
  via: null,
  youtube: null,
  screenMockup: false,
  design: false,
};

/** A C2 response whose video is the 8-second fixture. */
export const videoView: AttachmentVideoDto = {
  attachment,
  workItem: {
    id: 'w1',
    key: 'SHIP-141',
    title: 'Saved card picker',
    type: { id: 'bug', name: 'Bug' },
  },
  otherVideos: [],
};
