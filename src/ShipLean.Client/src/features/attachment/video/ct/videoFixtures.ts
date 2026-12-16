import type { AttachmentDto, AttachmentVideoDto } from '@shiplean/core/api/attachments';
import fixtureUrl from '../../../../../../ShipLean.TestSupport/DemoFixtures/demo-fixture.mp4?url';

export const videoFixtureUrl = fixtureUrl;

const attachment: AttachmentDto = {
  id: 'v1',
  workItemId: 'w1',
  name: 'checkout-repro.mp4',
  contentType: 'video/mp4',
  sizeBytes: 1_048_576,
  uploadedBy: null,
  createdAt: '2026-12-16T08:00:00+00:00',
  createdLabel: '16 Dec',
  downloadUrl: fixtureUrl,
  kind: 'video',
  replacedCount: 0,
  agentName: null,
  via: null,
  youtube: null,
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
