import { expect } from '@playwright/experimental-ct-react';
import { attachmentTestIds as ids } from '../../features/attachment/testIds';
import { stubVideoPage } from '../../features/attachment/video/ct/stubVideoPage';
import {
  videoOnCheckout,
  videoOnCheckoutRoute,
} from '../../features/attachment/video/ct/videoOnCheckout';
import { checkoutV2, stubFeaturePage } from './fixtures/feature';
import { phonePageShots } from './shootPhone';

// The video attachment page on a phone (design/screens/attachment-video.html under 900px): the header, the player
// showing the fixture's first frame edge to edge, and the side panel below it, with the back link in the top bar. Regenerate with
// scripts/update-page-shots.sh src/pages/screenshots/attachmentVideo.phone.spec.tsx.

phonePageShots([
  {
    name: 'attachment-video-phone',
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
