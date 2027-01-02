import withNotices from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-ready-notices.json' with { type: 'json' };
import privateVideo from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-youtube-private.json' with { type: 'json' };
import unreachable from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-ready-analytics-unreachable.json' with { type: 'json' };
import type { SprintDemoActionsDto, SprintDemoDto } from '@shiplean/core/api/demos';

export const createWarning = 'The last delivery to this connection failed 10 minutes ago.';

/** Create demo is on, and the connection's newest delivery failed. */
export const actionsWithWarning: SprintDemoActionsDto = {
  canCreate: true,
  createBlockedMessage: null,
  createWarning,
  canRetryYouTube: false,
};

/** A Ready demo whose analytics could not be read, with the server's warning. */
export const analyticsUnreadableDemo = unreachable as unknown as SprintDemoDto;

/** A Ready demo with a thumbnail that leaves out one Feature's screens. */
export const oneLeftOutDemo = withNotices as unknown as SprintDemoDto;

// The server's sentences (SprintDemoLabels), over lines of "<Feature title>: <reason>".
const leftOut = (lines: string[]) => ({
  text: `This demo leaves out the screens of ${lines.length} ${lines.length === 1 ? 'Feature' : 'Features'}:`,
  lines,
});

/** Two Features left out, and no thumbnail arrived. */
export const twoLeftOutDemo: SprintDemoDto = {
  ...oneLeftOutDemo,
  video: { ...oneLeftOutDemo.video!, posterUrl: null },
  notices: [
    leftOut([
      'Checkout v2: The payment page would not load on the local copy.',
      "Coupons: The phone app can't run where the demo is made.",
    ]),
    { text: 'This demo came without a thumbnail.', lines: [] },
  ],
};

/** The longest reason an upload takes, 300 characters, ending in an address with nowhere to break. */
export const longReason =
  `The payment page would not load on the local copy. ${'unbroken'.repeat(40)}`.slice(0, 300);

export const longReasonDemo: SprintDemoDto = {
  ...oneLeftOutDemo,
  notices: [leftOut([`Checkout v2: ${longReason}`])],
};

export const thumbnailWarning =
  "YouTube didn't take the thumbnail, so it picked a frame: YouTube refused the thumbnail. A channel can use custom thumbnails once its phone number is verified on YouTube. Set it in YouTube Studio.";

const privateDemo = privateVideo as unknown as SprintDemoDto;

/** A video that is up on YouTube without the thumbnail it came with; private, so the kept file plays. */
export const thumbnailRefusedDemo: SprintDemoDto = {
  ...privateDemo,
  youTube: { ...privateDemo.youTube, warning: thumbnailWarning },
};
