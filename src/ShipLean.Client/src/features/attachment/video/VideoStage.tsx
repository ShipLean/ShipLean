import { attachmentTestIds as ids } from '../testIds';
import { VideoKeys } from './VideoKeys';
import type { ComponentProps } from 'react';
import { VideoPlayer } from './VideoPlayer';

// The dark stage the player sits on (#10141b whatever the theme, as the image viewer), with the shortcuts under it.
export function VideoStage(props: ComponentProps<typeof VideoPlayer>) {
  return (
    <div
      data-testid={ids.videoStage}
      className="grid content-start justify-items-center gap-2 bg-[#10141b] px-5 pt-4 pb-5 touch:px-0 touch:pt-0 touch:pb-3"
    >
      <div className="w-full max-w-[1100px]">
        <VideoPlayer {...props} />
      </div>
      <VideoKeys />
    </div>
  );
}
