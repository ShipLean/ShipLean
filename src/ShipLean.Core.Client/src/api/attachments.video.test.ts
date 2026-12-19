import { describe, expect, it } from 'vitest';
import type { AttachmentDto, AttachmentKind, AttachmentVideoDto } from './attachments';

const video: AttachmentDto = {
  id: 'a1',
  workItemId: 'w1',
  name: 'repro.mp4',
  contentType: 'video/mp4',
  sizeBytes: 1024,
  uploadedBy: null,
  createdAt: '2026-12-16T08:00:00+00:00',
  createdLabel: '16 Dec',
  downloadUrl: '/api/attachments/a1/content',
  kind: 'video',
  replacedCount: 0,
  agentName: null,
  via: null,
  youtube: null,
  screenMockup: false,
  design: false,
};

// A literal in the shape of GET /api/attachments/{id}/video: a change to the DTO fails typecheck here.
const response: AttachmentVideoDto = {
  attachment: video,
  workItem: { id: 'w1', key: 'SHIP-1', title: 'Checkout', type: { id: 'bug', name: 'Bug' } },
  otherVideos: [{ ...video, id: 'a2', name: 'second.webm', contentType: 'video/webm' }],
};

describe('AttachmentVideoDto', () => {
  it('types_WhenVideoResponseLiteral_ShouldCarryTheVideoKind', () => {
    const kind: AttachmentKind = response.attachment.kind;
    expect(kind).toBe('video');
    expect(response.otherVideos).toHaveLength(1);
  });
});
