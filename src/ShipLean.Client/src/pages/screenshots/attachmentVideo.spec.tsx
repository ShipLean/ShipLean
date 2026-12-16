import { expect } from '@playwright/experimental-ct-react';
import { attachmentTestIds as ids } from '../../features/attachment/testIds';
import { stubVideoPage } from '../../features/attachment/video/ct/stubVideoPage';
import {
  videoOnCheckout,
  videoOnCheckoutRoute,
} from '../../features/attachment/video/ct/videoOnCheckout';
import { checkoutV2, stubFeaturePage } from './fixtures/feature';
import { pageShots } from './shoot';

// The video attachment page (design/screens/attachment-video.html, the paused state before play): the header, the player
// showing the fixture's first frame on its dark stage, the shortcuts and the side panel. Regenerate with
// scripts/update-page-shots.sh src/pages/screenshots/attachmentVideo.spec.tsx.

pageShots([
  {
    name: 'attachment-video',
    route: videoOnCheckoutRoute,
    shell: true,
    arrange: async (page) => {
      await stubFeaturePage(page, checkoutV2);
      await stubVideoPage(page, videoOnCheckout);
    },
    ready: async (page) => {
      await expect(page.getByTestId(ids.videoName)).toHaveText('checkout-walkthrough.mp4');
      await expect(page.getByTestId(ids.videoLength)).toHaveText(/^0:0[78]$/);
      await expect(page.getByTestId(ids.videoSibling)).toHaveCount(3);
    },
  },
]);
