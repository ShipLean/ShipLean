import { useRef, useState } from 'react';
import { attachmentTestIds as ids } from '../testIds';

export interface VideoPlayerProps {
  src: string;
  name: string;
  onMetadata?: (meta: { durationSeconds: number; width: number; height: number }) => void;
  /** Once per mount. */
  onFirstPlay?: () => void;
  onCannotPlay?: () => void;
}

// TODO: replaced by the Video.js player
export function VideoPlayer({
  src,
  name,
  onMetadata,
  onFirstPlay,
  onCannotPlay,
}: VideoPlayerProps) {
  const played = useRef(false);
  const [failed, setFailed] = useState(false);

  if (failed) {
    return (
      <div data-testid={ids.videoPlayer} className="grid aspect-video w-full place-items-center">
        <div data-testid={ids.videoCannotPlay} className="grid gap-2 text-center">
          <p>This browser can&apos;t play {name}.</p>
          <a data-testid={ids.videoCannotPlayDownload} href={src} download={name}>
            Download
          </a>
        </div>
      </div>
    );
  }

  return (
    <div data-testid={ids.videoPlayer} className="aspect-video w-full">
      <video
        data-testid={ids.videoElement}
        className="size-full"
        src={src}
        controls
        preload="metadata"
        playsInline
        onLoadedMetadata={(event) => {
          const video = event.currentTarget;
          onMetadata?.({
            durationSeconds: video.duration,
            width: video.videoWidth,
            height: video.videoHeight,
          });
        }}
        onPlay={() => {
          if (played.current) return;
          played.current = true;
          onFirstPlay?.();
        }}
        onError={() => {
          setFailed(true);
          onCannotPlay?.();
        }}
      />
    </div>
  );
}
