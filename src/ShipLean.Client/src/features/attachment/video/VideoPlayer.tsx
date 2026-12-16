import { lazy, Suspense } from 'react';
import { attachmentTestIds as ids } from '../testIds';

export interface VideoPlayerProps {
  src: string;
  name: string;
  onMetadata?: (meta: { durationSeconds: number; width: number; height: number }) => void;
  /** Once per mount. */
  onFirstPlay?: () => void;
  onCannotPlay?: () => void;
}

// Video.js and its skin stylesheet load as their own chunk, only when a video page mounts the player.
const VideoJsPlayer = lazy(() =>
  import('./VideoJsPlayer').then((module) => ({ default: module.VideoJsPlayer })),
);

export function VideoPlayer(props: VideoPlayerProps) {
  return (
    <div
      data-testid={ids.videoPlayer}
      className="relative aspect-video w-full overflow-hidden rounded-md bg-[#10141b]"
    >
      <Suspense fallback={null}>
        <VideoJsPlayer {...props} />
      </Suspense>
    </div>
  );
}
