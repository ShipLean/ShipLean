import type { AttachmentVideoDto } from '@shiplean/core/api/attachments';
import { checkoutV2 } from '../../../../pages/screenshots/fixtures/feature';
import { videoView } from './videoFixtures';

/** The fixture video on SHIP-100 (the Feature the page-shot and shell fixtures serve), with one other video beside it. */
export const videoOnCheckout: AttachmentVideoDto = {
  ...videoView,
  attachment: {
    ...videoView.attachment,
    name: 'checkout-walkthrough.mp4',
    sizeBytes: 19_293_798,
    uploadedBy: null,
    agentName: 'Claude Code',
    via: 'attach_file',
    createdLabel: 'Tue 15 Dec, 16:42',
  },
  workItem: {
    id: checkoutV2.id,
    key: checkoutV2.key,
    title: checkoutV2.title,
    type: checkoutV2.type,
  },
  otherVideos: [
    {
      ...videoView.attachment,
      id: 'v2',
      name: 'card-expiry-bug.webm',
      sizeBytes: 3_250_000,
      downloadUrl: '/api/attachments/v2/content',
    },
    {
      ...videoView.attachment,
      id: 'v3',
      name: 'iphone-repro.mov',
      sizeBytes: 42_991_616,
      downloadUrl: '/api/attachments/v3/content',
    },
  ],
};

export const videoOnCheckoutRoute = `/p/SHIP/items/${checkoutV2.key}/attachments/${videoView.attachment.id}`;
